using System;
using System.IO;
using System.Text;
using FloatingWatch.Watcher;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FloatingWatch.Tests;

[TestClass]
public sealed class WatcherChangeDetectionTests
{
    private static readonly string[] DefaultExcludes =
        ["bin", "obj", ".git", ".artifacts", "artifacts", ".vs"];

    [TestMethod]
    public void WatchFilterAcceptsOnlyConfiguredSourcePaths()
    {
        using var tree = new TemporaryTree();
        string root = tree.Root;
        string program = tree.Write("src/Program.cs", "class Program {}");
        string nested = tree.Write("src/Nested/Helper.cs", "class Helper {}");
        string test = tree.Write("tests/WatcherTests.cs", "class WatcherTests {}");
        string solution = tree.Write("FloatingWatch.slnx", "<Solution />");
        string globalJson = tree.Write("global.json", "{}");
        string bin = tree.Write("src/bin/Debug/FloatingWatch.Watcher.dll", "noise");
        string obj = tree.Write("src/obj/Debug/generated.cs", "noise");
        string git = tree.Write(".git/objects/ab/cdef", "noise");
        string artifacts = tree.Write("artifacts/watcher/journal.jsonl", "{}");
        string dotArtifacts = tree.Write(".artifacts/output.txt", "noise");
        string vs = tree.Write(".vs/config.txt", "noise");
        string stateDirectory = Path.Combine(root, "src", "state");
        string stateFile = tree.Write("src/state/last.json", "{}");
        string journalInSource = tree.Write("src/journal.jsonl", "{}");
        string stateInSource = tree.Write("src/state.json", "{}");
        string lockInSource = tree.Write("src/watcher.lock", "lock");
        string outsideWatch = tree.Write("outside/Other.cs", "class Other {}");
        string rootFile = tree.Write("README.md", "docs");

        string[] watch =
        [
            Path.Combine(root, "src"), Path.Combine(root, "tests"),
            Path.Combine(root, "FloatingWatch.slnx"), Path.Combine(root, "global.json")
        ];
        var filter = new WatchedPathFilter(root, watch, DefaultExcludes, stateDirectory);

        Assert.IsTrue(filter.IsWatched(program), "src/Program.cs must be watched.");
        Assert.IsTrue(filter.IsWatched(nested), "nested src files must be watched.");
        Assert.IsTrue(filter.IsWatched(test), "tests files must be watched.");
        Assert.IsTrue(filter.IsWatched(solution), "the root FloatingWatch.slnx must be watched.");
        Assert.IsTrue(filter.IsWatched(globalJson), "the root global.json must be watched.");

        Assert.IsFalse(filter.IsWatched(bin), "bin must be excluded.");
        Assert.IsFalse(filter.IsWatched(obj), "obj must be excluded.");
        Assert.IsFalse(filter.IsWatched(git), ".git must be excluded.");
        Assert.IsFalse(filter.IsWatched(artifacts), "artifacts/watcher must be excluded.");
        Assert.IsFalse(filter.IsWatched(dotArtifacts), ".artifacts must be excluded.");
        Assert.IsFalse(filter.IsWatched(vs), ".vs must be excluded.");
        Assert.IsFalse(filter.IsWatched(stateFile), "the state directory must be excluded inside src.");
        Assert.IsFalse(filter.IsWatched(journalInSource), "journal.jsonl must be excluded inside src.");
        Assert.IsFalse(filter.IsWatched(stateInSource), "state.json must be excluded inside src.");
        Assert.IsFalse(filter.IsWatched(lockInSource), "the lock file must be excluded inside src.");
        Assert.IsFalse(filter.IsWatched(outsideWatch), "files outside watch entries must be rejected.");
        Assert.IsFalse(filter.IsWatched(rootFile), "root files outside watch entries must be rejected.");
        Assert.IsFalse(filter.IsWatched(Path.Combine(Path.GetDirectoryName(root)!, "escape.cs")),
            "files outside the root must be rejected.");
    }

    [TestMethod]
    public void SnapshotFingerprintTracksOnlyWatchedContent()
    {
        using var tree = new TemporaryTree();
        string root = tree.Root;
        string sample = tree.Write("src/Sample.cs", "class Sample { int Value = 0; }");
        string test = tree.Write("tests/SampleTests.cs", "class SampleTests {}");
        string[] watch =
        [
            Path.Combine(root, "src"), Path.Combine(root, "tests"),
            Path.Combine(root, "FloatingWatch.slnx"), Path.Combine(root, "global.json")
        ];
        string stateDirectory = Path.Combine(root, "src", "state");
        Directory.CreateDirectory(stateDirectory);
        var filter = new WatchedPathFilter(root, watch, DefaultExcludes, stateDirectory);
        var fingerprint = new SnapshotFingerprint(root, watch, filter);

        SnapshotFingerprintResult initialResult = fingerprint.Compute();
        Assert.IsTrue(initialResult.IsComplete);
        string initial = initialResult.Fingerprint!;
        SnapshotFingerprintResult same = fingerprint.Compute();
        Assert.IsTrue(same.IsComplete);
        Assert.AreEqual(initial, same.Fingerprint, "the same content must produce the same fingerprint.");

        tree.Write("src/Sample.cs", "class Sample { int Value = 0; }");
        Assert.AreEqual(initial, fingerprint.Compute().Fingerprint,
            "rewriting the same bytes must not change the fingerprint.");

        tree.Write("src/bin/Debug/output.dll", "noise");
        tree.Write("src/obj/output.tmp", "noise");
        tree.Write("src/state/state.json", "{}");
        tree.Write("src/journal.jsonl", "{}");
        tree.Write("src/state.json", "{}");
        tree.Write("tests/SampleTests.cs", "class SampleTests {}");
        Assert.AreEqual(initial, fingerprint.Compute().Fingerprint,
            "excluded files must not change the fingerprint.");

        tree.Write("src/Sample.cs", "class Sample { int Value = 1; }");
        SnapshotFingerprintResult changedResult = fingerprint.Compute();
        Assert.IsTrue(changedResult.IsComplete);
        string changed = changedResult.Fingerprint!;
        Assert.AreNotEqual(initial, changed, "changed watched content must change the fingerprint.");
        Assert.AreEqual(changed, fingerprint.Compute().Fingerprint, "the new content must hash deterministically.");

        File.Delete(test);
        SnapshotFingerprintResult deleteResult = fingerprint.Compute();
        Assert.IsTrue(deleteResult.IsComplete);
        string afterDelete = deleteResult.Fingerprint!;
        Assert.AreNotEqual(changed, afterDelete, "deleting a watched file must change the fingerprint.");

        tree.Write("src/obj/another.tmp", "noise");
        tree.Write("notes.txt", "not watched");
        Assert.AreEqual(afterDelete, fingerprint.Compute().Fingerprint,
            "noise writes must not change the fingerprint.");
    }

    [TestMethod]
    public void SnapshotFingerprintIsIncompleteWhenWatchedFileCannotBeRead()
    {
        using var tree = new TemporaryTree();
        string root = tree.Root;
        string sample = tree.Write("src/Sample.cs", "class Sample { int Value = 0; }");
        string[] watch = [Path.Combine(root, "src")];
        string stateDirectory = Path.Combine(root, "state");
        Directory.CreateDirectory(stateDirectory);
        var filter = new WatchedPathFilter(root, watch, DefaultExcludes, stateDirectory);
        var fingerprint = new SnapshotFingerprint(root, watch, filter);
        SnapshotFingerprintResult initialResult = fingerprint.Compute();
        Assert.IsTrue(initialResult.IsComplete, "the baseline snapshot must be complete.");
        string initial = initialResult.Fingerprint!;
        byte[] content = File.ReadAllBytes(sample);

        using (var held = new FileStream(sample, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            SnapshotFingerprintResult unreadable = fingerprint.Compute();
            Assert.IsFalse(unreadable.IsComplete, "a sharing violation must mark the snapshot incomplete.");
            Assert.IsNull(unreadable.Fingerprint, "an incomplete snapshot must not expose a fingerprint.");
            held.Write(content, 0, content.Length);
            held.Flush();
            SnapshotFingerprintResult stillUnreadable = fingerprint.Compute();
            Assert.IsFalse(stillUnreadable.IsComplete,
                "a partially readable watched file must not produce a fingerprint.");
            Assert.IsNull(stillUnreadable.Fingerprint);
        }

        SnapshotFingerprintResult restored = fingerprint.Compute();
        Assert.IsTrue(restored.IsComplete);
        Assert.AreEqual(initial, restored.Fingerprint,
            "after the file is released the same content must compare equal.");
        tree.Write("src/Sample.cs", "class Sample { int Value = 1; }");
        SnapshotFingerprintResult changed = fingerprint.Compute();
        Assert.IsTrue(changed.IsComplete);
        Assert.AreNotEqual(initial, changed.Fingerprint,
            "a real content change after recovery must change the fingerprint.");
    }

    [TestMethod]
    public void RepairCoordinatorRefusesIncompleteSnapshotWithoutRunningCommand()
    {
        using var scenario = new WatcherRepairScenario("repair-incomplete-snapshot", repairAction: "fix");
        WatcherConfiguration configuration = WatcherConfiguration.LoadAsync(
            Path.Combine(scenario.Root, "watcher.json")).GetAwaiter().GetResult();
        string fingerprint = scenario.ComputeFingerprint();
        var coordinator = new RepairCoordinator(configuration, TimeProvider.System);
        const string episodeId = "ep0000000001";

        using var held = new FileStream(scenario.SamplePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        RepairResult result = coordinator.RepairAsync(episodeId, fingerprint, "test", [], "fix/auto-20261222-000000-" + episodeId,
            System.Threading.CancellationToken.None).GetAwaiter().GetResult();

        Assert.AreEqual(RepairOutcome.Failed, result.Outcome,
            "an incomplete snapshot must not be treated as equality or as a change.");
        StringAssert.Contains(result.Message ?? "", "snapshot",
            "the failure must say that the watched snapshot could not be computed.");
        Assert.AreEqual(0, scenario.ReadLines("repair-invocations.txt").Length,
            "the repair command must not run on incomplete data.");
        Assert.IsFalse(Directory.Exists(coordinator.GetWorktreePath(episodeId)),
            "no repair worktree may be created for an incomplete snapshot.");
    }

    [TestMethod]
    public void DebouncerOpensOneWindowForABurst()
    {
        var debouncer = new Debouncer(TimeSpan.FromMilliseconds(500));
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        Assert.IsFalse(debouncer.HasPending);
        Assert.IsFalse(debouncer.TryComplete(start), "an empty debouncer has nothing to complete.");

        debouncer.RecordEvent(start);
        debouncer.RecordEvent(start.AddMilliseconds(200));
        debouncer.RecordEvent(start.AddMilliseconds(350));

        Assert.IsTrue(debouncer.HasPending);
        Assert.IsFalse(debouncer.IsQuietElapsed(start.AddMilliseconds(800)),
            "the window restarts after the last event of the burst.");
        Assert.AreEqual(TimeSpan.FromMilliseconds(50), debouncer.RemainingUntilQuiet(start.AddMilliseconds(800)));
        Assert.IsFalse(debouncer.TryComplete(start.AddMilliseconds(800)));

        Assert.IsTrue(debouncer.IsQuietElapsed(start.AddMilliseconds(850)));
        Assert.IsTrue(debouncer.TryComplete(start.AddMilliseconds(850)));
        Assert.IsFalse(debouncer.HasPending, "a burst completes exactly one window.");
        Assert.IsFalse(debouncer.TryComplete(start.AddMilliseconds(900)),
            "the same burst must not complete a second window.");

        debouncer.RecordEvent(start.AddMilliseconds(1000));
        Assert.IsFalse(debouncer.TryComplete(start.AddMilliseconds(1200)));
        Assert.IsTrue(debouncer.TryComplete(start.AddMilliseconds(1500)));
    }

    private sealed class TemporaryTree : IDisposable
    {
        internal TemporaryTree()
        {
            Root = Path.Combine(Path.GetTempPath(), "FloatingWatch-WatcherChangeDetectionTests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
        }

        internal string Root { get; }

        internal string Write(string relativePath, string content)
        {
            string fullPath = Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllText(fullPath, content, new UTF8Encoding(false));
            return fullPath;
        }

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
