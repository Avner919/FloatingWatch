using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace FloatingWatch.Watcher;

internal sealed class WatcherConfigurationException : Exception
{
    public WatcherConfigurationException(string message) : base(message)
    {
    }
}

internal sealed record SdkProbeResult(bool Started, int? ExitCode, string StandardOutput, string StandardError);

internal sealed class WatcherConfiguration
{
    public const string RequiredSdkVersion = "11.0.100";

    private static readonly string[] DefaultExcludeDirectories =
        ["bin", "obj", ".git", ".artifacts", "artifacts", ".vs"];

    public string Root { get; init; } = "";

    public IReadOnlyList<string> Watch { get; init; } = [];

    public IReadOnlyList<string> ExcludeDirectories { get; init; } = [];

    public int DebounceMilliseconds { get; init; } = 1500;

    public string StateDirectory { get; init; } = "";

    public VerificationConfiguration Verification { get; init; } = new();

    public RepairConfiguration Repair { get; init; } = new();

    public static Task<WatcherConfiguration> LoadAsync(string configPath, CancellationToken cancellationToken = default)
    {
        return LoadAsync(configPath, null, cancellationToken);
    }

    public static async Task<WatcherConfiguration> LoadAsync(string configPath,
        Func<string, string, CancellationToken, Task<SdkProbeResult>>? probeSdkVersion,
        CancellationToken cancellationToken = default)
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
            document = JsonDocument.Parse(File.ReadAllBytes(fullPath));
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

            EnsureOnlyFields(element, "configuration", "root", "watch", "excludeDirectories", "debounceMilliseconds",
                "stateDirectory", "verification", "repair");

            string rootText = OptionalString(element, "root") ?? ".";
            if (string.IsNullOrWhiteSpace(rootText))
            {
                throw new WatcherConfigurationException("root must not be empty");
            }

            string root;
            try
            {
                root = Path.GetFullPath(Path.Combine(configDirectory, rootText));
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                throw new WatcherConfigurationException($"invalid root: {exception.Message}");
            }

            if (!Directory.Exists(root))
            {
                throw new WatcherConfigurationException($"root directory does not exist: {root}");
            }

            List<string> watch = ReadWatch(element, root, configDirectory);
            List<string> excludeDirectories = ReadExcludeDirectories(element);
            int debounceMilliseconds = OptionalInt(element, "debounceMilliseconds", 1500);
            if (debounceMilliseconds is < 0 or > 60000)
            {
                throw new WatcherConfigurationException("debounceMilliseconds must be between 0 and 60000");
            }

            string stateDirectoryText = OptionalString(element, "stateDirectory") ?? "artifacts/watcher";
            string stateDirectory = ResolveInsideRoot(stateDirectoryText, "stateDirectory", root, configDirectory, true);

            VerificationConfiguration verification = await ReadVerificationAsync(element, root, probeSdkVersion,
                cancellationToken).ConfigureAwait(false);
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

    private static List<string> ReadWatch(JsonElement element, string root, string configDirectory)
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
            watch.Add(ResolveInsideRoot(entry, "watch entry", root, configDirectory, false));
        }

        if (watch.Count == 0)
        {
            throw new WatcherConfigurationException("watch must contain at least one path");
        }

        return watch;
    }

    private static string ResolveInsideRoot(string pathText, string name, string root, string configDirectory,
        bool strictlyInside)
    {
        if (string.IsNullOrWhiteSpace(pathText))
        {
            throw new WatcherConfigurationException($"{name} must not be empty");
        }

        if (Path.IsPathRooted(pathText))
        {
            throw new WatcherConfigurationException($"{name} must be a relative path: '{pathText}'");
        }

        if (HasParentSegment(pathText))
        {
            throw new WatcherConfigurationException($"{name} must not contain '..': '{pathText}'");
        }

        string resolved;
        try
        {
            resolved = Path.GetFullPath(Path.Combine(configDirectory, pathText));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new WatcherConfigurationException($"invalid {name}: {exception.Message}");
        }

        bool inside = strictlyInside ? IsStrictlyInside(root, resolved) : IsSameOrInside(root, resolved);
        if (!inside)
        {
            throw new WatcherConfigurationException($"{name} must stay inside the configured root: '{pathText}'");
        }

        return resolved;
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

    private static async Task<VerificationConfiguration> ReadVerificationAsync(JsonElement element, string root,
        Func<string, string, CancellationToken, Task<SdkProbeResult>>? probeSdkVersion,
        CancellationToken cancellationToken)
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

            EnsureOnlyFields(verificationElement, "verification", "solution", "dotnetPath", "timeoutSeconds", "steps");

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
                    if (string.IsNullOrWhiteSpace(dotnetPath))
                    {
                        throw new WatcherConfigurationException("verification.dotnetPath must be null or a non-empty string");
                    }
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
            Func<string, string, CancellationToken, Task<SdkProbeResult>> probe = probeSdkVersion ?? DefaultSdkProbeAsync;
            SdkProbeResult probeResult;
            try
            {
                probeResult = await probe(dotnet, root, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception)
            {
                probeResult = new SdkProbeResult(false, null, "", exception.Message);
            }

            string actualVersion = probeResult.StandardOutput.Trim();
            if (actualVersion.Length == 0)
            {
                actualVersion = probeResult.Started
                    ? $"exit code {probeResult.ExitCode?.ToString(CultureInfo.InvariantCulture) ?? "none"}"
                    : "not started";
            }

            if (!probeResult.Started || probeResult.ExitCode != 0 || actualVersion != RequiredSdkVersion)
            {
                throw new WatcherConfigurationException(
                    $"SDK version check failed: expected {RequiredSdkVersion} but got '{actualVersion}'. Executable: {dotnet}");
            }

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

        EnsureOnlyFields(element, "verification step", "kind", "executable", "arguments", "timeoutSeconds");

        string kind = RequiredString(element, "kind", "verification step");
        if (kind is not ("restore" or "build" or "test"))
        {
            throw new WatcherConfigurationException($"unknown verification step kind: '{kind}'");
        }

        string executable = RequiredString(element, "executable", $"verification step '{kind}'");
        if (string.IsNullOrWhiteSpace(executable))
        {
            throw new WatcherConfigurationException($"verification step '{kind}' has an empty executable");
        }

        if (!element.TryGetProperty("arguments", out JsonElement argumentsElement) ||
            argumentsElement.ValueKind != JsonValueKind.Array)
        {
            throw new WatcherConfigurationException($"verification step '{kind}' arguments must be an array of strings");
        }

        var arguments = new List<string>();
        foreach (JsonElement argument in argumentsElement.EnumerateArray())
        {
            if (argument.ValueKind != JsonValueKind.String)
            {
                throw new WatcherConfigurationException($"verification step '{kind}' arguments must be strings");
            }

            arguments.Add(argument.GetString() ?? "");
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

        EnsureOnlyFields(repairElement, "repair", "command", "arguments", "timeoutSeconds");

        string? command = null;
        if (repairElement.TryGetProperty("command", out JsonElement commandElement))
        {
            if (commandElement.ValueKind == JsonValueKind.String)
            {
                command = commandElement.GetString();
                if (string.IsNullOrWhiteSpace(command))
                {
                    throw new WatcherConfigurationException("repair.command must be null or a non-empty string");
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
                throw new WatcherConfigurationException("repair.arguments must be an array of strings");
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
            Command = command,
            Arguments = arguments,
            TimeoutSeconds = timeoutSeconds
        };
    }

    private static string ResolveDotnetPath(string? configuredPath)
    {
        if (configuredPath is not null)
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

    private static async Task<SdkProbeResult> DefaultSdkProbeAsync(string executable, string workingDirectory,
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
        startInfo.ArgumentList.Add("--version");
        using var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
            {
                return new SdkProbeResult(false, null, "", "the process was not started");
            }
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
        {
            return new SdkProbeResult(false, null, "", exception.Message);
        }

        Task<string> standardOutput = process.StandardOutput.ReadToEndAsync(cancellationToken);
        Task<string> standardError = process.StandardError.ReadToEndAsync(cancellationToken);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            KillProcessTree(process);
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            return new SdkProbeResult(true, null, "", "timed out after 60 seconds");
        }

        string output;
        string error;
        try
        {
            output = await standardOutput.ConfigureAwait(false);
            error = await standardError.ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
            output = "";
            error = exception.Message;
        }

        int? exitCode;
        try
        {
            exitCode = process.ExitCode;
        }
        catch (InvalidOperationException)
        {
            exitCode = null;
        }

        return new SdkProbeResult(true, exitCode, output, error);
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

    private static void EnsureOnlyFields(JsonElement element, string section, params string[] allowedFields)
    {
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (!allowedFields.Contains(property.Name, StringComparer.Ordinal))
            {
                throw new WatcherConfigurationException($"unknown field '{property.Name}' in {section}");
            }
        }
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

    private static string RequiredString(JsonElement element, string propertyName, string section)
    {
        if (!element.TryGetProperty(propertyName, out JsonElement value) || value.ValueKind != JsonValueKind.String)
        {
            throw new WatcherConfigurationException($"{propertyName} must be a string in {section}");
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

    private static bool HasParentSegment(string path)
    {
        return path.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries).Contains("..", StringComparer.Ordinal);
    }

    private static bool IsSameOrInside(string root, string path)
    {
        return string.Equals(path, root, StringComparison.OrdinalIgnoreCase) || IsStrictlyInside(root, path);
    }

    private static bool IsStrictlyInside(string root, string path)
    {
        string prefix = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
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
