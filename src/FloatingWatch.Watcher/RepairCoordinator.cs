using System.Globalization;
using System.Text;

namespace FloatingWatch.Watcher;

internal enum RepairOutcome
{
    Committed,
    NoChange,
    Failed,
    SnapshotChanged
}

internal sealed record RepairResult(
    RepairOutcome Outcome,
    string? Branch,
    string? Commit,
    int? CommandExitCode,
    bool CommandTimedOut,
    string? RetestWorkingDirectory,
    string? WorktreePath,
    string? Message);

internal sealed class RepairCoordinator
{
    private const int GitTimeoutSeconds = 120;
    private readonly WatcherConfiguration _configuration;
    private readonly TimeProvider _timeProvider;

    public RepairCoordinator(WatcherConfiguration configuration, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _configuration = configuration;
        _timeProvider = timeProvider;
    }

    public string GetWorktreePath(string episodeId)
    {
        return Path.Combine(_configuration.StateDirectory, "repair", episodeId);
    }

    public async Task<string> ResolveBranchNameAsync(string episodeId, CancellationToken cancellationToken)
    {
        string timestamp = _timeProvider.GetUtcNow().UtcDateTime
            .ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string baseName = $"fix/auto-{timestamp}-{episodeId}";
        for (int suffix = 0; suffix < 1000; suffix++)
        {
            string candidate = suffix == 0 ? baseName : $"{baseName}-{suffix + 1}";
            ProcessCommandResult check = await GitAsync(["-C", _configuration.Root, "check-ref-format", "--branch", candidate],
                _configuration.Root, cancellationToken).ConfigureAwait(false);
            if (!check.Started || check.ExitCode != 0)
            {
                continue;
            }

            ProcessCommandResult exists = await GitAsync(
                ["-C", _configuration.Root, "show-ref", "--verify", "--quiet", $"refs/heads/{candidate}"],
                _configuration.Root, cancellationToken).ConfigureAwait(false);
            if (!exists.Started || exists.ExitCode != 0)
            {
                return candidate;
            }
        }

        return $"{baseName}-{Guid.NewGuid().ToString("N")[..6]}";
    }

    public SnapshotFingerprintResult ComputeCurrentFingerprint()
    {
        return CreateSnapshot(_configuration.Root).Compute();
    }

    public async Task<RepairResult> RepairAsync(
        string episodeId,
        string failedFingerprint,
        string failedStepKind,
        IReadOnlyList<StepResult> initialSteps,
        string branch,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_configuration.Repair.Command))
        {
            return Failed(branch, null, null, false, null, "repair.command is not configured");
        }

        SnapshotFingerprintResult currentSnapshot = CreateSnapshot(_configuration.Root).Compute();
        if (!currentSnapshot.IsComplete)
        {
            return Failed(branch, null, null, false, null,
                "cannot compute a complete watched snapshot before the repair attempt");
        }

        if (!string.Equals(currentSnapshot.Fingerprint, failedFingerprint, StringComparison.Ordinal))
        {
            return new RepairResult(RepairOutcome.SnapshotChanged, null, null, null, false, null, null,
                "The watched snapshot changed before the repair attempt.");
        }

        string worktreePath = GetWorktreePath(episodeId);
        string reportPath = Path.Combine(_configuration.StateDirectory, "reports", episodeId + ".txt");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
            File.WriteAllText(reportPath,
                BuildFailureReport(episodeId, failedFingerprint, failedStepKind, initialSteps),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failed(branch, null, null, false, null, $"could not write the failure report: {exception.Message}");
        }

        ProcessCommandResult baseHead = await GitAsync(["-C", _configuration.Root, "rev-parse", "HEAD"],
            _configuration.Root, cancellationToken).ConfigureAwait(false);
        if (!baseHead.Started || baseHead.ExitCode != 0)
        {
            return Failed(branch, null, null, false, null, $"git rev-parse HEAD failed: {Describe(baseHead)}");
        }

        string baseSha = baseHead.StandardOutput.Trim();
        if (baseSha.Length == 0)
        {
            return Failed(branch, null, null, false, null, "git rev-parse HEAD returned an empty revision");
        }

        if (Directory.Exists(worktreePath) || File.Exists(worktreePath))
        {
            return Failed(branch, null, null, false, worktreePath,
                $"the repair worktree path already exists: {worktreePath}");
        }

        ProcessCommandResult addWorktree = await GitAsync(
            ["-C", _configuration.Root, "worktree", "add", "--no-track", "-b", branch, worktreePath, baseSha],
            _configuration.Root, cancellationToken).ConfigureAwait(false);
        if (!addWorktree.Started || addWorktree.ExitCode != 0)
        {
            string? leftover = Directory.Exists(worktreePath) ? worktreePath : null;
            return Failed(branch, null, null, false, leftover,
                $"git worktree add failed: {Describe(addWorktree)}");
        }

        try
        {
            CopyObservedSnapshot(worktreePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failed(branch, null, null, false, worktreePath,
                $"copying the watched snapshot into the worktree failed: {exception.Message}");
        }

        SnapshotFingerprintResult copiedSnapshot = CreateSnapshot(worktreePath).Compute();
        if (!copiedSnapshot.IsComplete)
        {
            return Failed(branch, null, null, false, worktreePath,
                $"cannot compute a complete watched snapshot for the repair worktree; worktree kept at {worktreePath}");
        }

        if (!string.Equals(copiedSnapshot.Fingerprint, failedFingerprint, StringComparison.Ordinal))
        {
            return Failed(branch, null, null, false, worktreePath,
                $"the worktree snapshot fingerprint does not match the failed snapshot; worktree kept at {worktreePath}");
        }

        var environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["FLOATINGWATCH_ROOT"] = worktreePath,
            ["FLOATINGWATCH_EPISODE_ID"] = episodeId,
            ["FLOATINGWATCH_REPAIR_BRANCH"] = branch,
            ["FLOATINGWATCH_FAILURE_REPORT"] = Path.GetFullPath(reportPath)
        };
        ProcessCommandResult commandResult;
        try
        {
            commandResult = await ProcessCommand.RunAsync(_configuration.Repair.Command!,
                _configuration.Repair.Arguments, worktreePath, environment,
                TimeSpan.FromSeconds(_configuration.Repair.TimeoutSeconds), cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }

        int? commandExitCode = commandResult.Started ? commandResult.ExitCode : null;
        bool commandTimedOut = commandResult.TimedOut;

        SnapshotFingerprintResult afterSnapshot;
        try
        {
            afterSnapshot = CreateSnapshot(worktreePath).Compute();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failed(branch, null, commandExitCode, commandTimedOut, worktreePath,
                $"calculating the worktree fingerprint after repair failed: {exception.Message}");
        }

        if (!afterSnapshot.IsComplete)
        {
            return Failed(branch, null, commandExitCode, commandTimedOut, worktreePath,
                $"cannot compute a complete watched snapshot after the repair command; worktree kept at {worktreePath}");
        }

        if (string.Equals(afterSnapshot.Fingerprint, failedFingerprint, StringComparison.Ordinal))
        {
            ProcessCommandResult staged = await GitAsync(["-C", worktreePath, "add", "-A"],
                _configuration.Root, cancellationToken).ConfigureAwait(false);
            if (!staged.Started || staged.ExitCode != 0)
            {
                return Failed(branch, null, commandExitCode, commandTimedOut, worktreePath,
                    $"git add -A failed: {Describe(staged)}");
            }

            string? cleanupError = await RemoveWorktreeAndBranchAsync(worktreePath, branch, cancellationToken)
                .ConfigureAwait(false);
            if (cleanupError is not null)
            {
                return Failed(branch, null, commandExitCode, commandTimedOut,
                    Directory.Exists(worktreePath) ? worktreePath : null, cleanupError);
            }

            return new RepairResult(RepairOutcome.NoChange, branch, null, commandExitCode, commandTimedOut,
                _configuration.Root, null, "the repair command produced no watched changes");
        }

        ProcessCommandResult add = await GitAsync(["-C", worktreePath, "add", "-A"],
            _configuration.Root, cancellationToken).ConfigureAwait(false);
        if (!add.Started || add.ExitCode != 0)
        {
            return Failed(branch, null, commandExitCode, commandTimedOut, worktreePath,
                $"git add -A failed: {Describe(add)}");
        }

        ProcessCommandResult diff = await GitAsync(["-C", worktreePath, "diff", "--cached", "--quiet"],
            _configuration.Root, cancellationToken).ConfigureAwait(false);
        if (diff.Started && diff.ExitCode == 0)
        {
            string? cleanupError = await RemoveWorktreeAndBranchAsync(worktreePath, branch, cancellationToken)
                .ConfigureAwait(false);
            if (cleanupError is not null)
            {
                return Failed(branch, null, commandExitCode, commandTimedOut, worktreePath, cleanupError);
            }

            return new RepairResult(RepairOutcome.NoChange, branch, null, commandExitCode, commandTimedOut,
                _configuration.Root, null, "the repair command left no committed changes");
        }

        if (!diff.Started || diff.ExitCode != 1)
        {
            return Failed(branch, null, commandExitCode, commandTimedOut, worktreePath,
                $"git diff --cached --quiet failed: {Describe(diff)}");
        }

        string commitMessage = $"fix(auto): {episodeId} {failedStepKind}";
        ProcessCommandResult commit = await GitAsync(["-C", worktreePath, "commit", "-m", commitMessage],
            _configuration.Root, cancellationToken).ConfigureAwait(false);
        if (!commit.Started || commit.ExitCode != 0)
        {
            return Failed(branch, null, commandExitCode, commandTimedOut, worktreePath,
                $"git commit failed; worktree with uncommitted changes kept at {worktreePath}: {Describe(commit)}");
        }

        ProcessCommandResult head = await GitAsync(["-C", worktreePath, "rev-parse", "HEAD"],
            _configuration.Root, cancellationToken).ConfigureAwait(false);
        if (!head.Started || head.ExitCode != 0 || head.StandardOutput.Trim().Length == 0)
        {
            return Failed(branch, null, commandExitCode, commandTimedOut, worktreePath,
                $"git rev-parse HEAD after commit failed: {Describe(head)}");
        }

        return new RepairResult(RepairOutcome.Committed, branch, head.StandardOutput.Trim(), commandExitCode,
            commandTimedOut, worktreePath, worktreePath, $"Committed repair to branch {branch}.");
    }

    public async Task<string?> RemoveWorktreeAsync(string worktreePath, CancellationToken cancellationToken)
    {
        ProcessCommandResult remove = await GitAsync(
            ["-C", _configuration.Root, "worktree", "remove", "--force", worktreePath],
            _configuration.Root, cancellationToken).ConfigureAwait(false);
        if (!remove.Started || remove.ExitCode != 0)
        {
            return $"git worktree remove --force failed for {worktreePath}: {Describe(remove)}";
        }

        return null;
    }

    private async Task<string?> RemoveWorktreeAndBranchAsync(string worktreePath, string branch,
        CancellationToken cancellationToken)
    {
        string? removeError = await RemoveWorktreeAsync(worktreePath, cancellationToken).ConfigureAwait(false);
        if (removeError is not null)
        {
            return removeError;
        }

        ProcessCommandResult deleteBranch = await GitAsync(
            ["-C", _configuration.Root, "branch", "-d", branch],
            _configuration.Root, cancellationToken).ConfigureAwait(false);
        if (!deleteBranch.Started || deleteBranch.ExitCode != 0)
        {
            return $"git branch -d failed for {branch}: {Describe(deleteBranch)}";
        }

        return null;
    }

    private async Task<ProcessCommandResult> GitAsync(IReadOnlyList<string> arguments, string workingDirectory,
        CancellationToken cancellationToken)
    {
        return await ProcessCommand.RunAsync("git", arguments, workingDirectory, null,
            TimeSpan.FromSeconds(GitTimeoutSeconds), cancellationToken).ConfigureAwait(false);
    }

    private RepairResult Failed(string branch, string? commit, int? exitCode, bool timedOut,
        string? worktreePath, string message)
    {
        return new RepairResult(RepairOutcome.Failed, branch, commit, exitCode, timedOut, null, worktreePath, message);
    }

    private static string Describe(ProcessCommandResult result)
    {
        if (!result.Started)
        {
            return $"process did not start: {Truncate(result.StandardError)}";
        }

        string error = Truncate(result.StandardError);
        return result.TimedOut
            ? $"timed out (exit code {result.ExitCode?.ToString(CultureInfo.InvariantCulture) ?? "none"}): {error}"
            : $"exit code {result.ExitCode?.ToString(CultureInfo.InvariantCulture) ?? "none"}: {error}";
    }

    private static string Truncate(string text)
    {
        string trimmed = text.Trim();
        return trimmed.Length <= 1000 ? trimmed : trimmed[^1000..];
    }

    private SnapshotFingerprint CreateSnapshot(string targetRoot)
    {
        (string[] watch, string stateDirectory) = MapPaths(targetRoot);
        var filter = new WatchedPathFilter(targetRoot, watch, _configuration.ExcludeDirectories, stateDirectory);
        return new SnapshotFingerprint(targetRoot, watch, filter);
    }

    private (string[] Watch, string StateDirectory) MapPaths(string targetRoot)
    {
        string[] watch = _configuration.Watch
            .Select(path => Path.GetFullPath(Path.Combine(targetRoot, Path.GetRelativePath(_configuration.Root, path))))
            .ToArray();
        string stateDirectory = Path.GetFullPath(Path.Combine(targetRoot,
            Path.GetRelativePath(_configuration.Root, _configuration.StateDirectory)));
        return (watch, stateDirectory);
    }

    private void CopyObservedSnapshot(string worktreePath)
    {
        (string[] mainWatch, string mainState) = MapPaths(_configuration.Root);
        var mainFilter = new WatchedPathFilter(_configuration.Root, mainWatch, _configuration.ExcludeDirectories, mainState);
        (string[] worktreeWatch, string worktreeState) = MapPaths(worktreePath);
        var worktreeFilter = new WatchedPathFilter(worktreePath, worktreeWatch, _configuration.ExcludeDirectories, worktreeState);

        List<(string Relative, string FullPath)> mainFiles = EnumerateObservedFiles(_configuration.Root, mainWatch, mainFilter);
        var mainRelative = new HashSet<string>(mainFiles.Select(file => file.Relative), StringComparer.OrdinalIgnoreCase);

        foreach ((string relative, string fullPath) in EnumerateObservedFiles(worktreePath, worktreeWatch, worktreeFilter))
        {
            if (!mainRelative.Contains(relative))
            {
                File.Delete(fullPath);
            }
        }

        foreach ((string relative, string sourcePath) in mainFiles)
        {
            string destinationPath = Path.Combine(worktreePath, relative);
            string? destinationDirectory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(destinationDirectory))
            {
                Directory.CreateDirectory(destinationDirectory);
            }

            File.Copy(sourcePath, destinationPath, overwrite: true);
        }
    }

    private static List<(string Relative, string FullPath)> EnumerateObservedFiles(string root, string[] watchTargets,
        WatchedPathFilter filter)
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string target in watchTargets)
        {
            if (File.Exists(target))
            {
                if (filter.IsWatched(target))
                {
                    files[Path.GetRelativePath(root, target)] = target;
                }

                continue;
            }

            if (!Directory.Exists(target))
            {
                continue;
            }

            try
            {
                if ((File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0)
                {
                    continue;
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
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

                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        continue;
                    }

                    if ((attributes & FileAttributes.Directory) != 0)
                    {
                        if (!filter.IsExcludedDirectory(child))
                        {
                            pending.Push(child);
                        }

                        continue;
                    }

                    if (filter.IsWatched(child))
                    {
                        files[Path.GetRelativePath(root, child)] = child;
                    }
                }
            }
        }

        return files.Select(pair => (pair.Key, pair.Value)).ToList();
    }

    private static string BuildFailureReport(string episodeId, string fingerprint, string failedStepKind,
        IReadOnlyList<StepResult> steps)
    {
        var report = new StringBuilder();
        report.Append("episode: ").AppendLine(episodeId);
        report.Append("fingerprint: ").AppendLine(fingerprint);
        report.Append("failedStep: ").AppendLine(failedStepKind);
        report.AppendLine("steps:");
        foreach (StepResult step in steps)
        {
            report.Append("- kind: ").AppendLine(step.Kind);
            report.Append("  started: ").AppendLine(step.Started ? "true" : "false");
            report.Append("  exitCode: ")
                .AppendLine(step.ExitCode?.ToString(CultureInfo.InvariantCulture) ?? "null");
            report.Append("  timedOut: ").AppendLine(step.TimedOut ? "true" : "false");
            report.Append("  durationMs: ").AppendLine(step.DurationMs.ToString(CultureInfo.InvariantCulture));
            report.AppendLine("  stdoutTail:");
            AppendIndented(report, step.StandardOutputTail);
            report.AppendLine("  stderrTail:");
            AppendIndented(report, step.StandardErrorTail);
        }

        const int maximumReportBytes = 65536;
        const string marker = "...[output truncated]...\n";
        string full = report.ToString();
        if (Encoding.UTF8.GetByteCount(full) <= maximumReportBytes)
        {
            return full;
        }

        int headerEnd = full.IndexOf("steps:", StringComparison.Ordinal);
        headerEnd = headerEnd < 0 ? 0 : full.IndexOf('\n', headerEnd) + 1;
        string header = full[..headerEnd];
        int headerBytes = Encoding.UTF8.GetByteCount(header);
        int markerBytes = Encoding.UTF8.GetByteCount(marker);
        if (headerBytes + markerBytes >= maximumReportBytes)
        {
            return Utf8Text.TruncateTailUtf8(full, maximumReportBytes);
        }

        int tailBudget = maximumReportBytes - headerBytes - markerBytes;
        string tail = Utf8Text.TruncateTailUtf8(full, tailBudget);
        return header + marker + tail;
    }

    private static void AppendIndented(StringBuilder builder, string text)
    {
        foreach (string line in text.Replace("\r\n", "\n").Split('\n'))
        {
            builder.Append("    ").AppendLine(line);
        }
    }
}
