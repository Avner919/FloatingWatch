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

        string initial = fingerprint.Compute();
        Assert.AreEqual(initial, fingerprint.Compute(), "the same content must produce the same fingerprint.");

        tree.Write("src/Sample.cs", "class Sample { int Value = 0; }");
        Assert.AreEqual(initial, fingerprint.Compute(), "rewriting the same bytes must not change the fingerprint.");

        tree.Write("src/bin/Debug/output.dll", "noise");
        tree.Write("src/obj/output.tmp", "noise");
        tree.Write("src/state/state.json", "{}");
        tree.Write("src/journal.jsonl", "{}");
        tree.Write("src/state.json", "{}");
        tree.Write("tests/SampleTests.cs", "class SampleTests {}");
        Assert.AreEqual(initial, fingerprint.Compute(), "excluded files must not change the fingerprint.");

        tree.Write("src/Sample.cs", "class Sample { int Value = 1; }");
        string changed = fingerprint.Compute();
        Assert.AreNotEqual(initial, changed, "changed watched content must change the fingerprint.");
        Assert.AreEqual(changed, fingerprint.Compute(), "the new content must hash deterministically.");

        File.Delete(test);
        string afterDelete = fingerprint.Compute();
        Assert.AreNotEqual(changed, afterDelete, "deleting a watched file must change the fingerprint.");

        tree.Write("src/obj/another.tmp", "noise");
        tree.Write("notes.txt", "not watched");
        Assert.AreEqual(afterDelete, fingerprint.Compute(), "noise writes must not change the fingerprint.");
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
