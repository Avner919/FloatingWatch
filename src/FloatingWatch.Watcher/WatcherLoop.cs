using System.Globalization;
using System.Text;
using System.Text.Json;

namespace FloatingWatch.Watcher;

internal sealed record StepResult(
    string Kind,
    bool Started,
    int? ExitCode,
    bool TimedOut,
    long DurationMs,
    string OutputTail,
    string StandardOutputTail,
    string StandardErrorTail);

internal sealed class WatcherLoop : IDisposable
{
    private const int MaximumOutputTail = 8192;
    private readonly WatcherConfiguration _configuration;
    private readonly string _root;
    private readonly TimeProvider _timeProvider;
    private readonly WatchedPathFilter _filter;
    private readonly SnapshotFingerprint _snapshot;
    private readonly Debouncer _debouncer;
    private readonly JournalWriter _journal;
    private readonly RepairCoordinator _repairCoordinator;
    private readonly EpisodeStateStore _stateStore;
    private readonly EpisodeState _state;
    private readonly bool _stateFileExisted;
    private readonly TimeSpan _incompleteSnapshotRetryDelay;
    private readonly SemaphoreSlim _signal = new(0, 1);
    private readonly object _gate = new();
    private readonly object _subscriptionGate = new();
    private readonly HashSet<string> _watchedDirectories = new(StringComparer.OrdinalIgnoreCase);
    private List<FileSystemWatcher> _watchers = [];
    private int _resubscribeScheduled;
    private string? _lastCheckedFingerprint;
    private volatile bool _disposed;

    public WatcherLoop(WatcherConfiguration configuration, TimeProvider timeProvider, EpisodeStateStore stateStore,
        EpisodeState initialState, bool stateFileExisted)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(stateStore);
        ArgumentNullException.ThrowIfNull(initialState);
        _configuration = configuration;
        _root = configuration.Root;
        _timeProvider = timeProvider;
        _stateStore = stateStore;
        _state = initialState;
        _stateFileExisted = stateFileExisted;
        _filter = new WatchedPathFilter(_root, configuration.Watch, configuration.ExcludeDirectories,
            configuration.StateDirectory);
        _snapshot = new SnapshotFingerprint(_root, configuration.Watch, _filter);
        _debouncer = new Debouncer(TimeSpan.FromMilliseconds(configuration.DebounceMilliseconds));
        _incompleteSnapshotRetryDelay = TimeSpan.FromMilliseconds(Math.Max(1, configuration.DebounceMilliseconds));
        _journal = new JournalWriter(configuration.StateDirectory);
        _repairCoordinator = new RepairCoordinator(configuration, timeProvider);
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        Subscribe();
        try
        {
            if (!_stateFileExisted)
            {
                // Persist the baseline before watcher.started so any edit made after startup is compared to it.
                SnapshotFingerprintResult baseline = await ComputeCompleteSnapshotAsync(cancellationToken)
                    .ConfigureAwait(false);
                _state.Version = 1;
                _state.Root = _root;
                _state.LastFingerprint = baseline.Fingerprint;
                _state.Episode = null;
                SaveState();
                _lastCheckedFingerprint = baseline.Fingerprint;
                WriteStarted();
            }
            else
            {
                WriteStarted();
                await ProcessStartupAsync(cancellationToken).ConfigureAwait(false);
            }

            while (!cancellationToken.IsCancellationRequested)
            {
                string fingerprint = await WaitForQuietFingerprintAsync(cancellationToken).ConfigureAwait(false);
                if (string.Equals(fingerprint, _lastCheckedFingerprint, StringComparison.Ordinal))
                {
                    continue;
                }

                await RunEpisodeAsync(fingerprint, cancellationToken).ConfigureAwait(false);
                _lastCheckedFingerprint = fingerprint;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // A normal stop through Ctrl+C or a host cancellation.
        }
        finally
        {
            Unsubscribe();
        }
    }

    private void WriteStarted()
    {
        _journal.Write(new
        {
            @event = "watcher.started",
            at = Timestamp(),
            pid = Environment.ProcessId,
            root = _root
        });
    }

    private async Task ProcessStartupAsync(CancellationToken cancellationToken)
    {
        string current = (await ComputeCompleteSnapshotAsync(cancellationToken).ConfigureAwait(false)).Fingerprint!;
        EpisodeRecord? episode = _state.Episode;
        if (episode is null)
        {
            if (string.Equals(_state.LastFingerprint, current, StringComparison.Ordinal))
            {
                _lastCheckedFingerprint = current;
                return;
            }

            await RunEpisodeAsync(current, cancellationToken).ConfigureAwait(false);
            _lastCheckedFingerprint = current;
            return;
        }

        if (!string.Equals(_state.LastFingerprint, current, StringComparison.Ordinal))
        {
            if (!EpisodeStatus.IsTerminal(episode.Status))
            {
                WriteClosed(episode.Id, "superseded", episode.AttemptsUsed,
                    "Superseded by a new watched snapshot while the watcher was stopped.");
            }

            await RunEpisodeAsync(current, cancellationToken).ConfigureAwait(false);
            _lastCheckedFingerprint = current;
            return;
        }

        if (episode.Status == EpisodeStatus.Verifying)
        {
            await RunEpisodeBodyAsync(episode, current, cancellationToken).ConfigureAwait(false);
            _lastCheckedFingerprint = current;
            return;
        }

        if (episode.Status == EpisodeStatus.Repairing)
        {
            RecoverInterruptedRepair(episode);
            _lastCheckedFingerprint = current;
            return;
        }

        // A terminal episode with the same fingerprint: neither verify nor notify again.
        _lastCheckedFingerprint = current;
    }

    private void RecoverInterruptedRepair(EpisodeRecord episode)
    {
        episode.Status = EpisodeStatus.RepairExhausted;
        episode.AttemptsUsed = 1;
        SaveState();
        string branch = episode.RepairBranch ?? "unknown";
        string line = ExhaustedLine(episode.Id, branch, "unknown");
        Console.Error.WriteLine(line);
        Console.Error.Flush();
        WriteClosed(episode.Id, "repair-exhausted", 1,
            $"The repair attempt was interrupted by a watcher stop; branch={branch}. {line}");
    }

    private void SaveState()
    {
        _stateStore.Save(_state);
    }

    private void Subscribe()
    {
        List<FileSystemWatcher> previous;
        lock (_subscriptionGate)
        {
            if (_disposed)
            {
                return;
            }

            previous = ReplaceSubscriptionsCore();
        }

        DisposeWatchers(previous);
    }

    private List<FileSystemWatcher> ReplaceSubscriptionsCore()
    {
        List<FileSystemWatcher> previous = _watchers;
        _watchers = [];
        _watchedDirectories.Clear();
        var directories = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (string target in _configuration.Watch)
        {
            (string directory, bool includeSubdirectories) = ResolveSubscription(target);
            if (directories.TryGetValue(directory, out bool existing))
            {
                if (includeSubdirectories && !existing)
                {
                    directories[directory] = true;
                }
            }
            else
            {
                directories[directory] = includeSubdirectories;
            }
        }

        foreach (KeyValuePair<string, bool> pair in directories)
        {
            var watcher = new FileSystemWatcher(pair.Key)
            {
                IncludeSubdirectories = pair.Value,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size |
                               NotifyFilters.CreationTime
            };
            watcher.Changed += OnPathChanged;
            watcher.Created += OnPathChanged;
            watcher.Deleted += OnPathChanged;
            watcher.Renamed += OnPathRenamed;
            watcher.Error += OnWatcherError;
            watcher.EnableRaisingEvents = true;
            _watchers.Add(watcher);
            _watchedDirectories.Add(pair.Key);
        }

        return previous;
    }

    private (string Directory, bool IncludeSubdirectories) ResolveSubscription(string target)
    {
        if (Directory.Exists(target))
        {
            return (Path.GetFullPath(target), true);
        }

        if (File.Exists(target))
        {
            string? parent = Path.GetDirectoryName(Path.GetFullPath(target));
            if (parent is not null && Directory.Exists(parent))
            {
                return (parent, false);
            }
        }

        return (FindNearestExistingDirectory(_root, target), true);
    }

    internal static string FindNearestExistingDirectory(string root, string target)
    {
        string fullRoot = Path.GetFullPath(root);
        string fullTarget = Path.GetFullPath(target);
        string? candidate = Directory.Exists(fullTarget) ? fullTarget : Path.GetDirectoryName(fullTarget);
        while (!string.IsNullOrEmpty(candidate))
        {
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            if (string.Equals(candidate, fullRoot, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            string? parent = Path.GetDirectoryName(candidate);
            if (string.IsNullOrEmpty(parent) || string.Equals(parent, candidate, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            candidate = parent;
        }

        return fullRoot;
    }

    private void OnPathChanged(object sender, FileSystemEventArgs eventArgs)
    {
        RecordEvent(eventArgs.FullPath);
    }

    private void OnPathRenamed(object sender, RenamedEventArgs eventArgs)
    {
        RecordEvent(eventArgs.OldFullPath);
        RecordEvent(eventArgs.FullPath);
    }

    private void OnWatcherError(object sender, ErrorEventArgs eventArgs)
    {
        RequestResubscribe();
    }

    private void RecordEvent(string path)
    {
        if (IsSubscribedDirectoryOrAncestor(path))
        {
            RequestResubscribe();
        }

        try
        {
            if (!_filter.IsWatched(path))
            {
                return;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return;
        }

        TriggerPendingSnapshot();
    }

    private bool IsSubscribedDirectoryOrAncestor(string path)
    {
        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }

        string prefix = fullPath.EndsWith(Path.DirectorySeparatorChar) ||
                        fullPath.EndsWith(Path.AltDirectorySeparatorChar)
            ? fullPath
            : fullPath + Path.DirectorySeparatorChar;
        lock (_subscriptionGate)
        {
            foreach (string directory in _watchedDirectories)
            {
                if (string.Equals(directory, fullPath, StringComparison.OrdinalIgnoreCase) ||
                    directory.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void RequestResubscribe()
    {
        if (_disposed || Interlocked.Exchange(ref _resubscribeScheduled, 1) != 0)
        {
            return;
        }

        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                List<FileSystemWatcher> previous;
                lock (_subscriptionGate)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    previous = ReplaceSubscriptionsCore();
                }

                DisposeWatchers(previous);
                TriggerPendingSnapshot();
            }
            catch (Exception)
            {
                // A failed rebuild must not crash the watcher; a later event can request it again.
            }
            finally
            {
                Interlocked.Exchange(ref _resubscribeScheduled, 0);
            }
        });
    }

    private void TriggerPendingSnapshot()
    {
        lock (_gate)
        {
            _debouncer.RecordEvent(_timeProvider.GetUtcNow());
        }

        try
        {
            _signal.Release();
        }
        catch (SemaphoreFullException)
        {
            // A pending wake-up already exists; the debounce window carries the new timestamp.
        }
        catch (ObjectDisposedException)
        {
            // The loop is shutting down.
        }
    }

    private async Task<string> WaitForQuietFingerprintAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            TimeSpan? wait = null;
            bool ready;
            lock (_gate)
            {
                DateTimeOffset now = _timeProvider.GetUtcNow();
                ready = _debouncer.TryComplete(now);
                if (!ready && _debouncer.HasPending)
                {
                    wait = _debouncer.RemainingUntilQuiet(now) ?? TimeSpan.Zero;
                }
            }

            if (ready)
            {
                break;
            }

            if (wait is null)
            {
                await _signal.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            else if (wait.Value > TimeSpan.Zero)
            {
                await Task.Delay(wait.Value, _timeProvider, cancellationToken).ConfigureAwait(false);
            }
        }

        while (true)
        {
            SnapshotFingerprintResult snapshot = _snapshot.Compute();
            if (snapshot.IsComplete)
            {
                return snapshot.Fingerprint!;
            }

            await Task.Delay(_incompleteSnapshotRetryDelay, _timeProvider, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<SnapshotFingerprintResult> ComputeCompleteSnapshotAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            SnapshotFingerprintResult snapshot = _snapshot.Compute();
            if (snapshot.IsComplete)
            {
                return snapshot;
            }

            await Task.Delay(_incompleteSnapshotRetryDelay, _timeProvider, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task RunEpisodeAsync(string fingerprint, CancellationToken cancellationToken)
    {
        string episodeId = Guid.NewGuid().ToString("N")[..12];
        var episode = new EpisodeRecord
        {
            Id = episodeId,
            Fingerprint = fingerprint,
            Status = EpisodeStatus.Verifying,
            AttemptsUsed = 0,
            RepairBranch = null,
            RepairCommit = null
        };
        _state.LastFingerprint = fingerprint;
        _state.Episode = episode;
        SaveState();
        _journal.Write(new
        {
            @event = "episode.opened",
            at = Timestamp(),
            episodeId,
            fingerprint
        });

        await RunEpisodeBodyAsync(episode, fingerprint, cancellationToken).ConfigureAwait(false);
    }

    private async Task RunEpisodeBodyAsync(EpisodeRecord episode, string fingerprint, CancellationToken cancellationToken)
    {
        string episodeId = episode.Id;
        VerificationRun initial = await RunVerificationAsync(_root, episodeId, cancellationToken).ConfigureAwait(false);
        WriteVerification("initial", episodeId, initial);
        if (initial.Passed)
        {
            episode.Status = EpisodeStatus.Succeeded;
            SaveState();
            WritePassed(episodeId);
            WriteClosed(episodeId, "succeeded", episode.AttemptsUsed, "Verification passed.");
            return;
        }

        if (string.IsNullOrWhiteSpace(_configuration.Repair.Command))
        {
            episode.Status = EpisodeStatus.VerificationFailed;
            SaveState();
            Console.Error.WriteLine($"VERIFICATION FAILED episode={episodeId} step={initial.FailedStep ?? "none"}");
            Console.Error.Flush();
            WriteClosed(episodeId, "verification-failed", episode.AttemptsUsed,
                initial.FailedStep is null
                    ? "Verification failed."
                    : $"Verification failed at step {initial.FailedStep}.");
            return;
        }

        string failedStepKind = initial.FailedStep ?? "unknown";
        if (episode.AttemptsUsed >= 1)
        {
            episode.Status = EpisodeStatus.RepairExhausted;
            episode.AttemptsUsed = 1;
            SaveState();
            string line = ExhaustedLine(episodeId, episode.RepairBranch ?? "unknown", failedStepKind);
            Console.Error.WriteLine(line);
            Console.Error.Flush();
            WriteClosed(episodeId, "repair-exhausted", 1, line);
            return;
        }

        SnapshotFingerprintResult currentSnapshot = _repairCoordinator.ComputeCurrentFingerprint();
        if (!currentSnapshot.IsComplete)
        {
            episode.Status = EpisodeStatus.RepairExhausted;
            episode.AttemptsUsed = 1;
            SaveState();
            string line = ExhaustedLine(episodeId, episode.RepairBranch ?? "unknown", failedStepKind);
            Console.Error.WriteLine(line);
            Console.Error.Flush();
            WriteClosed(episodeId, "repair-exhausted", 1,
                $"Could not compute a complete watched snapshot before the repair attempt; {line}");
            return;
        }

        if (!string.Equals(currentSnapshot.Fingerprint, fingerprint, StringComparison.Ordinal))
        {
            WriteClosed(episodeId, "superseded", episode.AttemptsUsed,
                "The watched snapshot changed before the repair attempt.");
            _state.Episode = null;
            SaveState();
            TriggerPendingSnapshot();
            return;
        }

        string branch = await _repairCoordinator.ResolveBranchNameAsync(episodeId, cancellationToken).ConfigureAwait(false);
        string worktreePath = _repairCoordinator.GetWorktreePath(episodeId);
        episode.Status = EpisodeStatus.Repairing;
        episode.AttemptsUsed = 1;
        episode.RepairBranch = branch;
        episode.RepairCommit = null;
        _state.LastFingerprint = fingerprint;
        SaveState();

        _journal.Write(new
        {
            @event = "repair.started",
            at = Timestamp(),
            episodeId,
            branch,
            worktree = worktreePath,
            timeoutSeconds = _configuration.Repair.TimeoutSeconds
        });

        RepairResult repair = await _repairCoordinator.RepairAsync(episodeId, fingerprint, failedStepKind,
            initial.Results, branch, cancellationToken).ConfigureAwait(false);
        _journal.Write(new
        {
            @event = "repair.finished",
            at = Timestamp(),
            episodeId,
            outcome = OutcomeName(repair.Outcome),
            branch = repair.Branch,
            commit = repair.Commit,
            exitCode = repair.CommandExitCode,
            timedOut = repair.CommandTimedOut,
            message = repair.Message
        });

        if (repair.Outcome == RepairOutcome.SnapshotChanged)
        {
            WriteClosed(episodeId, "superseded", 0,
                repair.Message ?? "The watched snapshot changed before the repair attempt.");
            _state.Episode = null;
            SaveState();
            TriggerPendingSnapshot();
            return;
        }

        if (repair.Outcome == RepairOutcome.Failed)
        {
            episode.Status = EpisodeStatus.RepairExhausted;
            episode.AttemptsUsed = 1;
            episode.RepairBranch = repair.Branch ?? branch;
            SaveState();
            string line = ExhaustedLine(episodeId, repair.Branch ?? branch, failedStepKind);
            Console.Error.WriteLine(line);
            Console.Error.Flush();
            WriteClosed(episodeId, "repair-exhausted", 1, repair.Message is null ? line : $"{line} {repair.Message}");
            return;
        }

        if (repair.Outcome == RepairOutcome.Committed)
        {
            episode.RepairBranch = repair.Branch ?? branch;
            episode.RepairCommit = repair.Commit;
        }
        else
        {
            episode.RepairBranch = null;
            episode.RepairCommit = null;
        }

        SaveState();

        string retestDirectory = repair.RetestWorkingDirectory ?? _root;
        VerificationRun retest;
        try
        {
            retest = await RunVerificationAsync(retestDirectory, episodeId, cancellationToken).ConfigureAwait(false);
            WriteVerification("after-repair", episodeId, retest);
        }
        finally
        {
            if (repair.Outcome == RepairOutcome.Committed && repair.WorktreePath is not null)
            {
                await _repairCoordinator.RemoveWorktreeAsync(repair.WorktreePath, CancellationToken.None)
                    .ConfigureAwait(false);
            }
        }

        if (retest.Passed)
        {
            episode.Status = EpisodeStatus.Succeeded;
            episode.AttemptsUsed = 1;
            SaveState();
            WritePassed(episodeId);
            WriteClosed(episodeId, "succeeded", 1, "Verification passed after repair.");
        }
        else
        {
            episode.Status = EpisodeStatus.RepairExhausted;
            episode.AttemptsUsed = 1;
            SaveState();
            string line = ExhaustedLine(episodeId, repair.Branch ?? branch, retest.FailedStep ?? "unknown");
            Console.Error.WriteLine(line);
            Console.Error.Flush();
            WriteClosed(episodeId, "repair-exhausted", 1, line);
        }
    }

    private async Task<VerificationRun> RunVerificationAsync(string workingDirectory, string episodeId,
        CancellationToken cancellationToken)
    {
        var results = new List<StepResult>();
        bool passed = true;
        string? failedStep = null;
        string? failureKind = null;
        foreach (VerificationStep step in _configuration.Verification.Steps)
        {
            ProcessCommandResult command = await ExecuteStepAsync(step, workingDirectory, episodeId, cancellationToken)
                .ConfigureAwait(false);
            results.Add(CreateStepResult(step.Kind, command));
            failureKind = ClassifyFailure(step, command);
            if (failureKind is not null)
            {
                passed = false;
                failedStep = step.Kind;
                break;
            }
        }

        if (results.Count == 0)
        {
            passed = false;
            failureKind = "exit-code";
        }

        return new VerificationRun(passed, failedStep, passed ? null : failureKind, results);
    }

    private async Task<ProcessCommandResult> ExecuteStepAsync(VerificationStep step, string workingDirectory,
        string episodeId, CancellationToken cancellationToken)
    {
        ProcessCommandResult command = await ProcessCommand.RunAsync(step.Executable, step.Arguments,
            workingDirectory, null, TimeSpan.FromSeconds(step.TimeoutSeconds), cancellationToken).ConfigureAwait(false);
        if (!command.Started)
        {
            string message =
                $"step '{step.Kind}' executable '{step.Executable}' could not be started: {command.StandardError}";
            _journal.Write(new
            {
                @event = "configuration.error",
                at = Timestamp(),
                episodeId,
                step = step.Kind,
                executable = step.Executable,
                message
            });
            throw new WatcherConfigurationException(message);
        }

        return command;
    }

    private static StepResult CreateStepResult(string kind, ProcessCommandResult command)
    {
        string combined = command.StandardOutput + command.StandardError;
        if (combined.Length > MaximumOutputTail)
        {
            combined = combined[^MaximumOutputTail..];
        }

        return new StepResult(kind, true, command.ExitCode, command.TimedOut, command.DurationMs, combined,
            command.StandardOutput, command.StandardError);
    }

    private static string? ClassifyFailure(VerificationStep step, ProcessCommandResult command)
    {
        if (command.TimedOut)
        {
            return "timeout";
        }

        if (command.ExitCode != 0)
        {
            return "exit-code";
        }

        if (!string.Equals(step.Kind, "test", StringComparison.Ordinal))
        {
            return null;
        }

        MstestSummary summary = TestRunSummaryParser.Parse(
            command.StandardOutput + "\n" + command.StandardError);
        if (!summary.HeaderFound)
        {
            return "missing-summary";
        }

        string status = summary.Status.Trim().TrimEnd('!').Trim();
        if (!string.Equals(status, "Passed", StringComparison.OrdinalIgnoreCase))
        {
            return "exit-code";
        }

        if (summary.Total is not { } total || summary.Failed is not { } failed ||
            summary.Succeeded is not { } succeeded || summary.Skipped is not { } skipped)
        {
            return "missing-summary";
        }

        if (total == 0)
        {
            return "no-tests";
        }

        if (failed != 0 || succeeded <= 0 || skipped != 0)
        {
            return "exit-code";
        }

        return null;
    }

    private void WriteVerification(string check, string episodeId, VerificationRun run)
    {
        var steps = run.Results.Select(result => new
        {
            kind = result.Kind,
            started = result.Started,
            exitCode = result.ExitCode,
            timedOut = result.TimedOut,
            durationMs = result.DurationMs,
            outputTail = result.OutputTail,
            stdoutTail = TruncateTail(result.StandardOutputTail, MaximumOutputTail),
            stderrTail = TruncateTail(result.StandardErrorTail, MaximumOutputTail)
        }).ToArray();

        _journal.Write(new
        {
            @event = "verification.completed",
            at = Timestamp(),
            episodeId,
            check,
            passed = run.Passed,
            failedStep = run.FailedStep,
            failureKind = run.FailureKind,
            steps
        });
    }

    private static string TruncateTail(string value, int maximumLength)
    {
        return value.Length <= maximumLength ? value : value[^maximumLength..];
    }

    private void WritePassed(string episodeId)
    {
        Console.Out.WriteLine($"VERIFICATION PASSED episode={episodeId}");
        Console.Out.Flush();
    }

    private void WriteClosed(string episodeId, string outcome, int attemptsUsed, string message)
    {
        _journal.Write(new
        {
            @event = "episode.closed",
            at = Timestamp(),
            episodeId,
            outcome,
            attemptsUsed,
            message
        });
    }

    private static string ExhaustedLine(string episodeId, string branch, string failedStep)
    {
        return $"REPAIR EXHAUSTED episode={episodeId} branch={branch} step={failedStep}";
    }

    private static string OutcomeName(RepairOutcome outcome)
    {
        return outcome switch
        {
            RepairOutcome.Committed => "committed",
            RepairOutcome.NoChange => "no-change",
            RepairOutcome.Failed => "failed",
            RepairOutcome.SnapshotChanged => "snapshot-changed",
            _ => "failed"
        };
    }

    private string Timestamp()
    {
        return _timeProvider.GetUtcNow().UtcDateTime.ToString("O", CultureInfo.InvariantCulture);
    }

    private void Unsubscribe()
    {
        List<FileSystemWatcher> previous;
        lock (_subscriptionGate)
        {
            previous = _watchers;
            _watchers = [];
            _watchedDirectories.Clear();
        }

        DisposeWatchers(previous);
    }

    private void DisposeWatchers(List<FileSystemWatcher> watchers)
    {
        foreach (FileSystemWatcher watcher in watchers)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Changed -= OnPathChanged;
            watcher.Created -= OnPathChanged;
            watcher.Deleted -= OnPathChanged;
            watcher.Renamed -= OnPathRenamed;
            watcher.Error -= OnWatcherError;
            watcher.Dispose();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        lock (_subscriptionGate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        Unsubscribe();
        _signal.Dispose();
        _journal.Dispose();
    }

    private sealed record VerificationRun(bool Passed, string? FailedStep, string? FailureKind,
        List<StepResult> Results);
}

internal sealed class JournalWriter : IDisposable
{
    private readonly FileStream _stream;
    private readonly StreamWriter _writer;
    private readonly object _gate = new();
    private bool _disposed;

    public JournalWriter(string stateDirectory)
    {
        Directory.CreateDirectory(stateDirectory);
        string path = Path.Combine(stateDirectory, "journal.jsonl");
        _stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        _writer = new StreamWriter(_stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            bufferSize: 4096, leaveOpen: true) { AutoFlush = false };
    }

    public void Write(object entry)
    {
        string line = JsonSerializer.Serialize(entry);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _writer.Write(line);
            _writer.Write('\n');
            _writer.Flush();
            _stream.Flush(flushToDisk: true);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _writer.Dispose();
            _stream.Dispose();
        }
    }
}
