using System.Text;
using System.Text.Json;

namespace FloatingWatch.Watcher;

internal sealed class EpisodeStateException : Exception
{
    public EpisodeStateException(string message) : base(message)
    {
    }
}

internal sealed class WatcherAlreadyRunningException : Exception
{
    public WatcherAlreadyRunningException(string message) : base(message)
    {
    }
}

internal static class EpisodeStatus
{
    public const string Verifying = "verifying";
    public const string Repairing = "repairing";
    public const string Succeeded = "succeeded";
    public const string RepairExhausted = "repair-exhausted";
    public const string VerificationFailed = "verification-failed";

    public static bool IsTerminal(string status)
    {
        return status is Succeeded or RepairExhausted or VerificationFailed;
    }

    public static bool IsKnown(string status)
    {
        return status is Verifying or Repairing or Succeeded or RepairExhausted or VerificationFailed;
    }
}

internal sealed class EpisodeState
{
    public int Version { get; set; } = 1;

    public string Root { get; set; } = "";

    public string? LastFingerprint { get; set; }

    public EpisodeRecord? Episode { get; set; }
}

internal sealed class EpisodeRecord
{
    public string Id { get; set; } = "";

    public string Fingerprint { get; set; } = "";

    public string Status { get; set; } = EpisodeStatus.Verifying;

    public int AttemptsUsed { get; set; }

    public string? RepairBranch { get; set; }

    public string? RepairCommit { get; set; }
}

internal sealed class EpisodeStateStore
{
    private readonly string _normalizedRoot;

    public EpisodeStateStore(string stateDirectory, string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stateDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        StateDirectory = Path.GetFullPath(stateDirectory);
        _normalizedRoot = Path.GetFullPath(root);
        if (_normalizedRoot.Length > 3)
        {
            _normalizedRoot = _normalizedRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
    }

    public string StateDirectory { get; }

    public string StatePath => Path.Combine(StateDirectory, "state.json");

    public bool Exists => File.Exists(StatePath);

    public EpisodeState Load()
    {
        if (!File.Exists(StatePath))
        {
            return new EpisodeState { Version = 1, Root = _normalizedRoot, LastFingerprint = null, Episode = null };
        }

        byte[] bytes;
        try
        {
            using var stream = new FileStream(StatePath, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            bytes = memory.ToArray();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new EpisodeStateException($"cannot read state '{StatePath}': {exception.Message}");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(bytes);
        }
        catch (JsonException exception)
        {
            throw new EpisodeStateException($"state.json is not valid JSON: {exception.Message}");
        }

        using (document)
        {
            JsonElement element = document.RootElement;
            if (element.ValueKind != JsonValueKind.Object)
            {
                throw new EpisodeStateException("state.json root must be a JSON object");
            }

            EnsureOnlyFields(element, "state", "version", "root", "lastFingerprint", "episode");
            int version = RequiredInt(element, "version", "state");
            if (version != 1)
            {
                throw new EpisodeStateException($"unsupported state version {version}; expected 1");
            }

            string root = RequiredString(element, "root", "state");
            if (!string.Equals(NormalizeRoot(root), _normalizedRoot, StringComparison.OrdinalIgnoreCase))
            {
                throw new EpisodeStateException(
                    $"state root '{root}' does not match the configured root '{_normalizedRoot}'");
            }

            if (!element.TryGetProperty("lastFingerprint", out JsonElement lastFingerprintElement))
            {
                throw new EpisodeStateException("state.json is missing required field 'lastFingerprint'");
            }

            string? lastFingerprint = ReadNullableString(lastFingerprintElement, "lastFingerprint", "state");
            if (!element.TryGetProperty("episode", out JsonElement episodeElement))
            {
                throw new EpisodeStateException("state.json is missing required field 'episode'");
            }

            EpisodeRecord? episode;
            if (episodeElement.ValueKind == JsonValueKind.Null)
            {
                episode = null;
            }
            else if (episodeElement.ValueKind == JsonValueKind.Object)
            {
                episode = ReadEpisode(episodeElement);
            }
            else
            {
                throw new EpisodeStateException("episode must be a JSON object or null");
            }

            return new EpisodeState
            {
                Version = 1,
                Root = _normalizedRoot,
                LastFingerprint = lastFingerprint,
                Episode = episode
            };
        }
    }

    public void Save(EpisodeState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Version = 1;
        state.Root = _normalizedRoot;
        byte[] bytes = Serialize(state);
        string tempPath = Path.Combine(StateDirectory, $".state-{Guid.NewGuid():N}.tmp");
        try
        {
            Directory.CreateDirectory(StateDirectory);
            using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(flushToDisk: true);
            }

            File.Move(tempPath, StatePath, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            throw new EpisodeStateException($"cannot write state '{StatePath}': {exception.Message}");
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    private EpisodeRecord ReadEpisode(JsonElement element)
    {
        EnsureOnlyFields(element, "episode", "id", "fingerprint", "status", "attemptsUsed", "repairBranch",
            "repairCommit");
        string id = RequiredString(element, "id", "episode");
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new EpisodeStateException("episode.id must not be empty");
        }

        string fingerprint = RequiredString(element, "fingerprint", "episode");
        if (string.IsNullOrWhiteSpace(fingerprint))
        {
            throw new EpisodeStateException("episode.fingerprint must not be empty");
        }

        string status = RequiredString(element, "status", "episode");
        if (!EpisodeStatus.IsKnown(status))
        {
            throw new EpisodeStateException($"unknown episode status '{status}'");
        }

        int attemptsUsed = RequiredInt(element, "attemptsUsed", "episode");
        if (attemptsUsed is not (0 or 1))
        {
            throw new EpisodeStateException("episode.attemptsUsed must be 0 or 1");
        }

        if (!element.TryGetProperty("repairBranch", out JsonElement branchElement))
        {
            throw new EpisodeStateException("episode is missing required field 'repairBranch'");
        }

        string? repairBranch = ReadNullableString(branchElement, "repairBranch", "episode");
        if (!element.TryGetProperty("repairCommit", out JsonElement commitElement))
        {
            throw new EpisodeStateException("episode is missing required field 'repairCommit'");
        }

        string? repairCommit = ReadNullableString(commitElement, "repairCommit", "episode");
        return new EpisodeRecord
        {
            Id = id,
            Fingerprint = fingerprint,
            Status = status,
            AttemptsUsed = attemptsUsed,
            RepairBranch = repairBranch,
            RepairCommit = repairCommit
        };
    }

    private static byte[] Serialize(EpisodeState state)
    {
        using var memory = new MemoryStream();
        using (var writer = new Utf8JsonWriter(memory, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", 1);
            writer.WriteString("root", state.Root);
            WriteNullableString(writer, "lastFingerprint", state.LastFingerprint);
            if (state.Episode is null)
            {
                writer.WriteNull("episode");
            }
            else
            {
                writer.WritePropertyName("episode");
                writer.WriteStartObject();
                writer.WriteString("id", state.Episode.Id);
                writer.WriteString("fingerprint", state.Episode.Fingerprint);
                writer.WriteString("status", state.Episode.Status);
                writer.WriteNumber("attemptsUsed", state.Episode.AttemptsUsed);
                WriteNullableString(writer, "repairBranch", state.Episode.RepairBranch);
                WriteNullableString(writer, "repairCommit", state.Episode.RepairCommit);
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }

        return memory.ToArray();
    }

    private static void WriteNullableString(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is null)
        {
            writer.WriteNull(name);
        }
        else
        {
            writer.WriteString(name, value);
        }
    }

    private static void EnsureOnlyFields(JsonElement element, string section, params string[] allowedFields)
    {
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (!allowedFields.Contains(property.Name, StringComparer.Ordinal))
            {
                throw new EpisodeStateException($"unknown field '{property.Name}' in {section}");
            }
        }
    }

    private static string RequiredString(JsonElement element, string propertyName, string section)
    {
        if (!element.TryGetProperty(propertyName, out JsonElement value) || value.ValueKind != JsonValueKind.String)
        {
            throw new EpisodeStateException($"{propertyName} must be a string in {section}");
        }

        return value.GetString() ?? "";
    }

    private static int RequiredInt(JsonElement element, string propertyName, string section)
    {
        if (!element.TryGetProperty(propertyName, out JsonElement value) || value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt32(out int result))
        {
            throw new EpisodeStateException($"{propertyName} must be an integer in {section}");
        }

        return result;
    }

    private static string? ReadNullableString(JsonElement element, string propertyName, string section)
    {
        if (element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            throw new EpisodeStateException($"{propertyName} must be a string or null in {section}");
        }

        string value = element.GetString() ?? "";
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new EpisodeStateException($"{propertyName} must not be empty in {section}");
        }

        return value;
    }

    private static string NormalizeRoot(string root)
    {
        string normalized = Path.GetFullPath(root);
        if (normalized.Length > 3)
        {
            normalized = normalized.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        return normalized;
    }
}

internal sealed class WatcherProcessLock : IDisposable
{
    private FileStream? _stream;

    private WatcherProcessLock(FileStream stream)
    {
        _stream = stream;
    }

    public static WatcherProcessLock Acquire(string stateDirectory)
    {
        string path = Path.Combine(stateDirectory, "watcher.lock");
        try
        {
            var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            return new WatcherProcessLock(stream);
        }
        catch (IOException exception)
        {
            throw new WatcherAlreadyRunningException($"another watcher holds '{path}': {exception.Message}");
        }
    }

    public void Dispose()
    {
        _stream?.Dispose();
        _stream = null;
    }
}
