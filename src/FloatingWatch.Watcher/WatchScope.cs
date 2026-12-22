using System.Security.Cryptography;
using System.Text;

namespace FloatingWatch.Watcher;

internal sealed class WatchedPathFilter
{
    private static readonly string[] MandatoryExcludeDirectories =
        ["bin", "obj", ".git", ".artifacts", "artifacts", ".vs"];

    private static readonly HashSet<string> ReservedFileNames =
        new(["journal.jsonl", "state.json", "watcher.lock"], StringComparer.OrdinalIgnoreCase);

    private readonly string _root;
    private readonly string _rootPrefix;
    private readonly IReadOnlyList<string> _watchTargets;
    private readonly HashSet<string> _excludedDirectoryNames;
    private readonly string? _stateDirectory;

    public WatchedPathFilter(string root, IEnumerable<string> watchTargets, IEnumerable<string> excludedDirectoryNames,
        string? stateDirectory = null)
    {
        _root = TrimSeparators(Path.GetFullPath(root));
        _rootPrefix = WithTrailingSeparator(_root);
        _watchTargets = watchTargets.Select(target => TrimSeparators(Path.GetFullPath(target))).ToArray();
        _excludedDirectoryNames = new HashSet<string>(excludedDirectoryNames, StringComparer.OrdinalIgnoreCase);
        foreach (string name in MandatoryExcludeDirectories)
        {
            _excludedDirectoryNames.Add(name);
        }

        _stateDirectory = string.IsNullOrWhiteSpace(stateDirectory)
            ? null
            : TrimSeparators(Path.GetFullPath(stateDirectory));
    }

    public bool IsWatched(string path)
    {
        if (!TryGetRelative(path, out string fullPath, out string relative))
        {
            return false;
        }

        string[] segments = SplitSegments(relative);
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

        if (ReservedFileNames.Contains(segments[^1]))
        {
            return false;
        }

        if (_stateDirectory is not null && IsSameOrUnder(fullPath, _stateDirectory))
        {
            return false;
        }

        if (HasReparsePoint(fullPath))
        {
            return false;
        }

        foreach (string target in _watchTargets)
        {
            if (MatchesWatchTarget(fullPath, target))
            {
                return true;
            }
        }

        return false;
    }

    public bool IsExcludedDirectory(string directoryPath)
    {
        if (!TryGetRelative(directoryPath, out string fullPath, out string relative))
        {
            return true;
        }

        string[] segments = SplitSegments(relative);
        if (segments.Length == 0)
        {
            return false;
        }

        foreach (string segment in segments)
        {
            if (_excludedDirectoryNames.Contains(segment))
            {
                return true;
            }
        }

        if (_stateDirectory is not null && IsSameOrUnder(fullPath, _stateDirectory))
        {
            return true;
        }

        return HasReparsePoint(fullPath);
    }

    private bool TryGetRelative(string path, out string fullPath, out string relative)
    {
        fullPath = "";
        relative = "";
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            fullPath = TrimSeparators(Path.GetFullPath(path));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }

        if (!fullPath.StartsWith(_rootPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        relative = Path.GetRelativePath(_root, fullPath);
        return true;
    }

    private bool HasReparsePoint(string fullPath)
    {
        string current = fullPath;
        while (current.Length > _root.Length &&
               current.StartsWith(_rootPrefix, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                FileAttributes attributes = File.GetAttributes(current);
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                {
                    return true;
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                                  or ArgumentException or NotSupportedException)
            {
                // A missing path (for example a deleted file) has no attributes to inspect.
            }

            string? parent = Path.GetDirectoryName(current);
            if (parent is null || parent.Length >= current.Length)
            {
                break;
            }

            current = parent;
        }

        return false;
    }

    private static bool IsSameOrUnder(string path, string target)
    {
        return string.Equals(path, target, StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith(WithTrailingSeparator(target), StringComparison.OrdinalIgnoreCase);
    }

    private static bool MatchesWatchTarget(string fullPath, string target)
    {
        if (string.Equals(fullPath, target, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (File.Exists(target))
        {
            return false;
        }

        // An existing directory contains descendants; a missing entry may still appear in either shape.
        return fullPath.StartsWith(WithTrailingSeparator(target), StringComparison.OrdinalIgnoreCase);
    }

    private static string WithTrailingSeparator(string path)
    {
        return path.EndsWith(Path.DirectorySeparatorChar) ? path : path + Path.DirectorySeparatorChar;
    }

    private static string[] SplitSegments(string relative)
    {
        return relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);
    }

    private static string TrimSeparators(string path)
    {
        return path.Length > 3 ? path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) : path;
    }
}

internal readonly record struct SnapshotFingerprintResult(bool IsComplete, string? Fingerprint)
{
    public static SnapshotFingerprintResult Complete(string fingerprint) => new(true, fingerprint);

    public static SnapshotFingerprintResult Incomplete => new(false, null);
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

    public SnapshotFingerprintResult Compute()
    {
        var files = new List<(string Relative, string Full)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string target in _watchTargets)
        {
            var discovered = new List<string>();
            if (!TryEnumerateFiles(target, discovered))
            {
                return SnapshotFingerprintResult.Incomplete;
            }

            foreach (string file in discovered)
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
                using IncrementalHash fileHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                byte[] pathBytes = Encoding.UTF8.GetBytes(relative.Replace('\\', '/'));
                fileHash.AppendData(pathBytes);
                fileHash.AppendData([0]);
                long length = stream.Length;
                fileHash.AppendData(BitConverter.GetBytes(length));
                int read;
                long total = 0;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    fileHash.AppendData(buffer, 0, read);
                    total += read;
                }

                if (total != length)
                {
                    fileHash.AppendData(BitConverter.GetBytes(total));
                }

                // The shared hash learns only about files that were read in full.
                hash.AppendData(fileHash.GetHashAndReset());
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                // A partially visible snapshot must never be compared with the last known fingerprint.
                return SnapshotFingerprintResult.Incomplete;
            }
        }

        return SnapshotFingerprintResult.Complete(
            Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
    }

    private bool TryEnumerateFiles(string target, List<string> output)
    {
        if (File.Exists(target))
        {
            output.Add(target);
            return true;
        }

        if (!Directory.Exists(target))
        {
            return true;
        }

        try
        {
            if ((File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0)
            {
                return true;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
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
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                return false;
            }

            foreach (string child in children)
            {
                FileAttributes attributes;
                try
                {
                    attributes = File.GetAttributes(child);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
                {
                    return false;
                }

                if ((attributes & FileAttributes.ReparsePoint) != 0)
                {
                    continue;
                }

                if ((attributes & FileAttributes.Directory) != 0)
                {
                    if (!_filter.IsExcludedDirectory(child))
                    {
                        pending.Push(child);
                    }

                    continue;
                }

                output.Add(child);
            }
        }

        return true;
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
