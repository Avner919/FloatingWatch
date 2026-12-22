using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FloatingWatch.Tests;

[TestClass]
[DoNotParallelize]
public sealed class WatcherProcessTests
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan VerificationTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan OutputTimeout = TimeSpan.FromSeconds(5);

    [TestMethod]
    public void WatcherVerifiesSingleCodeEditOnceAndReportsResult()
    {
        using var scenario = new WatcherScenario("edit-once");
        scenario.WriteSample("class Sample { public int Value = 1; }");
        scenario.StartWatcher();
        scenario.WaitForStarted();

        scenario.WriteSample("class Sample { public int Value = 2; }");
        JsonElement closed = scenario.WaitForClosed(1);

        string episodeId = closed.GetProperty("episodeId").GetString()!;
        Assert.AreEqual("succeeded", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(0, closed.GetProperty("attemptsUsed").GetInt32());

        CollectionAssert.AreEqual(new[] { "restore", "build", "test" }, scenario.ReadMarker());

        List<JsonElement> opened = scenario.Events("episode.opened");
        Assert.AreEqual(1, opened.Count);
        Assert.AreEqual(episodeId, opened[0].GetProperty("episodeId").GetString());
        Assert.IsFalse(string.IsNullOrWhiteSpace(opened[0].GetProperty("fingerprint").GetString()));

        List<JsonElement> completed = scenario.Events("verification.completed");
        Assert.AreEqual(1, completed.Count);
        Assert.AreEqual(episodeId, completed[0].GetProperty("episodeId").GetString());
        Assert.AreEqual("initial", completed[0].GetProperty("check").GetString());
        Assert.IsTrue(completed[0].GetProperty("passed").GetBoolean());
        Assert.AreEqual(JsonValueKind.Null, completed[0].GetProperty("failedStep").ValueKind);
        AssertSteps(completed[0], 0, 0, 0);

        List<JsonElement> started = scenario.Events("watcher.started");
        Assert.AreEqual(1, started.Count);
        Assert.IsTrue(started[0].GetProperty("pid").GetInt32() > 0);
        Assert.AreEqual(scenario.Root, Path.GetFullPath(started[0].GetProperty("root").GetString()!));
        Assert.IsTrue(DateTimeOffset.TryParse(started[0].GetProperty("at").GetString(), out _));

        scenario.WaitForOutput(stdout: true, "VERIFICATION PASSED");
        scenario.WaitForOutput(stdout: true, "episode=" + episodeId);

        scenario.SetTestFailure();
        scenario.WriteSample("class Sample { public int Value = 3; }");
        JsonElement failedClosed = scenario.WaitForClosed(2);
        string failedEpisodeId = failedClosed.GetProperty("episodeId").GetString()!;
        Assert.AreNotEqual(episodeId, failedEpisodeId);
        Assert.AreEqual("verification-failed", failedClosed.GetProperty("outcome").GetString());
        Assert.AreEqual(0, failedClosed.GetProperty("attemptsUsed").GetInt32());
        Assert.IsFalse(string.IsNullOrWhiteSpace(failedClosed.GetProperty("message").GetString()));

        completed = scenario.Events("verification.completed");
        Assert.AreEqual(2, completed.Count);
        Assert.IsFalse(completed[1].GetProperty("passed").GetBoolean());
        Assert.AreEqual("test", completed[1].GetProperty("failedStep").GetString());
        AssertSteps(completed[1], 0, 0, 1);

        scenario.WaitForOutput(stdout: false, "VERIFICATION FAILED");
        scenario.WaitForOutput(stdout: false, "episode=" + failedEpisodeId);
        scenario.WaitForOutput(stdout: false, "step=test");
        scenario.AssertStillRunning();
        CollectionAssert.AreEqual(
            new[] { "restore", "build", "test", "restore", "build", "test" },
            scenario.ReadMarker());

        scenario.ClearTestFailure();
        scenario.WriteSample("class Sample { public int Value = 4; }");
        JsonElement recoveredClosed = scenario.WaitForClosed(3);
        Assert.AreEqual("succeeded", recoveredClosed.GetProperty("outcome").GetString());
        Assert.AreNotEqual(failedEpisodeId, recoveredClosed.GetProperty("episodeId").GetString());
        CollectionAssert.AreEqual(
            new[] { "restore", "build", "test", "restore", "build", "test", "restore", "build", "test" },
            scenario.ReadMarker());
    }

    [TestMethod]
    public void BuildOutputAndDuplicateWritesDoNotStartAnotherVerification()
    {
        using var scenario = new WatcherScenario("noise");
        scenario.WriteSample("class Sample { public int Value = 1; }");
        scenario.StartWatcher();
        scenario.WaitForStarted();

        scenario.WriteSample("class Sample { public int Value = 2; }");
        JsonElement closed = scenario.WaitForClosed(1);
        Assert.AreEqual("succeeded", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(1, scenario.Events("verification.completed").Count);
        CollectionAssert.AreEqual(new[] { "restore", "build", "test" }, scenario.ReadMarker());

        scenario.WriteSampleBytes(File.ReadAllBytes(scenario.SamplePath));
        scenario.WriteFile("src/Sample/bin/Generated.dll", "build output");
        scenario.WriteFile("src/Sample/obj/Generated.tmp", "build output");
        scenario.WriteFile("src/bin/Generated.dll", "build output");
        scenario.WriteFile("src/obj/Generated.tmp", "build output");
        scenario.WriteFile("artifacts/watcher/state.json", "{}");
        scenario.WriteFile("artifacts/watcher/extra-state.tmp", "noise");

        Thread.Sleep(1500);

        scenario.AssertStillRunning();
        CollectionAssert.AreEqual(new[] { "restore", "build", "test" }, scenario.ReadMarker());
        Assert.AreEqual(1, scenario.Events("verification.completed").Count);
        Assert.AreEqual(1, scenario.Events("episode.opened").Count);
        Assert.AreEqual(1, scenario.Events("episode.closed").Count);
    }

    [TestMethod]
    public void EditDuringVerificationRunsOneFollowUpVerification()
    {
        using var scenario = new WatcherScenario("follow-up", gatedTest: true);
        scenario.WriteSample("class Sample { public int Value = 1; }");
        scenario.StartWatcher();
        scenario.WaitForStarted();

        scenario.WriteSample("class Sample { public int Value = 2; }");
        scenario.WaitForMarker("test", 1);

        scenario.WriteSample("class Sample { public int Value = 3; }");
        Thread.Sleep(400);
        scenario.AllowGatedTest();

        scenario.WaitForClosed(2);
        scenario.WaitFor(() => scenario.Events("verification.completed").Count == 2, VerificationTimeout,
            "the follow-up verification.completed did not appear in the journal.");

        List<JsonElement> opened = scenario.Events("episode.opened");
        Assert.AreEqual(2, opened.Count);
        string firstFingerprint = opened[0].GetProperty("fingerprint").GetString()!;
        string secondFingerprint = opened[1].GetProperty("fingerprint").GetString()!;
        Assert.AreNotEqual(firstFingerprint, secondFingerprint);
        Assert.AreNotEqual(opened[0].GetProperty("episodeId").GetString(),
            opened[1].GetProperty("episodeId").GetString());

        List<JsonElement> completed = scenario.Events("verification.completed");
        Assert.AreEqual(2, completed.Count);
        Assert.IsTrue(completed[0].GetProperty("passed").GetBoolean());
        Assert.IsTrue(completed[1].GetProperty("passed").GetBoolean());
        List<JsonElement> closed = scenario.Events("episode.closed");
        Assert.AreEqual(2, closed.Count);
        Assert.IsTrue(closed.All(item => item.GetProperty("outcome").GetString() == "succeeded"));
        CollectionAssert.AreEqual(
            new[] { "restore", "build", "test", "restore", "build", "test" },
            scenario.ReadMarker());

        Thread.Sleep(1000);

        scenario.AssertStillRunning();
        Assert.AreEqual(2, scenario.Events("episode.opened").Count);
        Assert.AreEqual(2, scenario.Events("verification.completed").Count);
        Assert.AreEqual(2, scenario.Events("episode.closed").Count);
        CollectionAssert.AreEqual(
            new[] { "restore", "build", "test", "restore", "build", "test" },
            scenario.ReadMarker());
    }

    [TestMethod]
    public void RepairWorktreeDoesNotRetriggerAndNewExternalEditOpensNewEpisode()
    {
        using var scenario = new WatcherRepairScenario("process-repair-limit", repairAction: "broken");
        string head = scenario.Git("rev-parse", "main");
        string branch = scenario.Git("branch", "--show-current");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WriteSample("class Sample { public int Value = 51; }");
        string statusAfterEdit = scenario.Git("status", "--porcelain");

        JsonElement firstClosed = scenario.WaitForClosed(1);
        Assert.AreEqual("repair-exhausted", firstClosed.GetProperty("outcome").GetString());
        Assert.AreEqual(1, firstClosed.GetProperty("attemptsUsed").GetInt32());
        string firstEpisode = firstClosed.GetProperty("episodeId").GetString()!;
        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length);
        Assert.AreEqual(2, scenario.Events("verification.completed").Count);
        Assert.AreEqual(6, scenario.ReadMarker().Length);

        scenario.WriteSampleBytes(File.ReadAllBytes(scenario.SamplePath));
        Thread.Sleep(1300);
        Assert.AreEqual(1, scenario.Events("episode.opened").Count);
        Assert.AreEqual(2, scenario.Events("verification.completed").Count);
        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length);
        Assert.AreEqual(6, scenario.ReadMarker().Length);

        scenario.WriteSample("class Sample { public int Value = 52; }");
        JsonElement secondClosed = scenario.WaitForClosed(2);
        string secondEpisode = secondClosed.GetProperty("episodeId").GetString()!;
        Assert.AreNotEqual(firstEpisode, secondEpisode);
        Assert.AreEqual("repair-exhausted", secondClosed.GetProperty("outcome").GetString());
        Assert.AreEqual(1, secondClosed.GetProperty("attemptsUsed").GetInt32());
        Assert.AreEqual(2, scenario.Events("episode.opened").Count);
        Assert.AreEqual(4, scenario.Events("verification.completed").Count);
        Assert.AreEqual(2, scenario.ReadLines("repair-invocations.txt").Length);
        Assert.AreEqual(12, scenario.ReadMarker().Length);

        Assert.AreEqual(head, scenario.Git("rev-parse", "main"));
        Assert.AreEqual(branch, scenario.Git("branch", "--show-current"));
        Assert.AreEqual(statusAfterEdit, scenario.Git("status", "--porcelain"));
        Assert.AreEqual("class Sample { public int Value = 52; }", File.ReadAllText(scenario.SamplePath).Trim());
    }

    [TestMethod]
    public void EpisodeAndAttemptSurviveRestart()
    {
        using var scenario = new WatcherRepairScenario("process-restart", repairAction: "broken");
        string head = scenario.Git("rev-parse", "main");
        string branchBefore = scenario.Git("branch", "--show-current");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WriteSample("class Sample { public int Value = 81; }");
        JsonElement firstClosed = scenario.WaitForClosed(1);
        string firstEpisode = firstClosed.GetProperty("episodeId").GetString()!;
        Assert.AreEqual("repair-exhausted", firstClosed.GetProperty("outcome").GetString());
        Assert.AreEqual(1, firstClosed.GetProperty("attemptsUsed").GetInt32());
        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length);
        Assert.AreEqual(2, scenario.Events("verification.completed").Count);
        Assert.AreEqual(6, scenario.ReadMarker().Length);
        int startedCount = scenario.Events("watcher.started").Count;

        scenario.StopWatcher();
        File.Delete(Path.Combine(scenario.Root, "marker.txt"));
        File.Delete(Path.Combine(scenario.Root, "repair-invocations.txt"));
        scenario.ResetOutput();
        scenario.StartWatcher();
        scenario.WaitForEventCount("watcher.started", startedCount + 1);

        scenario.WriteSampleBytes(File.ReadAllBytes(scenario.SamplePath));
        Thread.Sleep(1300);
        Assert.AreEqual(0, scenario.ReadMarker().Length, "restart with the same fingerprint must not run steps.");
        Assert.AreEqual(0, scenario.ReadLines("repair-invocations.txt").Length,
            "restart with the same fingerprint must not call repair.");
        Assert.AreEqual(1, scenario.Events("episode.opened").Count);
        Assert.AreEqual(2, scenario.Events("verification.completed").Count);
        Assert.AreEqual(1, scenario.Events("episode.closed").Count);
        scenario.AssertStillRunning();

        scenario.WriteSample("class Sample { public int Value = 82; }");
        JsonElement secondClosed = scenario.WaitForClosed(2);
        string secondEpisode = secondClosed.GetProperty("episodeId").GetString()!;
        Assert.AreNotEqual(firstEpisode, secondEpisode);
        Assert.AreEqual("repair-exhausted", secondClosed.GetProperty("outcome").GetString());
        Assert.AreEqual(1, secondClosed.GetProperty("attemptsUsed").GetInt32());
        Assert.AreEqual(2, scenario.Events("episode.opened").Count);
        Assert.AreEqual(4, scenario.Events("verification.completed").Count);
        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length);
        Assert.AreEqual(6, scenario.ReadMarker().Length);
        Assert.AreEqual(head, scenario.Git("rev-parse", "main"));
        Assert.AreEqual(branchBefore, scenario.Git("branch", "--show-current"));

        List<JsonElement> finished = scenario.Events("repair.finished");
        Assert.AreEqual(2, finished.Count);
        StringAssert.Contains(finished[0].GetProperty("branch").GetString()!, firstEpisode);
        Assert.IsFalse(string.IsNullOrWhiteSpace(finished[0].GetProperty("commit").GetString()));
        using JsonDocument state = JsonDocument.Parse(File.ReadAllBytes(scenario.StatePath));
        JsonElement episode = state.RootElement.GetProperty("episode");
        Assert.AreEqual(secondEpisode, episode.GetProperty("id").GetString());
        Assert.AreEqual("repair-exhausted", episode.GetProperty("status").GetString());
        Assert.AreEqual(1, episode.GetProperty("attemptsUsed").GetInt32());
    }

    [TestMethod]
    public void InterruptedRepairReportsStableFailureOnce()
    {
        using var scenario = new WatcherRepairScenario("process-repairing-recovery", repairAction: "fix");
        string head = scenario.Git("rev-parse", "main");
        string branchBefore = scenario.Git("branch", "--show-current");
        string fingerprint = scenario.ComputeFingerprint();
        string seededId = "seed00000009";
        string seededBranch = "fix/auto-20261222-000000-" + seededId;
        string seededCommit = new string('f', 40);
        scenario.SeedState("repairing", fingerprint, 1, seededId, seededBranch, seededCommit);
        scenario.StartWatcher();
        scenario.WaitForStarted();
        JsonElement closed = scenario.WaitForClosed(1);

        Assert.AreEqual("repair-exhausted", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(1, closed.GetProperty("attemptsUsed").GetInt32());
        Assert.AreEqual(seededId, closed.GetProperty("episodeId").GetString());
        Assert.AreEqual(0, scenario.Events("repair.started").Count);
        Assert.AreEqual(0, scenario.Events("verification.completed").Count);
        Assert.AreEqual(0, scenario.ReadMarker().Length);
        Assert.AreEqual(0, scenario.ReadLines("repair-invocations.txt").Length);
        scenario.WaitForOutput(stdout: false, "REPAIR EXHAUSTED");
        Assert.AreEqual(1, CountLinesContaining(scenario.Snapshot(stdout: false), "REPAIR EXHAUSTED"));
        Assert.AreEqual(1, scenario.Events("episode.closed").Count);

        scenario.WriteSample("class Sample { public int Value = 91; }");
        scenario.WaitForClosed(2);
        List<JsonElement> closedEvents = scenario.Events("episode.closed");
        Assert.AreEqual("succeeded", closedEvents[1].GetProperty("outcome").GetString());
        Assert.AreNotEqual(seededId, closedEvents[1].GetProperty("episodeId").GetString());
        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length,
            "only the new episode may invoke the repair command, once.");
        Assert.AreEqual(6, scenario.ReadMarker().Length);
        Assert.AreEqual(1, scenario.Events("repair.started").Count);
        Assert.AreEqual(2, scenario.Events("verification.completed").Count);
        Assert.AreEqual(1, CountLinesContaining(scenario.Snapshot(stdout: false), "REPAIR EXHAUSTED"));
        Assert.AreEqual(head, scenario.Git("rev-parse", "main"));
        Assert.AreEqual(branchBefore, scenario.Git("branch", "--show-current"));
    }

    [TestMethod]
    public void ExclusiveWatchedFileReadFailureDoesNotOpenEpisodeUntilContentChanges()
    {
        using var scenario = new WatcherScenario("read-failure");
        scenario.WriteSample("class Sample { public int Value = 1; }");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        string statePath = Path.Combine(scenario.Root, "artifacts", "watcher", "state.json");
        byte[] stateBefore = File.ReadAllBytes(statePath);

        using (var held = new FileStream(scenario.SamplePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            string touch = Path.Combine(scenario.Root, "src", "touch.tmp");
            File.WriteAllText(touch, "touch");
            File.Delete(touch);
            WaitWithoutNewEpisode(scenario, TimeSpan.FromMilliseconds(750), 0, 0, 0,
                "while the watched file is exclusively held");
            CollectionAssert.AreEqual(stateBefore, File.ReadAllBytes(statePath),
                "state.json must not be rewritten while the snapshot is incomplete.");
        }

        WaitWithoutNewEpisode(scenario, TimeSpan.FromMilliseconds(700), 0, 0, 0,
            "after the file is released without content changes");

        scenario.WriteSample("class Sample { public int Value = 2; }");
        JsonElement closed = scenario.WaitForClosed(1);
        Assert.AreEqual("succeeded", closed.GetProperty("outcome").GetString());
        scenario.WaitForOutput(stdout: true, "VERIFICATION PASSED");
        Assert.AreEqual(1, scenario.Events("episode.opened").Count,
            "exactly one episode may open for the real content change.");
        Assert.AreEqual(1, scenario.Events("verification.completed").Count);
        CollectionAssert.AreEqual(new[] { "restore", "build", "test" }, scenario.ReadMarker());
        WaitWithoutNewEpisode(scenario, TimeSpan.FromMilliseconds(400), 1, 1, 3,
            "after the single episode for the recovered content change");
        Assert.AreEqual(1, scenario.Events("episode.opened").Count);
        Assert.AreEqual(1, scenario.Events("verification.completed").Count);
        scenario.AssertStillRunning();
    }

    [TestMethod]
    public void DirectoryCreatedAfterStartIsWatchedRecursively()
    {
        using var scenario = new WatcherScenario("late-directory",
            watchTargets: ["src/Sample.cs", "src/NewFeature"]);
        scenario.WriteSample("class Sample { public int Value = 1; }");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        WaitWithoutNewEpisode(scenario, TimeSpan.FromMilliseconds(400), 0, 0, 0,
            "before the missing watch directory exists");

        Directory.CreateDirectory(Path.Combine(scenario.Root, "src", "NewFeature"));
        WaitWithoutNewEpisode(scenario, TimeSpan.FromMilliseconds(700), 0, 0, 0,
            "after the missing directory was created but before a file inside it exists");

        scenario.WriteFile("src/NewFeature/Sample.cs", "class NewFeature { public int Value = 2; }");
        JsonElement closed = scenario.WaitForClosed(1);
        Assert.AreEqual("succeeded", closed.GetProperty("outcome").GetString());
        List<JsonElement> opened = scenario.Events("episode.opened");
        Assert.AreEqual(1, opened.Count, "exactly one episode must open for the late-created directory file.");
        List<JsonElement> completed = scenario.Events("verification.completed");
        Assert.AreEqual(1, completed.Count);
        Assert.IsTrue(completed[0].GetProperty("passed").GetBoolean());
        CollectionAssert.AreEqual(new[] { "restore", "build", "test" }, scenario.ReadMarker());
        scenario.WaitForOutput(stdout: true, "VERIFICATION PASSED");
        scenario.AssertStillRunning();
    }

    private static void WaitWithoutNewEpisode(WatcherScenario scenario, TimeSpan duration, int opened, int completed,
        int markerCount, string phase)
    {
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < duration)
        {
            Assert.AreEqual(opened, scenario.Events("episode.opened").Count,
                $"no additional episode may open {phase}.");
            Assert.AreEqual(completed, scenario.Events("verification.completed").Count,
                $"no additional verification may run {phase}.");
            Assert.AreEqual(markerCount, scenario.ReadMarker().Length,
                $"no additional verification step may run {phase}.");
            Thread.Sleep(50);
        }
    }

    private static int CountLinesContaining(string text, string value)
    {
        return text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Count(line => line.Contains(value, StringComparison.Ordinal));
    }

    private static void AssertSteps(JsonElement completed, params int[] expectedExitCodes)
    {
        JsonElement steps = completed.GetProperty("steps");
        Assert.AreEqual(3, steps.GetArrayLength());
        string[] kinds = steps.EnumerateArray()
            .Select(step => step.GetProperty("kind").GetString()!).ToArray();
        CollectionAssert.AreEqual(new[] { "restore", "build", "test" }, kinds);
        int index = 0;
        foreach (JsonElement step in steps.EnumerateArray())
        {
            Assert.AreEqual(expectedExitCodes[index], step.GetProperty("exitCode").GetInt32());
            Assert.IsFalse(step.GetProperty("timedOut").GetBoolean());
            Assert.IsTrue(step.GetProperty("durationMs").GetInt64() >= 0);
            Assert.AreEqual(JsonValueKind.String, step.GetProperty("outputTail").ValueKind);
            index++;
        }
    }

    private sealed class WatcherScenario : IDisposable
    {
        private static readonly string[] NoiseDirectories =
            ["bin", "obj", ".git", ".artifacts", "artifacts", ".vs"];
        private readonly List<string> _stdout = [];
        private readonly List<string> _stderr = [];
        private readonly object _outputGate = new();
        private readonly string[] _watchTargets;
        private Process? _process;
        private bool _disposed;

        internal WatcherScenario(string name, bool gatedTest = false, string[]? watchTargets = null)
        {
            _watchTargets = watchTargets ?? ["src", "tests", "FloatingWatch.slnx", "global.json"];
            Root = Path.Combine(Path.GetTempPath(), "FloatingWatch-WatcherProcessTests",
                name + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(Root, "src"));
            Directory.CreateDirectory(Path.Combine(Root, "stubs"));
            File.WriteAllText(Path.Combine(Root, "src", "Sample.cs"),
                "class Sample { public int Value = 0; }", new UTF8Encoding(false));
            WriteStub("restore", "echo restore>>marker.txt");
            WriteStub("build", "echo build>>marker.txt");
            WriteStub("test", gatedTest
                ? "echo test>>marker.txt\r\n:wait\r\nif exist allow-test.flag goto ready\r\n" +
                  "ping -n 2 127.0.0.1 >nul\r\ngoto wait\r\n:ready\r\n" +
                  "echo Test run summary: Passed!\r\necho   total: 1\r\necho   failed: 0\r\n" +
                  "echo   succeeded: 1\r\necho   skipped: 0\r\necho   duration: 1ms\r\nexit /b 0"
                : "echo test>>marker.txt\r\nif exist test-fail.flag goto failed\r\n" +
                  "echo Test run summary: Passed!\r\necho   total: 1\r\necho   failed: 0\r\n" +
                  "echo   succeeded: 1\r\necho   skipped: 0\r\necho   duration: 1ms\r\nexit /b 0\r\n" +
                  ":failed\r\necho Test run summary: Failed!\r\necho   total: 1\r\necho   failed: 1\r\n" +
                  "echo   succeeded: 0\r\necho   skipped: 0\r\necho   duration: 1ms\r\nexit /b 1");
            WriteConfiguration();
        }

        internal string Root { get; }

        internal string SamplePath => Path.Combine(Root, "src", "Sample.cs");

        internal string JournalPath => Path.Combine(Root, "artifacts", "watcher", "journal.jsonl");

        private string MarkerPath => Path.Combine(Root, "marker.txt");

        private string FailureFlagPath => Path.Combine(Root, "test-fail.flag");

        internal void WriteSample(string content)
        {
            File.WriteAllText(SamplePath, content, new UTF8Encoding(false));
        }

        internal void WriteSampleBytes(byte[] bytes) => File.WriteAllBytes(SamplePath, bytes);

        internal void WriteFile(string relativePath, string content)
        {
            string fullPath = Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllText(fullPath, content, new UTF8Encoding(false));
        }

        internal void SetTestFailure() => File.WriteAllText(FailureFlagPath, "fail");

        internal void ClearTestFailure() => File.Delete(FailureFlagPath);

        internal void AllowGatedTest() => File.WriteAllText(Path.Combine(Root, "allow-test.flag"), "go");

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
                if (args.Data is null)
                {
                    return;
                }

                lock (_outputGate)
                {
                    _stdout.Add(args.Data);
                }
            };
            _process.ErrorDataReceived += (_, args) =>
            {
                if (args.Data is null)
                {
                    return;
                }

                lock (_outputGate)
                {
                    _stderr.Add(args.Data);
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

        internal List<JsonElement> Events(string name)
        {
            return ReadJournal()
                .Where(element => element.TryGetProperty("event", out JsonElement value) &&
                                  value.ValueKind == JsonValueKind.String && value.GetString() == name)
                .ToList();
        }

        internal string[] ReadMarker()
        {
            if (!File.Exists(MarkerPath))
            {
                return [];
            }

            return ReadAllTextShared(MarkerPath)
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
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

        private string Snapshot(bool stdout)
        {
            lock (_outputGate)
            {
                return stdout ? string.Join("\n", _stdout) : string.Join("\n", _stderr);
            }
        }

        private List<JsonElement> ReadJournal()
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
                    // A partially flushed last line is re-read on the next poll.
                }
            }

            return events;
        }

        private static string ReadAllTextShared(string path)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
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

        private void WriteStub(string kind, string body)
        {
            string path = Path.Combine(Root, "stubs", kind + ".cmd");
            File.WriteAllText(path, "@echo off\r\n" + body + "\r\nexit /b 0\r\n", new UTF8Encoding(false));
        }

        private void WriteConfiguration()
        {
            string commandProcessor = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe";
            object[] steps =
            [
                new
                {
                    kind = "restore", executable = commandProcessor,
                    arguments = new[] { "/d", "/c", "stubs\\restore.cmd" }, timeoutSeconds = 30
                },
                new
                {
                    kind = "build", executable = commandProcessor,
                    arguments = new[] { "/d", "/c", "stubs\\build.cmd" }, timeoutSeconds = 30
                },
                new
                {
                    kind = "test", executable = commandProcessor,
                    arguments = new[] { "/d", "/c", "stubs\\test.cmd" }, timeoutSeconds = 30
                }
            ];
            var configuration = new
            {
                root = ".",
                watch = _watchTargets,
                excludeDirectories = NoiseDirectories,
                debounceMilliseconds = 150,
                stateDirectory = "artifacts/watcher",
                verification = new
                {
                    solution = "FloatingWatch.slnx",
                    dotnetPath = (string?)null,
                    timeoutSeconds = 30,
                    steps
                },
                repair = new { command = (string?)null, arguments = Array.Empty<string>(), timeoutSeconds = 30 }
            };
            File.WriteAllText(Path.Combine(Root, "watcher.json"),
                JsonSerializer.Serialize(configuration, new JsonSerializerOptions { WriteIndented = true }),
                new UTF8Encoding(false));
        }

        private static string FindBuiltWatcherExecutable()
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
            if (_process is not null)
            {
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
                    // The process already ended.
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    // The process already ended and the handle is no longer usable.
                }
                finally
                {
                    _process.Dispose();
                }
            }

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
}
