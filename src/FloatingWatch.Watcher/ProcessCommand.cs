using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace FloatingWatch.Watcher;

internal sealed record ProcessCommandResult(
    bool Started,
    int? ExitCode,
    bool TimedOut,
    long DurationMs,
    string StandardOutput,
    string StandardError);

internal static class ProcessCommand
{
    public const int OutputTailLimit = 8192;

    public static async Task<ProcessCommandResult> RunAsync(
        string executable,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environmentOverlay,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = workingDirectory,
            CreateNoWindow = true
        };
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        if (environmentOverlay is not null)
        {
            foreach (KeyValuePair<string, string> pair in environmentOverlay)
            {
                startInfo.Environment[pair.Key] = pair.Value;
            }
        }

        var stopwatch = Stopwatch.StartNew();
        using var process = new Process { StartInfo = startInfo };
        var standardOutput = new BoundedOutputTail(OutputTailLimit);
        var standardError = new BoundedOutputTail(OutputTailLimit);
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
                standardOutput.Append(eventArgs.Data);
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
                standardError.Append(eventArgs.Data);
            }
        };

        try
        {
            if (!process.Start())
            {
                return new ProcessCommandResult(false, null, false, stopwatch.ElapsedMilliseconds, "", "the process was not started");
            }
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
        {
            return new ProcessCommandResult(false, null, false, stopwatch.ElapsedMilliseconds, "", exception.Message);
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        bool timedOut = false;
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        try
        {
            await process.WaitForExitAsync(timeoutSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            KillProcessTree(process);
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            timedOut = true;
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
        catch (InvalidOperationException)
        {
        }

        await Task.WhenAny(Task.WhenAll(stdoutDone.Task, stderrDone.Task),
            Task.Delay(TimeSpan.FromSeconds(2))).ConfigureAwait(false);
        int? exitCode = null;
        try
        {
            exitCode = process.HasExited ? process.ExitCode : null;
        }
        catch (InvalidOperationException)
        {
            exitCode = null;
        }

        return new ProcessCommandResult(true, exitCode, timedOut, stopwatch.ElapsedMilliseconds,
            standardOutput.ToString(), standardError.ToString());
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
}

internal sealed class BoundedOutputTail
{
    private readonly int _maximumLength;
    private readonly StringBuilder _builder = new();
    private readonly object _gate = new();

    public BoundedOutputTail(int maximumLength)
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
