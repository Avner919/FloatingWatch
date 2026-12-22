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
    private readonly SemaphoreSlim _signal = new(0, 1);
    private readonly object _gate = new();
    private readonly List<FileSystemWatcher> _watchers = [];
    private string? _lastCheckedFingerprint;
    private bool _disposed;

    public WatcherLoop(WatcherConfiguration configuration, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _configuration = configuration;
        _root = configuration.Root;
        _timeProvider = timeProvider;
        _filter = new WatchedPathFilter(_root, configuration.Watch, configuration.ExcludeDirectories,
            configuration.StateDirectory);
        _snapshot = new SnapshotFingerprint(_root, configuration.Watch, _filter);
        _debouncer = new Debouncer(TimeSpan.FromMilliseconds(configuration.DebounceMilliseconds));
        _journal = new JournalWriter(configuration.StateDirectory);
        _repairCoordinator = new RepairCoordinator(configuration, timeProvider);
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        Subscribe();
        try
        {
            _journal.Write(new
            {
                @event = "watcher.started",
                at = Timestamp(),
                pid = Environment.ProcessId,
                root = _root
            });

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

    private void Subscribe()
    {
        var subscribed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string target in _configuration.Watch)
        {
            string directory;
            bool includeSubdirectories;
            if (Directory.Exists(target))
            {
                directory = target;
                includeSubdirectories = true;
            }
            else
            {
                directory = Path.GetDirectoryName(target) ?? _root;
                includeSubdirectories = false;
            }

            if (!Directory.Exists(directory))
            {
                continue;
            }

            string key = directory + "|" + includeSubdirectories.ToString(CultureInfo.InvariantCulture);
            if (!subscribed.Add(key))
            {
                continue;
            }

            var watcher = new FileSystemWatcher(directory)
            {
                IncludeSubdirectories = includeSubdirectories,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size |
                               NotifyFilters.CreationTime
            };
            watcher.Changed += OnPathChanged;
            watcher.Created += OnPathChanged;
            watcher.Deleted += OnPathChanged;
            watcher.Renamed += OnPathRenamed;
            watcher.EnableRaisingEvents = true;
            _watchers.Add(watcher);
        }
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

    private void RecordEvent(string path)
    {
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
                return _snapshot.Compute();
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
    }

    private async Task RunEpisodeAsync(string fingerprint, CancellationToken cancellationToken)
    {
        string episodeId = Guid.NewGuid().ToString("N")[..12];
        _journal.Write(new
        {
            @event = "episode.opened",
            at = Timestamp(),
            episodeId,
            fingerprint
        });

        VerificationRun initial = await RunVerificationAsync(_root, cancellationToken).ConfigureAwait(false);
        WriteVerification("initial", episodeId, initial);
        if (initial.Passed)
        {
            WritePassed(episodeId);
            WriteClosed(episodeId, "succeeded", 0, "Verification passed.");
            return;
        }

        if (string.IsNullOrWhiteSpace(_configuration.Repair.Command))
        {
            Console.Error.WriteLine($"VERIFICATION FAILED episode={episodeId} step={initial.FailedStep ?? "none"}");
            Console.Error.Flush();
            WriteClosed(episodeId, "verification-failed", 0,
                initial.FailedStep is null
                    ? "Verification failed."
                    : $"Verification failed at step {initial.FailedStep}.");
            return;
        }

        string failedStepKind = initial.FailedStep ?? "unknown";
        string currentFingerprint = _repairCoordinator.ComputeCurrentFingerprint();
        if (!string.Equals(currentFingerprint, fingerprint, StringComparison.Ordinal))
        {
            WriteClosed(episodeId, "superseded", 0, "The watched snapshot changed before the repair attempt.");
            TriggerPendingSnapshot();
            return;
        }

        string branch = await _repairCoordinator.ResolveBranchNameAsync(episodeId, cancellationToken).ConfigureAwait(false);
        string worktreePath = _repairCoordinator.GetWorktreePath(episodeId);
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
            TriggerPendingSnapshot();
            return;
        }

        if (repair.Outcome == RepairOutcome.Failed)
        {
            string line = ExhaustedLine(episodeId, repair.Branch ?? branch, failedStepKind);
            Console.Error.WriteLine(line);
            Console.Error.Flush();
            WriteClosed(episodeId, "repair-exhausted", 1, repair.Message is null ? line : $"{line} {repair.Message}");
            return;
        }

        string retestDirectory = repair.RetestWorkingDirectory ?? _root;
        VerificationRun retest;
        try
        {
            retest = await RunVerificationAsync(retestDirectory, cancellationToken).ConfigureAwait(false);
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
            WritePassed(episodeId);
            WriteClosed(episodeId, "succeeded", 1, "Verification passed after repair.");
        }
        else
        {
            string line = ExhaustedLine(episodeId, repair.Branch ?? branch, retest.FailedStep ?? "unknown");
            Console.Error.WriteLine(line);
            Console.Error.Flush();
            WriteClosed(episodeId, "repair-exhausted", 1, line);
        }
    }

    private async Task<VerificationRun> RunVerificationAsync(string workingDirectory,
        CancellationToken cancellationToken)
    {
        var results = new List<StepResult>();
        bool passed = true;
        string? failedStep = null;
        foreach (VerificationStep step in _configuration.Verification.Steps)
        {
            StepResult result = await ExecuteStepAsync(step, workingDirectory, cancellationToken).ConfigureAwait(false);
            results.Add(result);
            if (!result.Started || result.TimedOut || result.ExitCode != 0)
            {
                passed = false;
                failedStep = step.Kind;
                break;
            }
        }

        if (results.Count == 0)
        {
            passed = false;
        }

        return new VerificationRun(passed, failedStep, results);
    }

    private async Task<StepResult> ExecuteStepAsync(VerificationStep step, string workingDirectory,
        CancellationToken cancellationToken)
    {
        ProcessCommandResult command = await ProcessCommand.RunAsync(step.Executable, step.Arguments,
            workingDirectory, null, TimeSpan.FromSeconds(step.TimeoutSeconds), cancellationToken).ConfigureAwait(false);
        string combined = command.StandardOutput + command.StandardError;
        if (combined.Length > MaximumOutputTail)
        {
            combined = combined[^MaximumOutputTail..];
        }

        return new StepResult(step.Kind, command.Started, command.Started ? command.ExitCode : null,
            command.TimedOut, command.DurationMs, combined, command.StandardOutput, command.StandardError);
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
            stdoutTail = result.StandardOutputTail,
            stderrTail = result.StandardErrorTail
        }).ToArray();

        _journal.Write(new
        {
            @event = "verification.completed",
            at = Timestamp(),
            episodeId,
            check,
            passed = run.Passed,
            failedStep = run.FailedStep,
            steps
        });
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
        foreach (FileSystemWatcher watcher in _watchers)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Changed -= OnPathChanged;
            watcher.Created -= OnPathChanged;
            watcher.Deleted -= OnPathChanged;
            watcher.Renamed -= OnPathRenamed;
            watcher.Dispose();
        }

        _watchers.Clear();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Unsubscribe();
        _signal.Dispose();
        _journal.Dispose();
    }

    private sealed record VerificationRun(bool Passed, string? FailedStep, List<StepResult> Results);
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
