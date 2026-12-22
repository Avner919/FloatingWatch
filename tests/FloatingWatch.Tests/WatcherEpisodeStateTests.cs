using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FloatingWatch.Watcher;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FloatingWatch.Tests;

[TestClass]
[DoNotParallelize]
public sealed class WatcherEpisodeStateTests
{
    private const string FingerprintA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    [TestMethod]
    public void StateStoreRoundTripsAndWritesAtomically()
    {
        using var tree = new TempStateTree();
        string stateDirectory = Path.Combine(tree.Root, "artifacts", "watcher");
        var store = new EpisodeStateStore(stateDirectory, tree.Root);
        Assert.IsFalse(store.Exists);
        EpisodeState initial = store.Load();
        Assert.AreEqual(1, initial.Version);
        Assert.AreEqual(Path.GetFullPath(tree.Root), initial.Root, ignoreCase: true);
        Assert.IsNull(initial.LastFingerprint);
        Assert.IsNull(initial.Episode);

        string branch = "fix/auto-20261222-101010-abc123def456";
        string commit = new string('b', 40);
        var state = new EpisodeState
        {
            LastFingerprint = FingerprintA,
            Episode = new EpisodeRecord
            {
                Id = "abc123def456",
                Fingerprint = FingerprintA,
                Status = EpisodeStatus.RepairExhausted,
                AttemptsUsed = 1,
                RepairBranch = branch,
                RepairCommit = commit
            }
        };
        store.Save(state);

        Assert.IsTrue(store.Exists);
        byte[] bytes = File.ReadAllBytes(store.StatePath);
        Assert.IsFalse(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF,
            "state.json must be UTF-8 without BOM.");
        using (JsonDocument document = JsonDocument.Parse(bytes))
        {
            JsonElement root = document.RootElement;
            CollectionAssert.AreEquivalent(
                new[] { "version", "root", "lastFingerprint", "episode" },
                root.EnumerateObject().Select(property => property.Name).ToArray());
            Assert.AreEqual(1, root.GetProperty("version").GetInt32());
            Assert.AreEqual(Path.GetFullPath(tree.Root), root.GetProperty("root").GetString(), ignoreCase: true);
            Assert.AreEqual(FingerprintA, root.GetProperty("lastFingerprint").GetString());
            JsonElement episode = root.GetProperty("episode");
            CollectionAssert.AreEquivalent(
                new[] { "id", "fingerprint", "status", "attemptsUsed", "repairBranch", "repairCommit" },
                episode.EnumerateObject().Select(property => property.Name).ToArray());
            Assert.AreEqual("abc123def456", episode.GetProperty("id").GetString());
            Assert.AreEqual(FingerprintA, episode.GetProperty("fingerprint").GetString());
            Assert.AreEqual("repair-exhausted", episode.GetProperty("status").GetString());
            Assert.AreEqual(1, episode.GetProperty("attemptsUsed").GetInt32());
            Assert.AreEqual(branch, episode.GetProperty("repairBranch").GetString());
            Assert.AreEqual(commit, episode.GetProperty("repairCommit").GetString());
        }

        CollectionAssert.AreEqual(new[] { "state.json" },
            Directory.GetFiles(stateDirectory).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal).ToArray(),
            "no temporary state files may remain after Save.");
        EpisodeState loaded = store.Load();
        Assert.AreEqual(1, loaded.Version);
        Assert.AreEqual(FingerprintA, loaded.LastFingerprint);
        Assert.IsNotNull(loaded.Episode);
        Assert.AreEqual("abc123def456", loaded.Episode!.Id);
        Assert.AreEqual(EpisodeStatus.RepairExhausted, loaded.Episode.Status);
        Assert.AreEqual(1, loaded.Episode.AttemptsUsed);
        Assert.AreEqual(branch, loaded.Episode.RepairBranch);
        Assert.AreEqual(commit, loaded.Episode.RepairCommit);

        store.Save(new EpisodeState { LastFingerprint = FingerprintA, Episode = null });
        Assert.IsNull(store.Load().Episode);
        CollectionAssert.AreEqual(new[] { "state.json" },
            Directory.GetFiles(stateDirectory).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal).ToArray());
    }

    [TestMethod]
    public void UnknownFieldOrWrongRootIsRejected()
    {
        using var tree = new TempStateTree();
        string stateDirectory = Path.Combine(tree.Root, "artifacts", "watcher");
        Directory.CreateDirectory(stateDirectory);
        var store = new EpisodeStateStore(stateDirectory, tree.Root);

        void AssertRejected(Dictionary<string, object?> state, string because)
        {
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(state, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllBytes(store.StatePath, bytes);
            byte[] before = File.ReadAllBytes(store.StatePath);
            AssertThrows<EpisodeStateException>(() => store.Load(), because);
            CollectionAssert.AreEqual(before, File.ReadAllBytes(store.StatePath),
                "Load must not overwrite a rejected state file.");
        }

        Dictionary<string, object?> unknownTopLevel = CreateState(tree.Root);
        unknownTopLevel["unexpected"] = true;
        AssertRejected(unknownTopLevel, "an unknown top-level field must be rejected.");

        Dictionary<string, object?> unknownEpisode = CreateState(tree.Root);
        ((Dictionary<string, object?>)unknownEpisode["episode"]!)["unexpected"] = true;
        AssertRejected(unknownEpisode, "an unknown episode field must be rejected.");

        Dictionary<string, object?> wrongRoot = CreateState(tree.Root);
        wrongRoot["root"] = Path.Combine(Path.GetTempPath(), "some-other-root");
        AssertRejected(wrongRoot, "a foreign root must be rejected.");

        Dictionary<string, object?> wrongVersion = CreateState(tree.Root);
        wrongVersion["version"] = 2;
        AssertRejected(wrongVersion, "a wrong state version must be rejected.");

        Dictionary<string, object?> badStatus = CreateState(tree.Root);
        ((Dictionary<string, object?>)badStatus["episode"]!)["status"] = "running";
        AssertRejected(badStatus, "an unknown episode status must be rejected.");

        Dictionary<string, object?> badAttempts = CreateState(tree.Root);
        ((Dictionary<string, object?>)badAttempts["episode"]!)["attemptsUsed"] = 2;
        AssertRejected(badAttempts, "attemptsUsed other than 0 or 1 must be rejected.");

        Dictionary<string, object?> emptyId = CreateState(tree.Root);
        ((Dictionary<string, object?>)emptyId["episode"]!)["id"] = "";
        AssertRejected(emptyId, "an empty episode id must be rejected.");

        Dictionary<string, object?> missingLastFingerprint = CreateState(tree.Root);
        missingLastFingerprint.Remove("lastFingerprint");
        AssertRejected(missingLastFingerprint, "a missing required field must be rejected.");

        Dictionary<string, object?> missingEpisode = CreateState(tree.Root);
        missingEpisode.Remove("episode");
        AssertRejected(missingEpisode, "a missing episode field must be rejected.");

        Dictionary<string, object?> wrongTypeVersion = CreateState(tree.Root);
        wrongTypeVersion["version"] = "1";
        AssertRejected(wrongTypeVersion, "a wrong field type must be rejected.");

        File.WriteAllText(store.StatePath, "{not json", new UTF8Encoding(false));
        AssertThrows<EpisodeStateException>(() => store.Load(), "corrupt JSON must be rejected.");
    }

    [TestMethod]
    public void StateTempFileIsCleanedUpOnWriteFailure()
    {
        using var tree = new TempStateTree();
        string stateDirectory = Path.Combine(tree.Root, "artifacts", "watcher");
        var store = new EpisodeStateStore(stateDirectory, tree.Root);
        store.Save(new EpisodeState { LastFingerprint = FingerprintA, Episode = null });
        byte[] before = File.ReadAllBytes(store.StatePath);

        using (var hold = new FileStream(store.StatePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            EpisodeStateException exception = AssertThrows<EpisodeStateException>(
                () => store.Save(new EpisodeState { LastFingerprint = new string('c', 64), Episode = null }),
                "Save against a locked state file must fail.");
            StringAssert.Contains(exception.Message, "cannot write state");
            CollectionAssert.AreEqual(new[] { "state.json" },
                Directory.GetFiles(stateDirectory).Select(Path.GetFileName)
                    .OrderBy(name => name, StringComparer.Ordinal).ToArray(),
                "the temporary state file must be removed after a failed Save.");
            CollectionAssert.AreEqual(before, File.ReadAllBytes(store.StatePath),
                "a failed Save must not change the existing state file.");
        }

        store.Save(new EpisodeState { LastFingerprint = new string('d', 64), Episode = null });
        CollectionAssert.AreEqual(new[] { "state.json" },
            Directory.GetFiles(stateDirectory).Select(Path.GetFileName)
                .OrderBy(name => name, StringComparer.Ordinal).ToArray());
    }

    [TestMethod]
    public void ChangedSnapshotWhileWatcherWasDownOpensNewEpisode()
    {
        using var scenario = new WatcherRepairScenario("state-changed-down", repairAction: "fix");
        string oldFingerprint = scenario.ComputeFingerprint();
        scenario.SeedState(EpisodeStatus.Verifying, oldFingerprint, 0, "seed00000003");
        scenario.WriteSample("class Sample { public int Value = 61; }");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WaitForClosed(2);

        List<JsonElement> closed = scenario.Events("episode.closed");
        Assert.AreEqual("superseded", closed[0].GetProperty("outcome").GetString());
        Assert.AreEqual("seed00000003", closed[0].GetProperty("episodeId").GetString());
        Assert.AreEqual("succeeded", closed[1].GetProperty("outcome").GetString());
        string newEpisodeId = closed[1].GetProperty("episodeId").GetString()!;
        Assert.AreNotEqual("seed00000003", newEpisodeId);
        Assert.AreEqual(1, closed[1].GetProperty("attemptsUsed").GetInt32());

        List<JsonElement> opened = scenario.Events("episode.opened");
        Assert.AreEqual(1, opened.Count);
        Assert.AreEqual(newEpisodeId, opened[0].GetProperty("episodeId").GetString());
        List<JsonElement> completed = scenario.Events("verification.completed");
        Assert.AreEqual(2, completed.Count);
        Assert.AreEqual("initial", completed[0].GetProperty("check").GetString());
        Assert.IsFalse(completed[0].GetProperty("passed").GetBoolean());
        Assert.AreEqual("after-repair", completed[1].GetProperty("check").GetString());
        Assert.IsTrue(completed[1].GetProperty("passed").GetBoolean());
        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length);

        using JsonDocument state = JsonDocument.Parse(File.ReadAllBytes(scenario.StatePath));
        JsonElement episode = state.RootElement.GetProperty("episode");
        Assert.AreEqual(newEpisodeId, episode.GetProperty("id").GetString());
        Assert.AreEqual("succeeded", episode.GetProperty("status").GetString());
        Assert.AreEqual(1, episode.GetProperty("attemptsUsed").GetInt32());
        Assert.IsFalse(string.IsNullOrWhiteSpace(episode.GetProperty("repairBranch").GetString()));
        Assert.AreEqual(40, episode.GetProperty("repairCommit").GetString()!.Length);
    }

    [TestMethod]
    public void TerminalStateSuppressesVerificationOnRestart()
    {
        foreach ((string status, int attemptsUsed) in new[]
                 {
                     (EpisodeStatus.Succeeded, 0), (EpisodeStatus.RepairExhausted, 1)
                 })
        {
            using var scenario = new WatcherRepairScenario("state-terminal-" + status, repairAction: "fix");
            string fingerprint = scenario.ComputeFingerprint();
            string episodeId = attemptsUsed == 0 ? "seed00000001" : "seed00000002";
            scenario.SeedState(status, fingerprint, attemptsUsed, episodeId,
                attemptsUsed == 1 ? "fix/auto-20261222-000000-" + episodeId : null,
                attemptsUsed == 1 ? new string('e', 40) : null);
            byte[] stateBefore = File.ReadAllBytes(scenario.StatePath);

            scenario.StartWatcher();
            scenario.WaitForStarted();
            scenario.WriteSampleBytes(File.ReadAllBytes(scenario.SamplePath));
            Thread.Sleep(1100);

            Assert.AreEqual(0, scenario.Events("episode.opened").Count, $"{status}: no verification may start.");
            Assert.AreEqual(0, scenario.Events("verification.completed").Count, $"{status}: no step may run.");
            Assert.AreEqual(0, scenario.Events("episode.closed").Count, $"{status}: no close event may repeat.");
            Assert.AreEqual(0, scenario.Events("repair.started").Count, $"{status}: no repair may start.");
            Assert.AreEqual(0, scenario.ReadLines("repair-invocations.txt").Length,
                $"{status}: the repair command must not run.");
            Assert.AreEqual(0, scenario.ReadMarker().Length, $"{status}: verification steps must not run.");
            CollectionAssert.AreEqual(stateBefore, File.ReadAllBytes(scenario.StatePath),
                $"{status}: a terminal startup must not rewrite state.json.");
            scenario.AssertStillRunning();
        }
    }

    [TestMethod]
    public void CorruptStateFailsClosedWithoutRunningCommands()
    {
        using var scenario = new WatcherRepairScenario("state-corrupt", repairAction: "fix");
        byte[] corrupt = Encoding.UTF8.GetBytes("{\"version\":1,\"root\":");
        scenario.WriteStateBytes(corrupt);

        scenario.StartWatcher();
        int exitCode = scenario.WaitForExit(TimeSpan.FromSeconds(15));
        Assert.AreEqual(2, exitCode, $"stderr: {scenario.Snapshot(false)}");
        StringAssert.Contains(scenario.Snapshot(false), "STATE ERROR:");
        CollectionAssert.AreEqual(corrupt, File.ReadAllBytes(scenario.StatePath),
            "corrupt state must remain byte-for-byte unchanged.");
        Assert.AreEqual(0, scenario.ReadMarker().Length, "no verification step may run.");
        Assert.AreEqual(0, scenario.ReadLines("repair-invocations.txt").Length, "no repair command may run.");
        Assert.IsFalse(File.Exists(scenario.JournalPath), "state loading must fail before journal creation.");
        Assert.IsTrue(File.Exists(Path.Combine(scenario.StateDirectory, "watcher.lock")),
            "the lock file may be created before state loading fails.");
        using (WatcherProcessLock.Acquire(scenario.StateDirectory))
        {
            // The lock is released when the corrupted-state startup fails.
        }
    }

    [TestMethod]
    public async Task LateSecondWatcherReadsTerminalStateOnlyAfterAcquiringLock()
    {
        using var scenario = new WatcherRepairScenario("state-lock-order", repairAction: "broken");
        WatcherConfiguration configuration = await WatcherConfiguration.LoadAsync(
            Path.Combine(scenario.Root, "watcher.json"));
        using var firstCancel = new CancellationTokenSource();
        using var secondCancel = new CancellationTokenSource();
        using var secondAtLock = new ManualResetEventSlim(false);
        using var releaseSecond = new ManualResetEventSlim(false);
        Task<int>? second = null;
        Task<int> first = Task.Run(() => Program.RunWatcherAsync(configuration, firstCancel.Token));
        try
        {
            scenario.WaitFor(() => scenario.Events("watcher.started").Count >= 1, TimeSpan.FromSeconds(20),
                "the first watcher did not start.");

            second = Task.Run(() => Program.RunWatcherAsync(configuration, secondCancel.Token, () =>
            {
                secondAtLock.Set();
                releaseSecond.Wait(TimeSpan.FromSeconds(60));
            }));
            Assert.IsTrue(secondAtLock.Wait(TimeSpan.FromSeconds(20)),
                "the second watcher did not reach the point immediately before the lock.");

            scenario.WriteSample("class Sample { public int Value = 12; }");
            JsonElement closed = scenario.WaitForClosed(1);
            Assert.AreEqual("repair-exhausted", closed.GetProperty("outcome").GetString());
            Assert.AreEqual(1, closed.GetProperty("attemptsUsed").GetInt32());
            Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length,
                "the first watcher must spend exactly one repair attempt.");

            firstCancel.Cancel();
            Assert.IsTrue(await CompletesWithin(first, TimeSpan.FromSeconds(20)),
                "the first watcher did not stop after its terminal state was saved.");
            Assert.AreEqual(0, await first);

            byte[] stateBeforeSecond = File.ReadAllBytes(scenario.StatePath);
            int openedBefore = scenario.Events("episode.opened").Count;
            int completedBefore = scenario.Events("verification.completed").Count;
            int repairsBefore = scenario.ReadLines("repair-invocations.txt").Length;
            string[] markerBefore = scenario.ReadMarker();
            int startedBefore = scenario.Events("watcher.started").Count;

            releaseSecond.Set();
            scenario.WaitFor(() => scenario.Events("watcher.started").Count > startedBefore,
                TimeSpan.FromSeconds(20), "the late second watcher did not start after the lock was released.");

            var watch = Stopwatch.StartNew();
            while (watch.Elapsed < TimeSpan.FromMilliseconds(1000))
            {
                Assert.AreEqual(openedBefore, scenario.Events("episode.opened").Count,
                    "the late second watcher must not open a new episode for the terminal snapshot.");
                Assert.AreEqual(completedBefore, scenario.Events("verification.completed").Count,
                    "the late second watcher must not rerun verification.");
                Assert.AreEqual(repairsBefore, scenario.ReadLines("repair-invocations.txt").Length,
                    "the late second watcher must not invoke the repair command again.");
                Thread.Sleep(50);
            }

            CollectionAssert.AreEqual(stateBeforeSecond, File.ReadAllBytes(scenario.StatePath),
                "the late second watcher must not rewrite state.json.");
            CollectionAssert.AreEqual(markerBefore, scenario.ReadMarker(),
                "the late second watcher must not run verification steps.");
            using (JsonDocument state = JsonDocument.Parse(File.ReadAllBytes(scenario.StatePath)))
            {
                JsonElement episode = state.RootElement.GetProperty("episode");
                Assert.AreEqual("repair-exhausted", episode.GetProperty("status").GetString());
                Assert.AreEqual(1, episode.GetProperty("attemptsUsed").GetInt32());
            }

            secondCancel.Cancel();
            Assert.IsTrue(await CompletesWithin(second, TimeSpan.FromSeconds(20)),
                "the second watcher did not stop after cancellation.");
            Assert.AreEqual(0, await second);
        }
        finally
        {
            releaseSecond.Set();
            firstCancel.Cancel();
            secondCancel.Cancel();
            await BestEffortStop(first);
            if (second is not null)
            {
                await BestEffortStop(second);
            }
        }
    }

    [TestMethod]
    public void SecondWatcherOnSameStateDirectoryExitsAndFirstKeepsRunning()
    {
        using var scenario = new WatcherRepairScenario("state-lock", repairAction: "fix");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        byte[] stateBefore = File.ReadAllBytes(scenario.StatePath);
        byte[] journalBefore = WatcherRepairScenario.ReadBytesShared(scenario.JournalPath);

        using (SecondaryWatcherProcess second = scenario.StartSecondaryWatcher())
        {
            Assert.IsTrue(second.WaitForExit(TimeSpan.FromSeconds(15)),
                "the second watcher on the same stateDirectory must exit.");
            Assert.AreEqual(2, second.ExitCode, "the second watcher must exit with code 2.");
            StringAssert.Contains(second.StandardError, "WATCHER ALREADY RUNNING");
        }

        CollectionAssert.AreEqual(stateBefore, File.ReadAllBytes(scenario.StatePath),
            "the second watcher must not change state.json.");
        CollectionAssert.AreEqual(journalBefore, WatcherRepairScenario.ReadBytesShared(scenario.JournalPath),
            "the second watcher must not append to the journal.");
        scenario.AssertStillRunning();

        scenario.WriteSample("class Sample { public int Value = 71; }");
        JsonElement closed = scenario.WaitForClosed(1);
        Assert.AreEqual("succeeded", closed.GetProperty("outcome").GetString());
        scenario.WaitForOutput(stdout: true, "VERIFICATION PASSED");
        Assert.IsTrue(WatcherRepairScenario.ReadBytesShared(scenario.JournalPath).Length > journalBefore.Length,
            "the first watcher must keep appending to its journal.");
        scenario.AssertStillRunning();

        scenario.StopWatcher();
        scenario.ResetOutput();
        int startedBefore = scenario.Events("watcher.started").Count;
        scenario.StartWatcher();
        scenario.WaitForEventCount("watcher.started", startedBefore + 1);
        scenario.AssertStillRunning();
    }

    [TestMethod]
    public void InterruptedVerificationResumesWithoutSpendingAttempt()
    {
        using var scenario = new WatcherRepairScenario("state-verifying", repairAction: "fix");
        string fingerprint = scenario.ComputeFingerprint();
        scenario.SeedState(EpisodeStatus.Verifying, fingerprint, 0, "seed00000004");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        JsonElement closed = scenario.WaitForClosed(1);

        Assert.AreEqual("succeeded", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(1, closed.GetProperty("attemptsUsed").GetInt32());
        Assert.AreEqual("seed00000004", closed.GetProperty("episodeId").GetString());
        Assert.AreEqual(0, scenario.Events("episode.opened").Count,
            "a resumed verifying episode must not be opened again.");
        List<JsonElement> completed = scenario.Events("verification.completed");
        Assert.AreEqual(2, completed.Count);
        Assert.AreEqual("initial", completed[0].GetProperty("check").GetString());
        Assert.IsFalse(completed[0].GetProperty("passed").GetBoolean());
        Assert.AreEqual("after-repair", completed[1].GetProperty("check").GetString());
        Assert.IsTrue(completed[1].GetProperty("passed").GetBoolean());
        Assert.AreEqual(1, scenario.Events("repair.started").Count);
        StringAssert.Contains(scenario.Events("repair.started")[0].GetProperty("branch").GetString()!,
            "seed00000004");
        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length);

        using JsonDocument state = JsonDocument.Parse(File.ReadAllBytes(scenario.StatePath));
        JsonElement episode = state.RootElement.GetProperty("episode");
        Assert.AreEqual("seed00000004", episode.GetProperty("id").GetString());
        Assert.AreEqual("succeeded", episode.GetProperty("status").GetString());
        Assert.AreEqual(1, episode.GetProperty("attemptsUsed").GetInt32());
        Assert.IsFalse(string.IsNullOrWhiteSpace(episode.GetProperty("repairBranch").GetString()));
        Assert.AreEqual(40, episode.GetProperty("repairCommit").GetString()!.Length);
    }

    [TestMethod]
    public void InterruptedRepairBecomesTerminalWithoutSecondInvocation()
    {
        using var scenario = new WatcherRepairScenario("state-repairing", repairAction: "fix");
        string fingerprint = scenario.ComputeFingerprint();
        string branch = "fix/auto-20261222-000000-seed00000005";
        string commit = new string('c', 40);
        scenario.SeedState(EpisodeStatus.Repairing, fingerprint, 1, "seed00000005", branch, commit);
        scenario.StartWatcher();
        scenario.WaitForStarted();
        JsonElement closed = scenario.WaitForClosed(1);

        Assert.AreEqual("repair-exhausted", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(1, closed.GetProperty("attemptsUsed").GetInt32());
        Assert.AreEqual("seed00000005", closed.GetProperty("episodeId").GetString());
        Assert.IsFalse(string.IsNullOrWhiteSpace(closed.GetProperty("message").GetString()));
        Assert.AreEqual(0, scenario.Events("repair.started").Count);
        Assert.AreEqual(0, scenario.Events("repair.finished").Count);
        Assert.AreEqual(0, scenario.Events("verification.completed").Count);
        Assert.AreEqual(0, scenario.ReadLines("repair-invocations.txt").Length,
            "a seeded repairing episode must not call the repair command again.");
        Assert.AreEqual(0, scenario.ReadMarker().Length);
        scenario.WaitForOutput(stdout: false, "REPAIR EXHAUSTED");
        Assert.AreEqual(1, CountLinesContaining(scenario.Snapshot(false), "REPAIR EXHAUSTED"));

        using (JsonDocument state = JsonDocument.Parse(File.ReadAllBytes(scenario.StatePath)))
        {
            JsonElement episode = state.RootElement.GetProperty("episode");
            Assert.AreEqual("repair-exhausted", episode.GetProperty("status").GetString());
            Assert.AreEqual(1, episode.GetProperty("attemptsUsed").GetInt32());
            Assert.AreEqual(branch, episode.GetProperty("repairBranch").GetString());
            Assert.AreEqual(commit, episode.GetProperty("repairCommit").GetString());
        }

        Thread.Sleep(1100);
        Assert.AreEqual(1, scenario.Events("episode.closed").Count);
        Assert.AreEqual(1, CountLinesContaining(scenario.Snapshot(false), "REPAIR EXHAUSTED"));
        scenario.AssertStillRunning();
    }

    [TestMethod]
    public void TerminalStartupDoesNotRepeatClosedEvent()
    {
        using var scenario = new WatcherRepairScenario("state-terminal-noclosed", repairAction: "fix");
        string fingerprint = scenario.ComputeFingerprint();
        scenario.SeedState(EpisodeStatus.RepairExhausted, fingerprint, 1, "seed00000006",
            "fix/auto-20261222-000000-seed00000006", new string('d', 40));
        byte[] stateBefore = File.ReadAllBytes(scenario.StatePath);
        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WriteSampleBytes(File.ReadAllBytes(scenario.SamplePath));
        Thread.Sleep(1200);

        Assert.AreEqual(0, scenario.Events("episode.closed").Count, "no closed event may be replayed.");
        Assert.AreEqual(0, scenario.Events("episode.opened").Count);
        Assert.AreEqual(0, scenario.Events("verification.completed").Count);
        Assert.AreEqual("", scenario.Snapshot(stdout: false).Trim(),
            "a terminal startup must not print another stable-failure line.");
        CollectionAssert.AreEqual(stateBefore, File.ReadAllBytes(scenario.StatePath));
        Assert.AreEqual(0, scenario.ReadMarker().Length);
        Assert.AreEqual(0, scenario.ReadLines("repair-invocations.txt").Length);
        scenario.AssertStillRunning();
    }

    private static Dictionary<string, object?> CreateState(string root)
    {
        return new Dictionary<string, object?>
        {
            ["version"] = 1,
            ["root"] = Path.GetFullPath(root),
            ["lastFingerprint"] = FingerprintA,
            ["episode"] = new Dictionary<string, object?>
            {
                ["id"] = "abc123def456",
                ["fingerprint"] = FingerprintA,
                ["status"] = "succeeded",
                ["attemptsUsed"] = 0,
                ["repairBranch"] = null,
                ["repairCommit"] = null
            }
        };
    }

    private static int CountLinesContaining(string text, string value)
    {
        return text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Count(line => line.Contains(value, StringComparison.Ordinal));
    }

    private static async Task<bool> CompletesWithin(Task task, TimeSpan timeout)
    {
        return await Task.WhenAny(task, Task.Delay(timeout)) == task;
    }

    private static async Task BestEffortStop(Task task)
    {
        try
        {
            await task.WaitAsync(TimeSpan.FromSeconds(20));
        }
        catch (Exception)
        {
        }
    }

    private static T AssertThrows<T>(Action action, string message) where T : Exception
    {
        try
        {
            action();
        }
        catch (T exception)
        {
            return exception;
        }
        catch (Exception exception)
        {
            Assert.Fail($"{message} Unexpected exception {exception.GetType().Name}: {exception.Message}");
        }

        Assert.Fail($"{message} Expected {typeof(T).Name} but no exception was thrown.");
        throw new AssertFailedException("unreachable");
    }

    private sealed class TempStateTree : IDisposable
    {
        internal TempStateTree()
        {
            Root = Path.Combine(Path.GetTempPath(), "FloatingWatch-WatcherEpisodeStateTests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
        }

        internal string Root { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Root, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
