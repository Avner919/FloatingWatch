using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using FloatingWatch.Watcher;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FloatingWatch.Tests;

[TestClass]
[DoNotParallelize]
public sealed class WatcherRepairTests
{
    [TestMethod]
    public void FailedVerificationRepairsInSeparateBranchAndRetestSucceeds()
    {
        using var scenario = new WatcherRepairScenario("repair-success");
        string headBefore = scenario.Git("rev-parse", "HEAD");
        Assert.AreEqual("main", scenario.Git("branch", "--show-current"));

        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WriteSample("class Sample { public int Value = 42; }");
        string statusAfterEdit = scenario.Git("status", "--porcelain");

        JsonElement closed = scenario.WaitForClosed(1);
        string episodeId = closed.GetProperty("episodeId").GetString()!;
        Assert.AreEqual("succeeded", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(1, closed.GetProperty("attemptsUsed").GetInt32());

        List<JsonElement> opened = scenario.Events("episode.opened");
        Assert.AreEqual(1, opened.Count);
        Assert.AreEqual(episodeId, opened[0].GetProperty("episodeId").GetString());

        List<JsonElement> started = scenario.Events("repair.started");
        Assert.AreEqual(1, started.Count);
        Assert.AreEqual(episodeId, started[0].GetProperty("episodeId").GetString());
        string branch = started[0].GetProperty("branch").GetString()!;
        string worktree = started[0].GetProperty("worktree").GetString()!;
        Assert.IsTrue(branch.StartsWith("fix/auto-", StringComparison.Ordinal), $"unexpected branch name: {branch}");
        StringAssert.Contains(branch, episodeId);
        Assert.IsTrue(worktree.StartsWith(
            Path.Combine(scenario.Root, "artifacts", "watcher", "repair") + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase), $"unexpected worktree path: {worktree}");
        Assert.AreEqual(30, started[0].GetProperty("timeoutSeconds").GetInt32());

        List<JsonElement> finished = scenario.Events("repair.finished");
        Assert.AreEqual(1, finished.Count);
        Assert.AreEqual("committed", finished[0].GetProperty("outcome").GetString());
        Assert.AreEqual(branch, finished[0].GetProperty("branch").GetString());
        string commit = finished[0].GetProperty("commit").GetString()!;
        Assert.AreEqual(40, commit.Length, "repair.finished must carry the repair commit SHA.");
        Assert.AreEqual(0, finished[0].GetProperty("exitCode").GetInt32());
        Assert.IsFalse(finished[0].GetProperty("timedOut").GetBoolean());

        List<JsonElement> completed = scenario.Events("verification.completed");
        Assert.AreEqual(2, completed.Count);
        Assert.AreEqual("initial", completed[0].GetProperty("check").GetString());
        Assert.IsFalse(completed[0].GetProperty("passed").GetBoolean());
        Assert.AreEqual("test", completed[0].GetProperty("failedStep").GetString());
        Assert.AreEqual("after-repair", completed[1].GetProperty("check").GetString());
        Assert.IsTrue(completed[1].GetProperty("passed").GetBoolean());
        Assert.AreEqual(JsonValueKind.Null, completed[1].GetProperty("failedStep").ValueKind);

        CollectionAssert.AreEqual(
            new[] { "restore", "build", "test", "restore", "build", "test" }, scenario.ReadMarker());
        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length, "repair command must be invoked once.");
        Assert.AreEqual(worktree, scenario.ReadText("repair-cwd.txt").Trim(), "repair cwd must be the worktree.");
        Assert.AreEqual(worktree, scenario.ReadText("repair-env-root.txt").Trim());
        Assert.AreEqual(episodeId, scenario.ReadText("repair-env-episode.txt").Trim());
        Assert.AreEqual(branch, scenario.ReadText("repair-env-branch.txt").Trim());
        string reportPath = scenario.ReadText("repair-env-report.txt").Trim();
        Assert.IsTrue(File.Exists(reportPath), $"failure report does not exist: {reportPath}");
        string report = File.ReadAllText(reportPath);
        StringAssert.Contains(report, episodeId);
        StringAssert.Contains(report, "failedStep: test");
        Assert.IsTrue(reportPath.StartsWith(
            Path.Combine(scenario.Root, "artifacts", "watcher", "reports") + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase), $"unexpected report path: {reportPath}");

        Assert.AreEqual(headBefore, scenario.Git("rev-parse", "main"), "main must not move.");
        Assert.AreEqual("main", scenario.Git("branch", "--show-current"), "the checked-out branch must stay main.");
        Assert.AreEqual(statusAfterEdit, scenario.Git("status", "--porcelain"),
            "the main working tree status must not change.");
        Assert.AreEqual("class Sample { public int Value = 42; }", File.ReadAllText(scenario.SamplePath).Trim(),
            "the main source file must keep only the external edit.");
        Assert.AreEqual(commit, scenario.Git("rev-parse", branch));
        Assert.AreEqual($"fix(auto): {episodeId} test", scenario.Git("log", "-1", "--format=%s", branch));
        Assert.AreEqual("1", scenario.Git("rev-list", "--count", $"main..{branch}"));
        Assert.AreEqual(1, scenario.RunGit("merge-base", "--is-ancestor", branch, "main").ExitCode,
            "the repair commit must not be merged into main.");
        Assert.IsFalse(Directory.Exists(worktree), "the repair worktree must be removed after the retest.");
        Assert.AreEqual(1, scenario.Branches().Count(name => name.StartsWith("fix/auto-", StringComparison.Ordinal)),
            "the repair branch must remain for review.");
        Assert.IsFalse(scenario.Git("worktree", "list", "--porcelain")
            .Contains(worktree, StringComparison.OrdinalIgnoreCase), "git worktree list must only contain main.");
        scenario.AssertStillRunning();
        scenario.WaitForOutput(stdout: true, $"VERIFICATION PASSED episode={episodeId}");
    }

    [TestMethod]
    public void PersistentFailureStopsAfterSingleRepairAttempt()
    {
        using var scenario = new WatcherRepairScenario("persistent", repairAction: "broken");
        string head = scenario.Git("rev-parse", "main");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WriteSample("class Sample { public int Value = 42; }");
        string statusAfterEdit = scenario.Git("status", "--porcelain");

        JsonElement closed = scenario.WaitForClosed(1);
        string episodeId = closed.GetProperty("episodeId").GetString()!;
        Assert.AreEqual("repair-exhausted", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(1, closed.GetProperty("attemptsUsed").GetInt32());

        List<JsonElement> finished = scenario.Events("repair.finished");
        Assert.AreEqual(1, finished.Count);
        Assert.AreEqual("committed", finished[0].GetProperty("outcome").GetString());
        string branch = finished[0].GetProperty("branch").GetString()!;
        Assert.IsTrue(scenario.Branches().Contains(branch), "the repair branch must remain after a failed retest.");

        List<JsonElement> completed = scenario.Events("verification.completed");
        Assert.AreEqual(2, completed.Count);
        Assert.AreEqual("initial", completed[0].GetProperty("check").GetString());
        Assert.IsFalse(completed[0].GetProperty("passed").GetBoolean());
        Assert.AreEqual("after-repair", completed[1].GetProperty("check").GetString());
        Assert.IsFalse(completed[1].GetProperty("passed").GetBoolean());
        Assert.AreEqual("test", completed[1].GetProperty("failedStep").GetString());
        CollectionAssert.AreEqual(
            new[] { "restore", "build", "test", "restore", "build", "test" }, scenario.ReadMarker());
        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length);

        scenario.WaitForOutput(stdout: false, "REPAIR EXHAUSTED");
        scenario.WaitForOutput(stdout: false, "episode=" + episodeId);
        scenario.WaitForOutput(stdout: false, "branch=" + branch);
        scenario.WaitForOutput(stdout: false, "step=test");
        string exhaustedLine = scenario.Snapshot(false)
            .Split('\n').Single(line => line.Contains("REPAIR EXHAUSTED", StringComparison.Ordinal));
        StringAssert.Contains(exhaustedLine, "episode=" + episodeId);
        StringAssert.Contains(exhaustedLine, "branch=" + branch);
        StringAssert.Contains(exhaustedLine, "step=test");
        StringAssert.Contains(closed.GetProperty("message").GetString(), "REPAIR EXHAUSTED");

        string worktree = scenario.ReadText("repair-cwd.txt").Trim();
        Assert.IsFalse(string.IsNullOrEmpty(worktree));
        Assert.IsFalse(Directory.Exists(worktree), "the worktree must be removed after the failed retest.");
        Assert.AreEqual(head, scenario.Git("rev-parse", "main"));
        Assert.AreEqual("main", scenario.Git("branch", "--show-current"));
        Assert.AreEqual(statusAfterEdit, scenario.Git("status", "--porcelain"));
        Assert.AreEqual("class Sample { public int Value = 42; }", File.ReadAllText(scenario.SamplePath).Trim());

        scenario.WriteSampleBytes(File.ReadAllBytes(scenario.SamplePath));
        Thread.Sleep(1200);
        Assert.AreEqual(1, scenario.Events("episode.opened").Count);
        Assert.AreEqual(1, scenario.Events("episode.closed").Count);
        Assert.AreEqual(2, scenario.Events("verification.completed").Count);
        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length);
        Assert.AreEqual(6, scenario.ReadMarker().Length);
        scenario.AssertStillRunning();
    }

    [TestMethod]
    public void NewExternalEditOpensNewEpisodeWithOneAttempt()
    {
        using var scenario = new WatcherRepairScenario("new-episode", repairAction: "broken");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WriteSample("class Sample { public int Value = 42; }");
        JsonElement firstClosed = scenario.WaitForClosed(1);
        string firstEpisode = firstClosed.GetProperty("episodeId").GetString()!;
        Assert.AreEqual("repair-exhausted", firstClosed.GetProperty("outcome").GetString());

        scenario.WriteSample("class Sample { public int Value = 43; }");
        JsonElement secondClosed = scenario.WaitForClosed(2);
        string secondEpisode = secondClosed.GetProperty("episodeId").GetString()!;
        Assert.AreNotEqual(firstEpisode, secondEpisode);
        Assert.AreEqual("repair-exhausted", secondClosed.GetProperty("outcome").GetString());
        Assert.AreEqual(1, secondClosed.GetProperty("attemptsUsed").GetInt32());

        List<JsonElement> opened = scenario.Events("episode.opened");
        Assert.AreEqual(2, opened.Count);
        Assert.AreNotEqual(opened[0].GetProperty("fingerprint").GetString(),
            opened[1].GetProperty("fingerprint").GetString());
        Assert.AreEqual(4, scenario.Events("verification.completed").Count);
        Assert.AreEqual(2, scenario.Events("repair.started").Count);
        Assert.AreEqual(2, scenario.Events("repair.finished").Count);
        Assert.AreEqual(2, scenario.ReadLines("repair-invocations.txt").Length);
        Assert.AreEqual(12, scenario.ReadMarker().Length);

        Thread.Sleep(1200);
        Assert.AreEqual(2, scenario.Events("episode.opened").Count);
        Assert.AreEqual(2, scenario.Events("episode.closed").Count);
        Assert.AreEqual(4, scenario.Events("verification.completed").Count);
        Assert.AreEqual(2, scenario.ReadLines("repair-invocations.txt").Length);
        Assert.AreEqual(12, scenario.ReadMarker().Length);
        scenario.AssertStillRunning();
    }

    [TestMethod]
    public void OwnRepairEditsDoNotOpenEpisodeOrResetBudget()
    {
        using var scenario = new WatcherRepairScenario("own-edits", repairAction: "fix");
        string head = scenario.Git("rev-parse", "HEAD");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WriteSample("class Sample { public int Value = 42; }");
        JsonElement closed = scenario.WaitForClosed(1);
        Assert.AreEqual("succeeded", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(1, closed.GetProperty("attemptsUsed").GetInt32());
        string worktree = scenario.ReadText("repair-cwd.txt").Trim();
        Assert.IsFalse(string.IsNullOrEmpty(worktree));
        Assert.AreEqual(1, scenario.Events("episode.opened").Count);
        Assert.AreEqual(2, scenario.Events("verification.completed").Count);
        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length);

        // The repair command's edits and the worktree cleanup happened under stateDirectory and must stay invisible.
        Thread.Sleep(1500);
        Assert.AreEqual(1, scenario.Events("episode.opened").Count);
        Assert.AreEqual(1, scenario.Events("episode.closed").Count);
        Assert.AreEqual(2, scenario.Events("verification.completed").Count);
        Assert.AreEqual(1, scenario.Events("repair.started").Count);
        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length);
        Assert.AreEqual(6, scenario.ReadMarker().Length);
        Assert.IsFalse(Directory.Exists(worktree));
        Assert.AreEqual(head, scenario.Git("rev-parse", "HEAD"));
        Assert.AreEqual("main", scenario.Git("branch", "--show-current"));
        scenario.AssertStillRunning();
    }

    [TestMethod]
    public void VerificationFailureWithoutRepairClosesWithZeroAttempts()
    {
        using var scenario = new WatcherRepairScenario("no-repair", repairEnabled: false);
        string head = scenario.Git("rev-parse", "main");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WriteSample("class Sample { public int Value = 42; }");
        string statusAfterEdit = scenario.Git("status", "--porcelain");

        JsonElement closed = scenario.WaitForClosed(1);
        string episodeId = closed.GetProperty("episodeId").GetString()!;
        Assert.AreEqual("verification-failed", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(0, closed.GetProperty("attemptsUsed").GetInt32());
        Assert.AreEqual(1, scenario.Events("verification.completed").Count);
        Assert.IsFalse(scenario.Events("verification.completed")[0].GetProperty("passed").GetBoolean());
        Assert.AreEqual(0, scenario.Events("repair.started").Count);
        Assert.AreEqual(0, scenario.Events("repair.finished").Count);
        Assert.AreEqual(0, scenario.ReadLines("repair-invocations.txt").Length);
        Assert.AreEqual(3, scenario.ReadMarker().Length);
        Assert.IsFalse(Directory.Exists(Path.Combine(scenario.Root, "artifacts", "watcher", "repair")));
        Assert.AreEqual("main", string.Join(",", scenario.Branches()));
        scenario.WaitForOutput(stdout: false, "VERIFICATION FAILED");
        scenario.WaitForOutput(stdout: false, "episode=" + episodeId);
        scenario.WaitForOutput(stdout: false, "step=test");

        scenario.WriteSampleBytes(File.ReadAllBytes(scenario.SamplePath));
        Thread.Sleep(1200);
        Assert.AreEqual(1, scenario.Events("episode.opened").Count);
        Assert.AreEqual(1, scenario.Events("episode.closed").Count);
        Assert.AreEqual(1, scenario.Events("verification.completed").Count);
        Assert.AreEqual(3, scenario.ReadMarker().Length);
        Assert.AreEqual(head, scenario.Git("rev-parse", "main"));
        Assert.AreEqual(statusAfterEdit, scenario.Git("status", "--porcelain"));
        scenario.AssertStillRunning();
    }

    [TestMethod]
    public void RepairCommandNonZeroExitWithFixStillCommitsAndRetests()
    {
        using var scenario = new WatcherRepairScenario("nonzero-fix", repairAction: "nonzero-fix");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WriteSample("class Sample { public int Value = 42; }");
        JsonElement closed = scenario.WaitForClosed(1);
        string episodeId = closed.GetProperty("episodeId").GetString()!;
        Assert.AreEqual("succeeded", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(1, closed.GetProperty("attemptsUsed").GetInt32());

        List<JsonElement> finished = scenario.Events("repair.finished");
        Assert.AreEqual(1, finished.Count);
        Assert.AreEqual("committed", finished[0].GetProperty("outcome").GetString());
        Assert.AreEqual(7, finished[0].GetProperty("exitCode").GetInt32());
        Assert.IsFalse(finished[0].GetProperty("timedOut").GetBoolean());
        string branch = finished[0].GetProperty("branch").GetString()!;
        string commit = finished[0].GetProperty("commit").GetString()!;
        Assert.AreEqual(40, commit.Length);
        Assert.AreEqual(commit, scenario.Git("rev-parse", branch));
        Assert.AreEqual("1", scenario.Git("rev-list", "--count", $"main..{branch}"));

        List<JsonElement> completed = scenario.Events("verification.completed");
        Assert.AreEqual(2, completed.Count);
        Assert.IsFalse(completed[0].GetProperty("passed").GetBoolean());
        Assert.AreEqual("after-repair", completed[1].GetProperty("check").GetString());
        Assert.IsTrue(completed[1].GetProperty("passed").GetBoolean());
        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length);
        CollectionAssert.AreEqual(
            new[] { "restore", "build", "test", "restore", "build", "test" }, scenario.ReadMarker());
        scenario.WaitForOutput(stdout: true, $"VERIFICATION PASSED episode={episodeId}");
        Assert.AreEqual("main", scenario.Git("branch", "--show-current"));
        scenario.AssertStillRunning();
    }

    [TestMethod]
    public void RepairCommandWithoutChangesLeavesNoBranchOrCommitButRetests()
    {
        using var scenario = new WatcherRepairScenario("no-change", repairAction: "none");
        string head = scenario.Git("rev-parse", "main");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WriteSample("class Sample { public int Value = 42; }");
        string statusAfterEdit = scenario.Git("status", "--porcelain");

        JsonElement closed = scenario.WaitForClosed(1);
        string episodeId = closed.GetProperty("episodeId").GetString()!;
        Assert.AreEqual("repair-exhausted", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(1, closed.GetProperty("attemptsUsed").GetInt32());

        List<JsonElement> finished = scenario.Events("repair.finished");
        Assert.AreEqual(1, finished.Count);
        Assert.AreEqual("no-change", finished[0].GetProperty("outcome").GetString());
        Assert.AreEqual(JsonValueKind.Null, finished[0].GetProperty("commit").ValueKind);
        Assert.AreEqual(0, finished[0].GetProperty("exitCode").GetInt32());
        Assert.IsFalse(finished[0].GetProperty("timedOut").GetBoolean());
        string branch = finished[0].GetProperty("branch").GetString()!;
        Assert.IsTrue(branch.StartsWith("fix/auto-", StringComparison.Ordinal));

        List<JsonElement> completed = scenario.Events("verification.completed");
        Assert.AreEqual(2, completed.Count);
        Assert.AreEqual("after-repair", completed[1].GetProperty("check").GetString());
        Assert.IsFalse(completed[1].GetProperty("passed").GetBoolean());
        Assert.AreEqual("test", completed[1].GetProperty("failedStep").GetString());
        CollectionAssert.AreEqual(
            new[] { "restore", "build", "test", "restore", "build", "test" }, scenario.ReadMarker());
        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length);
        Assert.AreEqual("main", string.Join(",", scenario.Branches()),
            "a no-change repair must not leave a branch behind.");
        string worktree = scenario.ReadText("repair-cwd.txt").Trim();
        Assert.IsFalse(string.IsNullOrEmpty(worktree));
        Assert.IsFalse(Directory.Exists(worktree), "the no-change worktree must be removed.");
        Assert.AreEqual(1, scenario.RunGit("show-ref", "--verify", "--quiet", $"refs/heads/{branch}").ExitCode);
        scenario.WaitForOutput(stdout: false, "REPAIR EXHAUSTED");
        scenario.WaitForOutput(stdout: false, "episode=" + episodeId);
        scenario.WaitForOutput(stdout: false, "branch=" + branch);

        Assert.AreEqual(head, scenario.Git("rev-parse", "main"));
        Assert.AreEqual(statusAfterEdit, scenario.Git("status", "--porcelain"));
        Assert.AreEqual("class Sample { public int Value = 42; }", File.ReadAllText(scenario.SamplePath).Trim());
        scenario.WriteSampleBytes(File.ReadAllBytes(scenario.SamplePath));
        Thread.Sleep(1200);
        Assert.AreEqual(1, scenario.Events("episode.opened").Count);
        Assert.AreEqual(2, scenario.Events("verification.completed").Count);
        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length);
        scenario.AssertStillRunning();
    }

    [TestMethod]
    public void RepairCommandTimeoutKillsProcessTreeAndConsumesAttempt()
    {
        using var scenario = new WatcherRepairScenario("timeout-fix", repairAction: "timeout-fix",
            repairTimeoutSeconds: 2);
        string head = scenario.Git("rev-parse", "main");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        var stopwatch = Stopwatch.StartNew();
        scenario.WriteSample("class Sample { public int Value = 42; }");
        JsonElement closed = scenario.WaitForClosed(1);
        stopwatch.Stop();
        Assert.IsTrue(stopwatch.Elapsed < TimeSpan.FromSeconds(20),
            $"the watcher must not hang after a repair timeout (took {stopwatch.Elapsed}).");
        Assert.AreEqual("succeeded", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(1, closed.GetProperty("attemptsUsed").GetInt32());

        List<JsonElement> finished = scenario.Events("repair.finished");
        Assert.AreEqual(1, finished.Count);
        Assert.AreEqual("committed", finished[0].GetProperty("outcome").GetString());
        Assert.IsTrue(finished[0].GetProperty("timedOut").GetBoolean());
        Assert.AreNotEqual(JsonValueKind.Null, finished[0].GetProperty("commit").ValueKind);
        List<JsonElement> completed = scenario.Events("verification.completed");
        Assert.AreEqual(2, completed.Count);
        Assert.AreEqual("after-repair", completed[1].GetProperty("check").GetString());
        Assert.IsTrue(completed[1].GetProperty("passed").GetBoolean());
        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length);

        string tickerPath = Path.Combine(scenario.Root, "ticker.txt");
        scenario.WaitFor(() => File.Exists(tickerPath) && new FileInfo(tickerPath).Length > 0,
            TimeSpan.FromSeconds(5), "the repair command's child ticker must have written before the timeout.");
        Thread.Sleep(500);
        long tickerLength = new FileInfo(tickerPath).Length;
        Thread.Sleep(2500);
        Assert.AreEqual(tickerLength, new FileInfo(tickerPath).Length,
            "the ticker child process must stop after the repair timeout kills the process tree.");
        Assert.AreEqual(head, scenario.Git("rev-parse", "main"));
        Assert.AreEqual("main", scenario.Git("branch", "--show-current"));
        scenario.AssertStillRunning();
    }

    [TestMethod]
    public void GitSetupFailureIsReportedWithoutTouchingMainTree()
    {
        using var scenario = new WatcherRepairScenario("git-failure", repairAction: "fix", gitInitialize: false);
        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WriteSample("class Sample { public int Value = 42; }");
        JsonElement closed = scenario.WaitForClosed(1);
        string episodeId = closed.GetProperty("episodeId").GetString()!;
        Assert.AreEqual("repair-exhausted", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(1, closed.GetProperty("attemptsUsed").GetInt32());

        List<JsonElement> started = scenario.Events("repair.started");
        Assert.AreEqual(1, started.Count);
        string branch = started[0].GetProperty("branch").GetString()!;
        List<JsonElement> finished = scenario.Events("repair.finished");
        Assert.AreEqual(1, finished.Count);
        Assert.AreEqual("failed", finished[0].GetProperty("outcome").GetString());
        Assert.AreEqual(JsonValueKind.Null, finished[0].GetProperty("commit").ValueKind);
        Assert.IsFalse(string.IsNullOrWhiteSpace(finished[0].GetProperty("message").GetString()));
        Assert.AreEqual(1, scenario.Events("verification.completed").Count,
            "a failed git setup must not retest in a non-existent worktree.");
        Assert.AreEqual(3, scenario.ReadMarker().Length);
        Assert.AreEqual(0, scenario.ReadLines("repair-invocations.txt").Length,
            "the external command must not run when the worktree cannot be created.");
        Assert.IsFalse(Directory.Exists(Path.Combine(scenario.Root, "artifacts", "watcher", "repair")),
            "no worktree may remain after a git setup failure.");
        scenario.WaitForOutput(stdout: false, "REPAIR EXHAUSTED");
        scenario.WaitForOutput(stdout: false, "episode=" + episodeId);
        scenario.WaitForOutput(stdout: false, "branch=" + branch);
        Assert.AreEqual("class Sample { public int Value = 42; }", File.ReadAllText(scenario.SamplePath).Trim());

        scenario.WriteSampleBytes(File.ReadAllBytes(scenario.SamplePath));
        Thread.Sleep(1200);
        Assert.AreEqual(1, scenario.Events("episode.opened").Count);
        Assert.AreEqual(1, scenario.Events("repair.started").Count);
        Assert.AreEqual(1, scenario.Events("repair.finished").Count);
        Assert.AreEqual(1, scenario.Events("verification.completed").Count);
        scenario.AssertStillRunning();
    }
}

internal sealed class SecondaryWatcherProcess : IDisposable
{
    private readonly Process _process;
    private readonly StringBuilder _stdout = new();
    private readonly StringBuilder _stderr = new();
    private readonly object _gate = new();

    internal SecondaryWatcherProcess(string executable, string root)
    {
        var startInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("watch");
        startInfo.ArgumentList.Add("--config");
        startInfo.ArgumentList.Add("watcher.json");
        _process = new Process { StartInfo = startInfo };
        _process.OutputDataReceived += (_, args) =>
        {
            if (args.Data is not null)
            {
                lock (_gate)
                {
                    _stdout.AppendLine(args.Data);
                }
            }
        };
        _process.ErrorDataReceived += (_, args) =>
        {
            if (args.Data is not null)
            {
                lock (_gate)
                {
                    _stderr.AppendLine(args.Data);
                }
            }
        };
        Assert.IsTrue(_process.Start(), "The second watcher process did not start.");
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
    }

    internal bool HasExited => _process.HasExited;

    internal int ExitCode => _process.ExitCode;

    internal string StandardOutput
    {
        get
        {
            lock (_gate)
            {
                return _stdout.ToString();
            }
        }
    }

    internal string StandardError
    {
        get
        {
            lock (_gate)
            {
                return _stderr.ToString();
            }
        }
    }

    internal bool WaitForExit(TimeSpan timeout)
    {
        if (!_process.WaitForExit((int)timeout.TotalMilliseconds))
        {
            return false;
        }

        _process.WaitForExit();
        return true;
    }

    public void Dispose()
    {
        try
        {
            if (!_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
                _process.WaitForExit(5000);
            }
        }
        catch (InvalidOperationException)
        {
        }
        catch (Win32Exception)
        {
        }

        _process.Dispose();
    }
}

internal sealed class WatcherRepairScenario : IDisposable
{
    internal static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(20);
    internal static readonly TimeSpan VerificationTimeout = TimeSpan.FromSeconds(40);
    internal static readonly TimeSpan OutputTimeout = TimeSpan.FromSeconds(5);

    private readonly string _comspec;
    private readonly int _stepTimeoutSeconds;
    private readonly List<string> _stdout = [];
    private readonly List<string> _stderr = [];
    private readonly object _outputGate = new();
    private Process? _process;
    private bool _disposed;

    internal WatcherRepairScenario(
        string name,
        string repairAction = "fix",
        bool repairEnabled = true,
        bool gitInitialize = true,
        int repairTimeoutSeconds = 30,
        int debounceMilliseconds = 150,
        int stepTimeoutSeconds = 30)
    {
        _comspec = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe";
        _stepTimeoutSeconds = stepTimeoutSeconds;
        Root = Path.Combine(Path.GetTempPath(), "FloatingWatch-WatcherRepairTests",
            name + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(Root, "src"));
        Directory.CreateDirectory(Path.Combine(Root, "stubs"));
        WriteUtf8(Path.Combine(Root, "src", "Sample.cs"), "class Sample { public int Value = 0; }");
        WriteUtf8(Path.Combine(Root, "stubs", "fixed.txt"), "class Sample { public int Value = 7; /* fixed */ }");
        WriteUtf8(Path.Combine(Root, "stubs", "broken.txt"), "class Sample { public int Value = 9; }");
        WriteUtf8(Path.Combine(Root, ".gitignore"),
            "artifacts/\nmarker.txt\nrepair-*.txt\nticker.txt\n");

        MarkerPath = Path.Combine(Root, "marker.txt");
        string stubs = Path.Combine(Root, "stubs");
        string restore = Path.Combine(stubs, "restore.cmd");
        string build = Path.Combine(stubs, "build.cmd");
        string test = Path.Combine(stubs, "test.cmd");
        string repair = Path.Combine(stubs, "repair.cmd");
        string ticker = Path.Combine(stubs, "ticker.ps1");

        WriteCmd(restore, ["@echo off", $"echo restore>>\"{MarkerPath}\"", "exit /b 0"]);
        WriteCmd(build, ["@echo off", $"echo build>>\"{MarkerPath}\"", "exit /b 0"]);
        WriteCmd(test, ["@echo off", $"echo test>>\"{MarkerPath}\"", "findstr /C:\"fixed\" \"src\\Sample.cs\" >nul",
            "if errorlevel 1 goto failed", "echo Test run summary: Passed!", "echo   total: 1", "echo   failed: 0",
            "echo   succeeded: 1", "echo   skipped: 0", "echo   duration: 1ms", "exit /b 0", ":failed",
            "echo Test run summary: Failed!", "echo   total: 1", "echo   failed: 1", "echo   succeeded: 0",
            "echo   skipped: 0", "echo   duration: 1ms", "exit /b 1"]);

        var repairLines = new List<string>
        {
            "@echo off",
            $"echo repair>>\"{Path.Combine(Root, "repair-invocations.txt")}\"",
            $"cd >\"{Path.Combine(Root, "repair-cwd.txt")}\"",
            $">\"{Path.Combine(Root, "repair-env-root.txt")}\" echo %FLOATINGWATCH_ROOT%",
            $">\"{Path.Combine(Root, "repair-env-episode.txt")}\" echo %FLOATINGWATCH_EPISODE_ID%",
            $">\"{Path.Combine(Root, "repair-env-branch.txt")}\" echo %FLOATINGWATCH_REPAIR_BRANCH%",
            $">\"{Path.Combine(Root, "repair-env-report.txt")}\" echo %FLOATINGWATCH_FAILURE_REPORT%"
        };
        string fixedSource = Path.Combine(stubs, "fixed.txt");
        string brokenSource = Path.Combine(stubs, "broken.txt");
        string tickerPath = Path.Combine(Root, "ticker.txt");
        switch (repairAction)
        {
            case "fix":
                repairLines.Add($"copy /Y \"{fixedSource}\" \"src\\Sample.cs\" >nul");
                repairLines.Add("exit /b 0");
                break;
            case "broken":
                repairLines.Add($"copy /Y \"{brokenSource}\" \"src\\Sample.cs\" >nul");
                repairLines.Add("exit /b 0");
                break;
            case "none":
                repairLines.Add("exit /b 0");
                break;
            case "nonzero-fix":
                repairLines.Add($"copy /Y \"{fixedSource}\" \"src\\Sample.cs\" >nul");
                repairLines.Add("exit /b 7");
                break;
            case "timeout-fix":
                repairLines.Add($"copy /Y \"{fixedSource}\" \"src\\Sample.cs\" >nul");
                repairLines.Add($"start \"\" powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{ticker}\"");
                repairLines.Add(":hang");
                repairLines.Add("ping -n 30 127.0.0.1 >nul");
                repairLines.Add("goto hang");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(repairAction), repairAction, "unknown repair action");
        }

        WriteCmd(repair, repairLines);
        WriteUtf8(ticker, "$path = '" + tickerPath + "'\n" +
                          "while ($true) {\n" +
                          "  Add-Content -Path $path -Value 'tick'\n" +
                          "  Start-Sleep -Milliseconds 100\n" +
                          "}\n");

        var configuration = new Dictionary<string, object?>
        {
            ["root"] = ".",
            ["watch"] = new[] { "src", "tests", "FloatingWatch.slnx", "global.json" },
            ["excludeDirectories"] = new[] { "bin", "obj", ".git", ".artifacts", "artifacts", ".vs" },
            ["debounceMilliseconds"] = debounceMilliseconds,
            ["stateDirectory"] = "artifacts/watcher",
            ["verification"] = new Dictionary<string, object?>
            {
                ["solution"] = "FloatingWatch.slnx",
                ["dotnetPath"] = null,
                ["timeoutSeconds"] = _stepTimeoutSeconds,
                ["steps"] = new object[]
                {
                    Step("restore", restore),
                    Step("build", build),
                    Step("test", test)
                }
            },
            ["repair"] = new Dictionary<string, object?>
            {
                ["command"] = repairEnabled ? _comspec : null,
                ["arguments"] = repairEnabled
                    ? new[] { "/d", "/c", repair }
                    : Array.Empty<string>(),
                ["timeoutSeconds"] = repairTimeoutSeconds
            }
        };
        WriteUtf8(Path.Combine(Root, "watcher.json"),
            JsonSerializer.Serialize(configuration, new JsonSerializerOptions { WriteIndented = true }));

        if (gitInitialize)
        {
            InitializeGit();
        }
    }

    internal string Root { get; }

    internal string SamplePath => Path.Combine(Root, "src", "Sample.cs");

    internal string StateDirectory => Path.Combine(Root, "artifacts", "watcher");

    internal string StatePath => Path.Combine(StateDirectory, "state.json");

    internal string JournalPath => Path.Combine(StateDirectory, "journal.jsonl");

    private string MarkerPath { get; }

    private Dictionary<string, object?> Step(string kind, string scriptPath)
    {
        return new Dictionary<string, object?>
        {
            ["kind"] = kind,
            ["executable"] = _comspec,
            ["arguments"] = new[] { "/d", "/c", scriptPath },
            ["timeoutSeconds"] = _stepTimeoutSeconds
        };
    }

    internal void ReplaceStub(string kind, params string[] lines)
    {
        WriteCmd(Path.Combine(Root, "stubs", kind + ".cmd"), lines);
    }

    internal string WriteFile(string relativePath, string content)
    {
        string fullPath = Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        string? directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        WriteUtf8(fullPath, content);
        return fullPath;
    }

    internal void OverrideStepExecutable(string kind, string executable)
    {
        string configPath = Path.Combine(Root, "watcher.json");
        JsonNode root = JsonNode.Parse(File.ReadAllText(configPath))!;
        foreach (JsonNode? step in root["verification"]!["steps"]!.AsArray())
        {
            if (string.Equals((string?)step!["kind"], kind, StringComparison.Ordinal))
            {
                step["executable"] = executable;
            }
        }

        WriteUtf8(configPath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    internal void WriteSample(string content) => WriteUtf8(SamplePath, content);

    internal void WriteSampleBytes(byte[] bytes) => File.WriteAllBytes(SamplePath, bytes);

    internal void ResetOutput()
    {
        lock (_outputGate)
        {
            _stdout.Clear();
            _stderr.Clear();
        }
    }

    internal void StopWatcher()
    {
        if (_process is null)
        {
            return;
        }

        try
        {
            if (!_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
                _process.WaitForExit(10000);
            }
        }
        catch (InvalidOperationException)
        {
        }
        catch (Win32Exception)
        {
        }
        finally
        {
            _process.Dispose();
            _process = null;
        }
    }

    internal int WaitForExit(TimeSpan timeout)
    {
        Assert.IsNotNull(_process);
        bool exited = _process.WaitForExit((int)timeout.TotalMilliseconds);
        Assert.IsTrue(exited, $"The watcher did not exit within {timeout.TotalSeconds:0}s. " +
                              $"stdout: {Snapshot(true)} stderr: {Snapshot(false)}");
        _process.WaitForExit();
        return _process.ExitCode;
    }

    internal void WriteStateBytes(byte[] bytes)
    {
        Directory.CreateDirectory(StateDirectory);
        File.WriteAllBytes(StatePath, bytes);
    }

    internal void SeedState(string status, string fingerprint, int attemptsUsed, string episodeId,
        string? branch = null, string? commit = null)
    {
        var state = new Dictionary<string, object?>
        {
            ["version"] = 1,
            ["root"] = Path.GetFullPath(Root),
            ["lastFingerprint"] = fingerprint,
            ["episode"] = new Dictionary<string, object?>
            {
                ["id"] = episodeId,
                ["fingerprint"] = fingerprint,
                ["status"] = status,
                ["attemptsUsed"] = attemptsUsed,
                ["repairBranch"] = branch,
                ["repairCommit"] = commit
            }
        };
        WriteStateBytes(JsonSerializer.SerializeToUtf8Bytes(state, new JsonSerializerOptions { WriteIndented = true }));
    }

    internal string ComputeFingerprint()
    {
        WatcherConfiguration configuration = WatcherConfiguration.LoadAsync(
            Path.Combine(Root, "watcher.json")).GetAwaiter().GetResult();
        var filter = new WatchedPathFilter(configuration.Root, configuration.Watch,
            configuration.ExcludeDirectories, configuration.StateDirectory);
        SnapshotFingerprintResult result = new SnapshotFingerprint(configuration.Root, configuration.Watch, filter)
            .Compute();
        Assert.IsTrue(result.IsComplete, "the seeded fingerprint must be computed from a complete snapshot.");
        return result.Fingerprint!;
    }

    internal SecondaryWatcherProcess StartSecondaryWatcher()
    {
        return new SecondaryWatcherProcess(FindBuiltWatcherExecutable(), Root);
    }

    internal void StartWatcher()
    {
        string executable = FindBuiltWatcherExecutable();
        var startInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            WorkingDirectory = Root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("watch");
        startInfo.ArgumentList.Add("--config");
        startInfo.ArgumentList.Add("watcher.json");
        _process = new Process { StartInfo = startInfo };
        _process.OutputDataReceived += (_, args) =>
        {
            if (args.Data is not null)
            {
                lock (_outputGate)
                {
                    _stdout.Add(args.Data);
                }
            }
        };
        _process.ErrorDataReceived += (_, args) =>
        {
            if (args.Data is not null)
            {
                lock (_outputGate)
                {
                    _stderr.Add(args.Data);
                }
            }
        };
        Assert.IsTrue(_process.Start(), "The watcher process did not start.");
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
    }

    internal void WaitForStarted()
    {
        WaitFor(() => Events("watcher.started").Count >= 1, StartupTimeout,
            "watcher.started did not appear in the journal.");
    }

    internal void WaitForMarker(string kind, int count)
    {
        WaitFor(() => ReadMarker().Count(line => line == kind) >= count, StartupTimeout,
            $"step marker '{kind}' #{count} did not appear.");
    }

    internal JsonElement WaitForClosed(int count)
    {
        WaitFor(() => Events("episode.closed").Count >= count, VerificationTimeout,
            $"episode.closed #{count} did not appear in the journal.");
        return Events("episode.closed")[count - 1];
    }

    internal void WaitForEventCount(string name, int count)
    {
        WaitFor(() => Events(name).Count >= count, VerificationTimeout,
            $"journal event '{name}' #{count} did not appear.");
    }

    internal List<JsonElement> Events(string name)
    {
        return ReadJournal()
            .Where(element => element.TryGetProperty("event", out JsonElement value) &&
                              value.ValueKind == JsonValueKind.String && value.GetString() == name)
            .ToList();
    }

    internal string[] ReadMarker()
    {
        return File.Exists(MarkerPath) ? ReadAllTextShared(MarkerPath).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries) : [];
    }

    internal string[] ReadLines(string relativePath)
    {
        string path = Path.Combine(Root, relativePath);
        return File.Exists(path)
            ? ReadAllTextShared(path).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            : [];
    }

    internal string ReadText(string relativePath)
    {
        string path = Path.Combine(Root, relativePath);
        return File.Exists(path) ? ReadAllTextShared(path) : "";
    }

    internal void WaitForOutput(bool stdout, string expected)
    {
        WaitFor(() => Snapshot(stdout).Contains(expected, StringComparison.Ordinal), OutputTimeout,
            $"{(stdout ? "stdout" : "stderr")} did not contain '{expected}'.");
    }

    internal void AssertStillRunning()
    {
        Assert.IsNotNull(_process);
        Assert.IsFalse(_process.HasExited,
            $"The watcher exited early with code {_process.ExitCode}. stdout: {Snapshot(true)} stderr: {Snapshot(false)}");
    }

    internal string Snapshot(bool stdout)
    {
        lock (_outputGate)
        {
            return stdout ? string.Join("\n", _stdout) : string.Join("\n", _stderr);
        }
    }

    internal List<JsonElement> ReadJournal()
    {
        var events = new List<JsonElement>();
        if (!File.Exists(JournalPath))
        {
            return events;
        }

        string text;
        try
        {
            text = ReadAllTextShared(JournalPath);
        }
        catch (IOException)
        {
            return events;
        }

        foreach (string line in text.Split('\n'))
        {
            string trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            try
            {
                using JsonDocument document = JsonDocument.Parse(trimmed);
                events.Add(document.RootElement.Clone());
            }
            catch (JsonException)
            {
            }
        }

        return events;
    }

    private static string ReadAllTextShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    internal static byte[] ReadBytesShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    internal void WaitFor(Func<bool> condition, TimeSpan timeout, string message)
    {
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < timeout)
        {
            if (condition())
            {
                return;
            }

            if (_process is { HasExited: true })
            {
                Assert.Fail($"{message} The watcher exited early with code {_process.ExitCode}. " +
                            $"stdout: {Snapshot(true)} stderr: {Snapshot(false)}");
            }

            Thread.Sleep(50);
        }

        if (condition())
        {
            return;
        }

        Assert.Fail($"{message} Timed out after {timeout.TotalSeconds:0}s. " +
                    $"stdout: {Snapshot(true)} stderr: {Snapshot(false)} journal: " +
                    (File.Exists(JournalPath) ? ReadAllTextShared(JournalPath) : "<missing>"));
    }

    internal string Git(params string[] arguments)
    {
        (int exitCode, string stdout, string stderr) = RunGit(arguments);
        Assert.AreEqual(0, exitCode, $"git {string.Join(' ', arguments)} failed: {stderr}");
        return stdout.Trim();
    }

    internal List<string> Branches()
    {
        return Git("for-each-ref", "--format=%(refname:short)", "refs/heads")
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(line => line.Trim()).ToList();
    }

    internal (int ExitCode, string StdOut, string StdErr) RunGit(params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("git")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Root,
            CreateNoWindow = true
        };
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("git did not start.");
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(30000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"git {string.Join(' ', arguments)} hung.");
        }

        Task.WaitAll(output, error);
        return (process.ExitCode, output.Result, error.Result);
    }

    private void InitializeGit()
    {
        Git("init", "-b", "main");
        Git("config", "user.name", "FloatingWatch Tests");
        Git("config", "user.email", "floatingwatch-tests@example.invalid");
        Git("config", "core.autocrlf", "false");
        Git("config", "commit.gpgsign", "false");
        Git("add", "-A");
        Git("commit", "-m", "initial");
    }

    private static void WriteCmd(string path, IEnumerable<string> lines)
    {
        WriteUtf8(path, string.Join("\r\n", lines) + "\r\n");
    }

    private static void WriteUtf8(string path, string content)
    {
        File.WriteAllText(path, content, new UTF8Encoding(false));
    }

    internal static string FindBuiltWatcherExecutable()
    {
        for (string? directory = AppContext.BaseDirectory; !string.IsNullOrEmpty(directory);
             directory = Directory.GetParent(directory)?.FullName)
        {
            string solution = Path.Combine(directory, "FloatingWatch.slnx");
            string executable = Path.Combine(directory, "src", "FloatingWatch.Watcher", "bin", "Debug",
                "net11.0", "FloatingWatch.Watcher.exe");
            if (File.Exists(solution) && File.Exists(executable))
            {
                return executable;
            }
        }

        Assert.Fail("FloatingWatch.Watcher.exe from the Debug command build was not found above the test output.");
        return "";
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        StopWatcher();

        for (int attempt = 0; attempt < 20; attempt++)
        {
            try
            {
                if (Directory.Exists(Root))
                {
                    Directory.Delete(Root, recursive: true);
                }

                return;
            }
            catch (IOException)
            {
                Thread.Sleep(100);
            }
            catch (UnauthorizedAccessException)
            {
                Thread.Sleep(100);
            }
        }
    }
}
