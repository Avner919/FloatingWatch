using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FloatingWatch.Tests;

[TestClass]
[DoNotParallelize]
public sealed class SingleInstanceTests
{
    private const string SidA = "S-1-5-21-1111111111-2222222222-3333333333-1001";
    private const string SidB = "S-1-5-21-1111111111-2222222222-3333333333-1002";
    private const string TestScopeVariable = "FLOATINGWATCH_TEST_INSTANCE_SCOPE";

    [TestMethod]
    public void BuildNameUsesLocalNamespaceAndExplicitSessionAndUserScope()
    {
        string name = SingleInstanceLock.BuildName(3, SidA);

        Assert.AreEqual(@"Local\FloatingWatch.Instance.3." + SidA, name);
        StringAssert.StartsWith(name, @"Local\");
        Assert.IsFalse(name.StartsWith(@"Global\", StringComparison.OrdinalIgnoreCase),
            "The lock must not be machine-global.");
        Assert.IsFalse(name.Contains("Global", StringComparison.OrdinalIgnoreCase),
            "The lock must not use the Global namespace.");
    }

    [TestMethod]
    public void BuildNameIsStableForSameScopeAndDiffersForSessionOrUser()
    {
        Assert.AreEqual(SingleInstanceLock.BuildName(3, SidA), SingleInstanceLock.BuildName(3, SidA),
            "The same session and user must produce the same lock name.");
        Assert.AreNotEqual(SingleInstanceLock.BuildName(3, SidA), SingleInstanceLock.BuildName(4, SidA),
            "A different Windows session must get a different lock name.");
        Assert.AreNotEqual(SingleInstanceLock.BuildName(3, SidA), SingleInstanceLock.BuildName(3, SidB),
            "A different user SID must get a different lock name.");
    }

    [TestMethod]
    public void BuildNameWithExplicitScopeDoesNotDependOnEnvironment()
    {
        string? original = Environment.GetEnvironmentVariable(TestScopeVariable);
        try
        {
            Environment.SetEnvironmentVariable(TestScopeVariable, "env-one");
            string first = SingleInstanceLock.BuildName(3, SidA);
            Environment.SetEnvironmentVariable(TestScopeVariable, "env-two");
            string second = SingleInstanceLock.BuildName(3, SidA);

            Assert.AreEqual(first, second, "The explicit name factory must not read the test-scope variable.");
            Assert.AreEqual(@"Local\FloatingWatch.Instance.3." + SidA, first);
            Assert.IsFalse(first.Contains("env-one", StringComparison.Ordinal));
            Assert.IsFalse(second.Contains("env-two", StringComparison.Ordinal));
        }
        finally
        {
            Environment.SetEnvironmentVariable(TestScopeVariable, original);
        }
    }

    [TestMethod]
    public void CurrentNameUsesCurrentSessionUserSidAndDebugTestScope()
    {
        string? original = Environment.GetEnvironmentVariable(TestScopeVariable);
        try
        {
            const string suffix = "unit-abc-123";
            Environment.SetEnvironmentVariable(TestScopeVariable, suffix);

            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            Assert.IsNotNull(identity.User, "The current Windows identity has no user SID.");
            int sessionId = Process.GetCurrentProcess().SessionId;
            string expectedBase = SingleInstanceLock.BuildName(sessionId, identity.User.Value);

            StringAssert.Contains(SingleInstanceLock.CurrentName(), sessionId.ToString());
            StringAssert.Contains(SingleInstanceLock.CurrentName(), identity.User.Value);
            StringAssert.StartsWith(SingleInstanceLock.CurrentName(), @"Local\");
#if DEBUG
            Assert.AreEqual(expectedBase + "." + suffix, SingleInstanceLock.CurrentName(),
                "A Debug build must apply the test-scope suffix from the environment.");
#else
            Assert.AreEqual(expectedBase, SingleInstanceLock.CurrentName(),
                "A Release build must ignore the test-scope variable.");
#endif
        }
        finally
        {
            Environment.SetEnvironmentVariable(TestScopeVariable, original);
        }
    }

    [TestMethod]
    public void UnsafeOrOversizedDebugTestScopeIsIgnored()
    {
        string? original = Environment.GetEnvironmentVariable(TestScopeVariable);
        try
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            Assert.IsNotNull(identity.User, "The current Windows identity has no user SID.");
            string expectedBase = SingleInstanceLock.BuildName(Process.GetCurrentProcess().SessionId,
                identity.User.Value);

            string[] invalid = ["has space", "bad\\name", "bad/name", "semi;colon", "dot.name",
                new string('a', 65), "x" + new string('b', 64)];
            foreach (string value in invalid)
            {
                Environment.SetEnvironmentVariable(TestScopeVariable, value);
#if DEBUG
                Assert.AreEqual(expectedBase, SingleInstanceLock.CurrentName(),
                    $"An invalid Debug test scope '{value}' must be ignored.");
#else
                Assert.AreEqual(expectedBase, SingleInstanceLock.CurrentName());
#endif
            }

            Environment.SetEnvironmentVariable(TestScopeVariable, null);
            Assert.AreEqual(expectedBase, SingleInstanceLock.CurrentName());
#if DEBUG
            string longestValid = new('a', 64);
            Environment.SetEnvironmentVariable(TestScopeVariable, longestValid);
            Assert.AreEqual(expectedBase + "." + longestValid, SingleInstanceLock.CurrentName(),
                "A 64-character alphanumeric scope is valid.");
#endif
        }
        finally
        {
            Environment.SetEnvironmentVariable(TestScopeVariable, original);
        }
    }

    [TestMethod]
    public void TryAcquireRejectsSecondOwnerUntilDisposedAndAllowsReacquire()
    {
        string name = SingleInstanceLock.BuildName(3,
            "test-primitive-" + Guid.NewGuid().ToString("N"));

        Assert.IsTrue(SingleInstanceLock.TryAcquire(name, out SingleInstanceLock? first));
        Assert.IsNotNull(first);
        try
        {
            Assert.IsFalse(SingleInstanceLock.TryAcquire(name, out SingleInstanceLock? second),
                "A second acquisition while the first holds the name must fail.");
            Assert.IsNull(second);

            Assert.IsFalse(SingleInstanceLock.TryAcquire(name, out _),
                "A failed acquisition must not release the first owner's handle.");
        }
        finally
        {
            first!.Dispose();
        }

        Assert.IsTrue(SingleInstanceLock.TryAcquire(name, out SingleInstanceLock? third));
        Assert.IsNotNull(third);
        third!.Dispose();
        third.Dispose();
        Assert.IsTrue(SingleInstanceLock.TryAcquire(name, out SingleInstanceLock? fourth),
            "Dispose must be idempotent and release the name for the next launch.");
        fourth!.Dispose();
    }

    [TestMethod]
    public void DistinctSessionOrUserNamesAreIndependent()
    {
        string lockA = SingleInstanceLock.BuildName(3, SidA + "-" + Guid.NewGuid().ToString("N"));
        string lockB = SingleInstanceLock.BuildName(3, SidB + "-" + Guid.NewGuid().ToString("N"));

        Assert.IsTrue(SingleInstanceLock.TryAcquire(lockA, out SingleInstanceLock? first));
        try
        {
            Assert.IsTrue(SingleInstanceLock.TryAcquire(lockB, out SingleInstanceLock? second),
                "Another user scope must not be blocked by the first lock.");
            second!.Dispose();
        }
        finally
        {
            first!.Dispose();
        }
    }

    [TestMethod]
    public void LockPrimitiveDoesNotCreateFilesOrSettings()
    {
        string root = Path.Combine(Path.GetTempPath(), "FloatingWatch-SingleInstanceTests",
            "unit-" + Guid.NewGuid().ToString("N"));
        string? originalAppData = Environment.GetEnvironmentVariable("APPDATA");
        Directory.CreateDirectory(root);
        try
        {
            Environment.SetEnvironmentVariable("APPDATA", root);
            string name = SingleInstanceLock.BuildName(4, "test-files-" + Guid.NewGuid().ToString("N"));
            Assert.IsTrue(SingleInstanceLock.TryAcquire(name, out SingleInstanceLock? held));
            Assert.IsNotNull(held);
            held!.Dispose();

            Assert.AreEqual(0, Directory.GetFileSystemEntries(root).Length,
                "The named mutex must not create settings or any other files.");
            Assert.IsFalse(Directory.Exists(Path.Combine(root, "WinWatch")));
        }
        finally
        {
            Environment.SetEnvironmentVariable("APPDATA", originalAppData);
            try
            {
                Directory.Delete(root, recursive: true);
            }
            catch (IOException)
            {
                // A failed cleanup must not hide the test result.
            }
            catch (UnauthorizedAccessException)
            {
                // A failed cleanup must not hide the test result.
            }
        }
    }
}
