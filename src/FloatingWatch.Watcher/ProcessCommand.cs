using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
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
    // 28 KiB of stdout + 28 KiB of stderr keeps both captured tails under 64 KiB per step.
    public const int OutputTailLimit = 28672;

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

internal sealed record MstestSummary(
    bool HeaderFound,
    string Status,
    int? Total,
    int? Failed,
    int? Succeeded,
    int? Skipped);

internal static class TestRunSummaryParser
{
    public static MstestSummary Parse(string output)
    {
        string[] lines = output.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        int headerIndex = -1;
        string status = "";
        for (int index = 0; index < lines.Length; index++)
        {
            string trimmed = lines[index].Trim();
            if (trimmed.StartsWith("Test run summary:", StringComparison.OrdinalIgnoreCase))
            {
                headerIndex = index;
                status = trimmed["Test run summary:".Length..].Trim();
            }
        }

        if (headerIndex < 0)
        {
            return new MstestSummary(false, "", null, null, null, null);
        }

        int? total = null;
        int? failed = null;
        int? succeeded = null;
        int? skipped = null;
        for (int index = headerIndex + 1; index < lines.Length; index++)
        {
            string trimmed = lines[index].Trim();
            if (trimmed.Length == 0)
            {
                break;
            }

            int colon = trimmed.IndexOf(':');
            if (colon <= 0)
            {
                break;
            }

            string key = trimmed[..colon].Trim();
            if (!key.All(character => char.IsLetterOrDigit(character) || character is ' ' or '_' or '-'))
            {
                break;
            }

            string value = trimmed[(colon + 1)..].Trim();
            if (key.Equals("total", StringComparison.OrdinalIgnoreCase))
            {
                total = ParseCount(value);
            }
            else if (key.Equals("failed", StringComparison.OrdinalIgnoreCase))
            {
                failed = ParseCount(value);
            }
            else if (key.Equals("succeeded", StringComparison.OrdinalIgnoreCase))
            {
                succeeded = ParseCount(value);
            }
            else if (key.Equals("skipped", StringComparison.OrdinalIgnoreCase))
            {
                skipped = ParseCount(value);
            }
        }

        return new MstestSummary(true, status, total, failed, succeeded, skipped);
    }

    private static int? ParseCount(string value)
    {
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count) ? count : null;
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
