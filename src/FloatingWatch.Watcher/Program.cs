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
