using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace FloatingWatch.Watcher;

internal sealed record StepResult(string Kind, int? ExitCode, bool TimedOut, long DurationMs, string OutputTail);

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

        var results = new List<StepResult>();
        bool passed = true;
        string? failedStep = null;
        foreach (VerificationStep step in _configuration.Verification.Steps)
        {
            StepResult result = await ExecuteStepAsync(step, _root, cancellationToken).ConfigureAwait(false);
            results.Add(result);
            if (result.TimedOut || result.ExitCode != 0)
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

        var steps = results.Select(result => new
        {
            kind = result.Kind,
            exitCode = result.ExitCode,
            timedOut = result.TimedOut,
            durationMs = result.DurationMs,
            outputTail = result.OutputTail
        }).ToArray();

        _journal.Write(new
        {
            @event = "verification.completed",
            at = Timestamp(),
            episodeId,
            check = "initial",
            passed,
            failedStep,
            steps
        });

        if (passed)
        {
            Console.Out.WriteLine($"VERIFICATION PASSED episode={episodeId}");
            Console.Out.Flush();
            _journal.Write(new
            {
                @event = "episode.closed",
                at = Timestamp(),
                episodeId,
                outcome = "succeeded",
                attemptsUsed = 0,
                message = "Verification passed."
            });
        }
        else
        {
            Console.Error.WriteLine($"VERIFICATION FAILED episode={episodeId} step={failedStep ?? "none"}");
            Console.Error.Flush();
            _journal.Write(new
            {
                @event = "episode.closed",
                at = Timestamp(),
                episodeId,
                outcome = "verification-failed",
                attemptsUsed = 0,
                message = failedStep is null ? "Verification failed." : $"Verification failed at step {failedStep}."
            });
        }
    }

    private async Task<StepResult> ExecuteStepAsync(VerificationStep step, string workingDirectory,
        CancellationToken cancellationToken)
    {
        long startedTimestamp = _timeProvider.GetTimestamp();
        var startInfo = new ProcessStartInfo(step.Executable)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = workingDirectory,
            CreateNoWindow = true
        };
        foreach (string argument in step.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = startInfo };
        var tail = new OutputTail(MaximumOutputTail);
        var stdoutDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stderrDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        process.OutputDataReceived += (_, eventArgs) =>
        {
            if (eventArgs.Data is null)
            {
                stdoutDone.TrySetResult();
            }
            else
            {
                tail.Append(eventArgs.Data);
            }
        };
        process.ErrorDataReceived += (_, eventArgs) =>
        {
            if (eventArgs.Data is null)
            {
                stderrDone.TrySetResult();
            }
            else
            {
                tail.Append(eventArgs.Data);
            }
        };

        bool timedOut = false;
        int? exitCode = null;
        string? startFailure = null;
        try
        {
            if (!process.Start())
            {
                startFailure = "the step process was not started";
            }
            else
            {
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutSource.CancelAfter(TimeSpan.FromSeconds(step.TimeoutSeconds));
                try
                {
                    await process.WaitForExitAsync(timeoutSource.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        KillProcessTree(process);
                        throw;
                    }

                    timedOut = true;
                    KillProcessTree(process);
                    try
                    {
                        await process.WaitForExitAsync(CancellationToken.None)
                            .WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
                    }
                    catch (TimeoutException)
                    {
                    }
                    catch (InvalidOperationException)
                    {
                    }
                }

                try
                {
                    exitCode = process.ExitCode;
                }
                catch (InvalidOperationException)
                {
                    exitCode = null;
                }

                await Task.WhenAny(Task.WhenAll(stdoutDone.Task, stderrDone.Task),
                    Task.Delay(TimeSpan.FromSeconds(2), _timeProvider, CancellationToken.None)).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
        {
            startFailure = exception.Message;
        }

        long durationMilliseconds = (long)Math.Round(_timeProvider.GetElapsedTime(startedTimestamp).TotalMilliseconds);
        string outputTail = tail.ToString();
        if (startFailure is not null)
        {
            outputTail = outputTail.Length == 0 ? startFailure : outputTail + "\n" + startFailure;
            if (outputTail.Length > MaximumOutputTail)
            {
                outputTail = outputTail[^MaximumOutputTail..];
            }

            return new StepResult(step.Kind, null, false, durationMilliseconds, outputTail);
        }

        return new StepResult(step.Kind, timedOut && exitCode is null ? null : exitCode ?? -1, timedOut,
            durationMilliseconds, outputTail);
    }

    private static void KillProcessTree(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
        }
        catch (Win32Exception)
        {
        }
        catch (NotSupportedException)
        {
        }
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

    private sealed class OutputTail
    {
        private readonly int _maximumLength;
        private readonly StringBuilder _builder = new();
        private readonly object _gate = new();

        public OutputTail(int maximumLength)
        {
            _maximumLength = maximumLength;
        }

        public void Append(string line)
        {
            lock (_gate)
            {
                _builder.Append(line).Append('\n');
                int excess = _builder.Length - _maximumLength;
                if (excess > 0)
                {
                    _builder.Remove(0, excess);
                }
            }
        }

        public override string ToString()
        {
            lock (_gate)
            {
                return _builder.ToString();
            }
        }
    }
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
