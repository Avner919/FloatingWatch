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
    private const int ReadBufferSize = 8192;
    private static readonly TimeSpan ReaderDrainTimeout = TimeSpan.FromSeconds(2);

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

        // Fixed-size buffers and byte-bounded rings: a huge unterminated line never grows the stored tail.
        Task stdoutReader = ReadTailAsync(process.StandardOutput.BaseStream, standardOutput);
        Task stderrReader = ReadTailAsync(process.StandardError.BaseStream, standardError);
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
                await WaitForReadersAsync(stdoutReader, stderrReader).ConfigureAwait(false);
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

        await WaitForReadersAsync(stdoutReader, stderrReader).ConfigureAwait(false);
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

    private static async Task ReadTailAsync(Stream stream, BoundedOutputTail tail)
    {
        byte[] buffer = new byte[ReadBufferSize];
        try
        {
            while (true)
            {
                int read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length)).ConfigureAwait(false);
                if (read <= 0)
                {
                    break;
                }

                tail.Append(buffer.AsSpan(0, read));
            }
        }
        catch (Exception)
        {
            // A closing pipe (after exit, kill or timeout) ends the tail; the exit code still decides.
        }
    }

    private static async Task WaitForReadersAsync(Task stdoutReader, Task stderrReader)
    {
        Task both = Task.WhenAll(stdoutReader, stderrReader);
        try
        {
            await both.WaitAsync(ReaderDrainTimeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // An inherited pipe handle can keep the stream open; do not hold the watcher forever.
        }
        catch (Exception)
        {
        }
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

internal static class Utf8Text
{
    public static string TruncateTailUtf8(string value, int maximumBytes)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (maximumBytes <= 0 || value.Length == 0)
        {
            return "";
        }

        if (Encoding.UTF8.GetByteCount(value) <= maximumBytes)
        {
            return value;
        }

        int start = value.Length;
        int bytes = 0;
        while (start > 0)
        {
            int index = start - 1;
            if (char.IsLowSurrogate(value[index]) && index > 0 && char.IsHighSurrogate(value[index - 1]))
            {
                index--;
            }

            int byteCount = Encoding.UTF8.GetByteCount(value.AsSpan(index, start - index));
            if (bytes + byteCount > maximumBytes)
            {
                break;
            }

            bytes += byteCount;
            start = index;
        }

        return value[start..];
    }
}

internal sealed class BoundedOutputTail
{
    private readonly int _maximumBytes;
    private readonly byte[] _buffer;
    private readonly object _gate = new();
    private int _start;
    private int _count;

    public BoundedOutputTail(int maximumBytes)
    {
        if (maximumBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumBytes));
        }

        _maximumBytes = maximumBytes;
        _buffer = new byte[maximumBytes];
    }

    public int ByteCount
    {
        get
        {
            lock (_gate)
            {
                return _count;
            }
        }
    }

    public void Append(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length == 0)
        {
            return;
        }

        lock (_gate)
        {
            if (bytes.Length >= _maximumBytes)
            {
                bytes[^_maximumBytes..].CopyTo(_buffer);
                _start = 0;
                _count = _maximumBytes;
                return;
            }

            int skip = Math.Max(0, _count + bytes.Length - _maximumBytes);
            if (skip > 0)
            {
                _start = (_start + skip) % _maximumBytes;
                _count -= skip;
            }

            int write = (_start + _count) % _maximumBytes;
            int first = Math.Min(bytes.Length, _maximumBytes - write);
            bytes[..first].CopyTo(_buffer.AsSpan(write, first));
            int second = bytes.Length - first;
            if (second > 0)
            {
                bytes[first..].CopyTo(_buffer.AsSpan(0, second));
            }

            _count += bytes.Length;
        }
    }

    public byte[] ToArray()
    {
        lock (_gate)
        {
            var result = new byte[_count];
            int first = Math.Min(_count, _maximumBytes - _start);
            Array.Copy(_buffer, _start, result, 0, first);
            if (first < _count)
            {
                Array.Copy(_buffer, 0, result, first, _count - first);
            }

            return result;
        }
    }

    public override string ToString()
    {
        byte[] bytes = ToArray();
        int start = 0;
        while (start < bytes.Length && (bytes[start] & 0xC0) == 0x80)
        {
            start++;
        }

        if (start == bytes.Length)
        {
            return "";
        }

        string decoded = Encoding.UTF8.GetString(bytes, start, bytes.Length - start);
        return Utf8Text.TruncateTailUtf8(decoded, _maximumBytes);
    }
}
