using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace FloatingWatch.Watcher;

internal static class Program
{
    private const int ExitOk = 0;
    private const int ExitUnexpected = 1;
    private const int ExitUsageOrConfiguration = 2;

    public static int Main(string[] args)
    {
        try
        {
            Console.OutputEncoding = Encoding.UTF8;
        }
        catch (IOException)
        {
            // Redirected pipes have no console code page; the writer still emits UTF-8 bytes.
        }

        try
        {
            return Run(args);
        }
        catch (WatcherConfigurationException exception)
        {
            Console.Error.WriteLine($"error: {exception.Message}");
            return ExitUsageOrConfiguration;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"error: {exception.Message}");
            return ExitUsageOrConfiguration;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"unexpected error: {exception}");
            return ExitUnexpected;
        }
    }

    private static int Run(string[] args)
    {
        if (!TryParseArguments(args, out string? configPath))
        {
            Console.Error.WriteLine("usage: FloatingWatch.Watcher watch [--config <path>]");
            return ExitUsageOrConfiguration;
        }

        configPath ??= Path.Combine(Environment.CurrentDirectory, "watcher.json");
        WatcherConfiguration configuration = WatcherConfiguration.Load(configPath);
        using var loop = new WatcherLoop(configuration, TimeProvider.System);
        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler handler = (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += handler;
        try
        {
            loop.RunAsync(cancellation.Token).GetAwaiter().GetResult();
            return ExitOk;
        }
        finally
        {
            Console.CancelKeyPress -= handler;
        }
    }

    private static bool TryParseArguments(string[] args, out string? configPath)
    {
        configPath = null;
        if (args.Length == 0 || !string.Equals(args[0], "watch", StringComparison.Ordinal))
        {
            return false;
        }

        for (int index = 1; index < args.Length; index++)
        {
            if (!string.Equals(args[index], "--config", StringComparison.Ordinal) ||
                index + 1 >= args.Length || configPath is not null ||
                string.IsNullOrWhiteSpace(args[index + 1]))
            {
                return false;
            }

            configPath = args[++index];
        }

        return true;
    }
}

internal sealed class WatcherConfigurationException : Exception
{
    public WatcherConfigurationException(string message) : base(message)
    {
    }
}

internal sealed class WatcherConfiguration
{
    private static readonly string[] DefaultExcludeDirectories =
        ["bin", "obj", ".git", ".artifacts", "artifacts", ".vs"];

    public string Root { get; init; } = "";

    public IReadOnlyList<string> Watch { get; init; } = [];

    public IReadOnlyList<string> ExcludeDirectories { get; init; } = [];

    public int DebounceMilliseconds { get; init; } = 1500;

    public string StateDirectory { get; init; } = "";

    public VerificationConfiguration Verification { get; init; } = new();

    public RepairConfiguration Repair { get; init; } = new();

    public static WatcherConfiguration Load(string configPath)
    {
        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(configPath);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new WatcherConfigurationException($"invalid configuration path: {exception.Message}");
        }

        if (!File.Exists(fullPath))
        {
            throw new WatcherConfigurationException($"configuration file not found: {fullPath}");
        }

        string configDirectory = Path.GetDirectoryName(fullPath) ?? Environment.CurrentDirectory;
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(File.ReadAllBytes(fullPath),
                new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            throw new WatcherConfigurationException($"cannot read configuration '{fullPath}': {exception.Message}");
        }

        using (document)
        {
            JsonElement element = document.RootElement;
            if (element.ValueKind != JsonValueKind.Object)
            {
                throw new WatcherConfigurationException("configuration root must be a JSON object");
            }

            string root = NormalizePath(Path.Combine(configDirectory, OptionalString(element, "root") ?? "."), "root");
            if (!Directory.Exists(root))
            {
                throw new WatcherConfigurationException($"root directory does not exist: {root}");
            }

            List<string> watch = ReadWatch(element, root);
            List<string> excludeDirectories = ReadExcludeDirectories(element);
            int debounceMilliseconds = OptionalInt(element, "debounceMilliseconds", 1500);
            if (debounceMilliseconds is < 0 or > 60000)
            {
                throw new WatcherConfigurationException("debounceMilliseconds must be between 0 and 60000");
            }

            string stateDirectoryText = OptionalString(element, "stateDirectory") ?? "artifacts/watcher";
            if (Path.IsPathRooted(stateDirectoryText))
            {
                throw new WatcherConfigurationException("stateDirectory must be a relative path");
            }

            string stateDirectory = NormalizePath(Path.Combine(root, stateDirectoryText), "stateDirectory");
            if (!IsStrictlyInside(root, stateDirectory))
            {
                throw new WatcherConfigurationException("stateDirectory must stay inside the configured root");
            }

            VerificationConfiguration verification = ReadVerification(element);
            RepairConfiguration repair = ReadRepair(element);

            return new WatcherConfiguration
            {
                Root = root,
                Watch = watch,
                ExcludeDirectories = excludeDirectories,
                DebounceMilliseconds = debounceMilliseconds,
                StateDirectory = stateDirectory,
                Verification = verification,
                Repair = repair
            };
        }
    }

    private static List<string> ReadWatch(JsonElement element, string root)
    {
        if (!element.TryGetProperty("watch", out JsonElement watchElement) ||
            watchElement.ValueKind != JsonValueKind.Array)
        {
            throw new WatcherConfigurationException("watch must be a non-empty array of relative paths");
        }

        var watch = new List<string>();
        foreach (JsonElement item in watchElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                throw new WatcherConfigurationException("watch entries must be strings");
            }

            string entry = item.GetString() ?? "";
            if (string.IsNullOrWhiteSpace(entry) || Path.IsPathRooted(entry))
            {
                throw new WatcherConfigurationException($"watch entry must be a relative path: '{entry}'");
            }

            string resolved = NormalizePath(Path.Combine(root, entry), "watch entry");
            if (!IsInside(root, resolved))
            {
                throw new WatcherConfigurationException($"watch entry escapes the configured root: '{entry}'");
            }

            watch.Add(resolved);
        }

        if (watch.Count == 0)
        {
            throw new WatcherConfigurationException("watch must contain at least one path");
        }

        return watch;
    }

    private static List<string> ReadExcludeDirectories(JsonElement element)
    {
        if (!element.TryGetProperty("excludeDirectories", out JsonElement excludeElement))
        {
            return [.. DefaultExcludeDirectories];
        }

        if (excludeElement.ValueKind != JsonValueKind.Array)
        {
            throw new WatcherConfigurationException("excludeDirectories must be an array of directory names");
        }

        var excludes = new List<string>();
        foreach (JsonElement item in excludeElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                throw new WatcherConfigurationException("excludeDirectories entries must be strings");
            }

            string name = item.GetString() ?? "";
            if (string.IsNullOrWhiteSpace(name) || name.Contains('/') || name.Contains('\\') || name is "." or "..")
            {
                throw new WatcherConfigurationException($"excludeDirectories entry must be a directory name: '{name}'");
            }

            excludes.Add(name);
        }

        return excludes;
    }

    private static VerificationConfiguration ReadVerification(JsonElement element)
    {
        string solution = "FloatingWatch.slnx";
        string? dotnetPath = null;
        int defaultTimeoutSeconds = 900;
        var steps = new List<VerificationStep>();

        if (element.TryGetProperty("verification", out JsonElement verificationElement))
        {
            if (verificationElement.ValueKind != JsonValueKind.Object)
            {
                throw new WatcherConfigurationException("verification must be a JSON object");
            }

            string? configuredSolution = OptionalString(verificationElement, "solution");
            if (configuredSolution is not null)
            {
                solution = configuredSolution;
            }

            if (string.IsNullOrWhiteSpace(solution))
            {
                throw new WatcherConfigurationException("verification.solution must not be empty");
            }

            if (verificationElement.TryGetProperty("dotnetPath", out JsonElement dotnetElement))
            {
                if (dotnetElement.ValueKind == JsonValueKind.String)
                {
                    dotnetPath = dotnetElement.GetString();
                }
                else if (dotnetElement.ValueKind != JsonValueKind.Null)
                {
                    throw new WatcherConfigurationException("verification.dotnetPath must be a string or null");
                }
            }

            defaultTimeoutSeconds = OptionalInt(verificationElement, "timeoutSeconds", 900);
            if (defaultTimeoutSeconds is < 1 or > 3600)
            {
                throw new WatcherConfigurationException("verification.timeoutSeconds must be between 1 and 3600");
            }

            if (verificationElement.TryGetProperty("steps", out JsonElement stepsElement))
            {
                if (stepsElement.ValueKind != JsonValueKind.Array)
                {
                    throw new WatcherConfigurationException("verification.steps must be an array");
                }

                foreach (JsonElement stepElement in stepsElement.EnumerateArray())
                {
                    steps.Add(ReadStep(stepElement, defaultTimeoutSeconds));
                }
            }
        }

        if (steps.Count == 0)
        {
            string dotnet = ResolveDotnetPath(dotnetPath);
            steps.Add(new VerificationStep
            {
                Kind = "restore",
                Executable = dotnet,
                Arguments = ["restore", solution, "--locked-mode", "--source", "https://api.nuget.org/v3/index.json"],
                TimeoutSeconds = defaultTimeoutSeconds
            });
            steps.Add(new VerificationStep
            {
                Kind = "build",
                Executable = dotnet,
                Arguments = ["build", solution, "--no-restore", "-warnaserror"],
                TimeoutSeconds = defaultTimeoutSeconds
            });
            steps.Add(new VerificationStep
            {
                Kind = "test",
                Executable = dotnet,
                Arguments = ["test", "--solution", solution, "--no-build", "--no-restore", "--output", "Detailed"],
                TimeoutSeconds = defaultTimeoutSeconds
            });
        }

        return new VerificationConfiguration
        {
            Solution = solution,
            DotnetPath = dotnetPath,
            TimeoutSeconds = defaultTimeoutSeconds,
            Steps = steps
        };
    }

    private static VerificationStep ReadStep(JsonElement element, int defaultTimeoutSeconds)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new WatcherConfigurationException("verification step must be a JSON object");
        }

        string kind = RequiredString(element, "kind");
        if (kind is not ("restore" or "build" or "test"))
        {
            throw new WatcherConfigurationException($"unknown verification step kind: '{kind}'");
        }

        string executable = RequiredString(element, "executable");
        if (string.IsNullOrWhiteSpace(executable))
        {
            throw new WatcherConfigurationException($"verification step '{kind}' has an empty executable");
        }

        var arguments = new List<string>();
        if (element.TryGetProperty("arguments", out JsonElement argumentsElement))
        {
            if (argumentsElement.ValueKind != JsonValueKind.Array)
            {
                throw new WatcherConfigurationException($"verification step '{kind}' arguments must be an array");
            }

            foreach (JsonElement argument in argumentsElement.EnumerateArray())
            {
                if (argument.ValueKind != JsonValueKind.String)
                {
                    throw new WatcherConfigurationException($"verification step '{kind}' arguments must be strings");
                }

                arguments.Add(argument.GetString() ?? "");
            }
        }

        int timeoutSeconds = OptionalInt(element, "timeoutSeconds", defaultTimeoutSeconds);
        if (timeoutSeconds is < 1 or > 3600)
        {
            throw new WatcherConfigurationException($"verification step '{kind}' timeoutSeconds must be between 1 and 3600");
        }

        return new VerificationStep
        {
            Kind = kind,
            Executable = executable,
            Arguments = arguments,
            TimeoutSeconds = timeoutSeconds
        };
    }

    private static RepairConfiguration ReadRepair(JsonElement element)
    {
        if (!element.TryGetProperty("repair", out JsonElement repairElement))
        {
            return new RepairConfiguration();
        }

        if (repairElement.ValueKind != JsonValueKind.Object)
        {
            throw new WatcherConfigurationException("repair must be a JSON object");
        }

        if (repairElement.TryGetProperty("command", out JsonElement commandElement))
        {
            if (commandElement.ValueKind == JsonValueKind.String)
            {
                if (!string.IsNullOrEmpty(commandElement.GetString()))
                {
                    throw new WatcherConfigurationException("repair.command is not supported yet and must be null");
                }
            }
            else if (commandElement.ValueKind != JsonValueKind.Null)
            {
                throw new WatcherConfigurationException("repair.command must be a string or null");
            }
        }

        var arguments = new List<string>();
        if (repairElement.TryGetProperty("arguments", out JsonElement argumentsElement))
        {
            if (argumentsElement.ValueKind != JsonValueKind.Array)
            {
                throw new WatcherConfigurationException("repair.arguments must be an array");
            }

            foreach (JsonElement argument in argumentsElement.EnumerateArray())
            {
                if (argument.ValueKind != JsonValueKind.String)
                {
                    throw new WatcherConfigurationException("repair.arguments must contain strings");
                }

                arguments.Add(argument.GetString() ?? "");
            }
        }

        int timeoutSeconds = OptionalInt(repairElement, "timeoutSeconds", 900);
        if (timeoutSeconds is < 1 or > 3600)
        {
            throw new WatcherConfigurationException("repair.timeoutSeconds must be between 1 and 3600");
        }

        return new RepairConfiguration
        {
            Command = null,
            Arguments = arguments,
            TimeoutSeconds = timeoutSeconds
        };
    }

    private static string ResolveDotnetPath(string? configuredPath)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            return configuredPath;
        }

        string? environmentPath = Environment.GetEnvironmentVariable("FLOATINGWATCH_DOTNET");
        if (!string.IsNullOrWhiteSpace(environmentPath))
        {
            return environmentPath;
        }

        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(userProfile))
        {
            string candidate = Path.Combine(userProfile, ".dotnet-sdk-11.0.100", "dotnet.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return "dotnet";
    }

    private static string NormalizePath(string path, string name)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new WatcherConfigurationException($"invalid {name}: {exception.Message}");
        }
    }

    private static bool IsInside(string root, string path)
    {
        return string.Equals(path, root, StringComparison.OrdinalIgnoreCase) || IsStrictlyInside(root, path);
    }

    private static bool IsStrictlyInside(string root, string path)
    {
        string prefix = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    private static string? OptionalString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out JsonElement value))
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new WatcherConfigurationException($"{propertyName} must be a string");
        }

        return value.GetString();
    }

    private static string RequiredString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out JsonElement value) || value.ValueKind != JsonValueKind.String)
        {
            throw new WatcherConfigurationException($"{propertyName} must be a string");
        }

        return value.GetString() ?? "";
    }

    private static int OptionalInt(JsonElement element, string propertyName, int defaultValue)
    {
        if (!element.TryGetProperty(propertyName, out JsonElement value))
        {
            return defaultValue;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out int result))
        {
            throw new WatcherConfigurationException($"{propertyName} must be an integer");
        }

        return result;
    }
}

internal sealed class VerificationConfiguration
{
    public string Solution { get; init; } = "FloatingWatch.slnx";

    public string? DotnetPath { get; init; }

    public int TimeoutSeconds { get; init; } = 900;

    public IReadOnlyList<VerificationStep> Steps { get; init; } = [];
}

internal sealed class VerificationStep
{
    public string Kind { get; init; } = "";

    public string Executable { get; init; } = "";

    public IReadOnlyList<string> Arguments { get; init; } = [];

    public int TimeoutSeconds { get; init; } = 900;
}

internal sealed class RepairConfiguration
{
    public string? Command { get; init; }

    public IReadOnlyList<string> Arguments { get; init; } = [];

    public int TimeoutSeconds { get; init; } = 900;
}

internal sealed class WatchedPathFilter
{
    private readonly string _root;
    private readonly IReadOnlyList<string> _watchTargets;
    private readonly HashSet<string> _excludedDirectoryNames;

    public WatchedPathFilter(string root, IEnumerable<string> watchTargets, IEnumerable<string> excludedDirectoryNames,
        string? stateDirectory = null)
    {
        _root = TrimSeparators(Path.GetFullPath(root));
        _watchTargets = watchTargets.Select(TrimSeparators).ToArray();
        _excludedDirectoryNames = new HashSet<string>(excludedDirectoryNames, StringComparer.OrdinalIgnoreCase);
    }

    public bool IsWatched(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        string fullPath;
        try
        {
            fullPath = TrimSeparators(Path.GetFullPath(path));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }

        if (!fullPath.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string relative = Path.GetRelativePath(_root, fullPath);
        string[] segments = relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
        {
            return false;
        }

        foreach (string segment in segments)
        {
            if (_excludedDirectoryNames.Contains(segment))
            {
                return false;
            }
        }

        foreach (string target in _watchTargets)
        {
            if (string.Equals(fullPath, target, StringComparison.OrdinalIgnoreCase) ||
                fullPath.StartsWith(target + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string TrimSeparators(string path)
    {
        return path.Length > 3 ? path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) : path;
    }
}

internal sealed class SnapshotFingerprint
{
    private const int BufferSize = 81920;
    private readonly string _root;
    private readonly WatchedPathFilter _filter;
    private readonly IReadOnlyList<string> _watchTargets;

    public SnapshotFingerprint(string root, IEnumerable<string> watchTargets, WatchedPathFilter filter)
    {
        _root = Path.GetFullPath(root);
        _watchTargets = watchTargets.Select(Path.GetFullPath).ToArray();
        _filter = filter;
    }

    public string Compute()
    {
        var files = new List<(string Relative, string Full)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string target in _watchTargets)
        {
            foreach (string file in EnumerateFiles(target))
            {
                if (!_filter.IsWatched(file) || !seen.Add(file))
                {
                    continue;
                }

                files.Add((Path.GetRelativePath(_root, file), file));
            }
        }

        files.Sort(static (left, right) => StringComparer.Ordinal.Compare(left.Relative, right.Relative));
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[BufferSize];
        foreach ((string relative, string full) in files)
        {
            try
            {
                using var stream = new FileStream(full, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete, BufferSize, FileOptions.SequentialScan);
                byte[] pathBytes = Encoding.UTF8.GetBytes(relative.Replace('\\', '/'));
                hash.AppendData(pathBytes);
                hash.AppendData([0]);
                long length = stream.Length;
                hash.AppendData(BitConverter.GetBytes(length));
                int read;
                long total = 0;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    hash.AppendData(buffer, 0, read);
                    total += read;
                }

                if (total != length)
                {
                    hash.AppendData(BitConverter.GetBytes(total));
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                // An inaccessible file neither crashes the watcher nor counts as an edit.
            }
        }

        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private static IEnumerable<string> EnumerateFiles(string target)
    {
        if (File.Exists(target))
        {
            yield return target;
            yield break;
        }

        if (!Directory.Exists(target))
        {
            yield break;
        }

        var pending = new Stack<string>();
        pending.Push(target);
        while (pending.Count > 0)
        {
            string directory = pending.Pop();
            string[] children;
            try
            {
                children = Directory.GetFileSystemEntries(directory);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (string child in children)
            {
                FileAttributes attributes;
                try
                {
                    attributes = File.GetAttributes(child);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                if ((attributes & FileAttributes.Directory) != 0)
                {
                    pending.Push(child);
                }
                else
                {
                    yield return child;
                }
            }
        }
    }
}

internal sealed class Debouncer
{
    private readonly TimeSpan _quietPeriod;
    private DateTimeOffset? _lastEventAt;

    public Debouncer(TimeSpan quietPeriod)
    {
        if (quietPeriod < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(quietPeriod));
        }

        _quietPeriod = quietPeriod;
    }

    public bool HasPending => _lastEventAt.HasValue;

    public void RecordEvent(DateTimeOffset now)
    {
        _lastEventAt = now;
    }

    public TimeSpan? RemainingUntilQuiet(DateTimeOffset now)
    {
        if (_lastEventAt is not { } lastEventAt)
        {
            return null;
        }

        TimeSpan remaining = _quietPeriod - (now - lastEventAt);
        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }

    public bool IsQuietElapsed(DateTimeOffset now)
    {
        return _lastEventAt is { } lastEventAt && now - lastEventAt >= _quietPeriod;
    }

    public bool TryComplete(DateTimeOffset now)
    {
        if (!IsQuietElapsed(now))
        {
            return false;
        }

        _lastEventAt = null;
        return true;
    }

    public void Reset()
    {
        _lastEventAt = null;
    }
}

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
        _filter = new WatchedPathFilter(_root, configuration.Watch, configuration.ExcludeDirectories);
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
