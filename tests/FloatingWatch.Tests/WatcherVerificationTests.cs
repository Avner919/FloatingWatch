using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using FloatingWatch.Watcher;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FloatingWatch.Tests;

[TestClass]
[DoNotParallelize]
public sealed class WatcherVerificationTests
{
    [TestMethod]
    public void PositiveMSTestSummaryIsSuccess()
    {
        using var scenario = new WatcherRepairScenario("verify-positive");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WriteSample("class Sample { public int Value = 7; /* fixed */ }");
        JsonElement closed = scenario.WaitForClosed(1);

        Assert.AreEqual("succeeded", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(0, closed.GetProperty("attemptsUsed").GetInt32());
        List<JsonElement> completed = scenario.Events("verification.completed");
        Assert.AreEqual(1, completed.Count);
        Assert.IsTrue(completed[0].GetProperty("passed").GetBoolean());
        Assert.AreEqual(JsonValueKind.Null, completed[0].GetProperty("failedStep").ValueKind);
        Assert.AreEqual(JsonValueKind.Null, completed[0].GetProperty("failureKind").ValueKind);
        CollectionAssert.AreEqual(new[] { "restore", "build", "test" }, scenario.ReadMarker());
        Assert.AreEqual(0, scenario.Events("repair.started").Count);
    }

    [TestMethod]
    public void ZeroDiscoveredTestsFailAsNoTestsAndUseSingleAttempt()
    {
        using var scenario = new WatcherRepairScenario("verify-zero-tests", repairAction: "fix");
        string marker = Path.Combine(scenario.Root, "marker.txt");
        scenario.ReplaceStub("test",
            "@echo off",
            $"echo test>>\"{marker}\"",
            "echo Test run summary: Passed!",
            "echo   total: 0",
            "echo   failed: 0",
            "echo   succeeded: 0",
            "echo   skipped: 0",
            "echo   duration: 1ms",
            "exit /b 0");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WriteSample("class Sample { public int Value = 42; }");
        JsonElement closed = scenario.WaitForClosed(1);

        Assert.AreEqual("repair-exhausted", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(1, closed.GetProperty("attemptsUsed").GetInt32());
        List<JsonElement> completed = scenario.Events("verification.completed");
        Assert.AreEqual(2, completed.Count);
        foreach (JsonElement eventEntry in completed)
        {
            Assert.IsFalse(eventEntry.GetProperty("passed").GetBoolean());
            Assert.AreEqual("test", eventEntry.GetProperty("failedStep").GetString());
            Assert.AreEqual("no-tests", eventEntry.GetProperty("failureKind").GetString());
        }

        Assert.AreEqual("initial", completed[0].GetProperty("check").GetString());
        Assert.AreEqual("after-repair", completed[1].GetProperty("check").GetString());
        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length,
            "zero discovered tests must use the same single repair attempt.");
        CollectionAssert.AreEqual(
            new[] { "restore", "build", "test", "restore", "build", "test" }, scenario.ReadMarker());
    }

    [TestMethod]
    public void MissingTestSummaryIsFailure()
    {
        using var scenario = new WatcherRepairScenario("verify-missing-summary", repairEnabled: false);
        string marker = Path.Combine(scenario.Root, "marker.txt");
        scenario.ReplaceStub("test",
            "@echo off",
            $"echo test>>\"{marker}\"",
            "echo tests looked fine but printed no summary",
            "exit /b 0");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WriteSample("class Sample { public int Value = 42; }");
        JsonElement closed = scenario.WaitForClosed(1);

        Assert.AreEqual("verification-failed", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(0, closed.GetProperty("attemptsUsed").GetInt32());
        List<JsonElement> completed = scenario.Events("verification.completed");
        Assert.AreEqual(1, completed.Count);
        Assert.IsFalse(completed[0].GetProperty("passed").GetBoolean());
        Assert.AreEqual("test", completed[0].GetProperty("failedStep").GetString());
        Assert.AreEqual("missing-summary", completed[0].GetProperty("failureKind").GetString());
        Assert.AreEqual(0, scenario.ReadLines("repair-invocations.txt").Length);
    }

    [TestMethod]
    public void BuildFailureIsNamedAndSkipsTest()
    {
        using var scenario = new WatcherRepairScenario("verify-build-failure", repairEnabled: false);
        string marker = Path.Combine(scenario.Root, "marker.txt");
        scenario.ReplaceStub("build",
            "@echo off",
            $"echo build>>\"{marker}\"",
            "echo build failed on purpose",
            "exit /b 3");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WriteSample("class Sample { public int Value = 42; }");
        JsonElement closed = scenario.WaitForClosed(1);

        Assert.AreEqual("verification-failed", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(0, closed.GetProperty("attemptsUsed").GetInt32());
        List<JsonElement> completed = scenario.Events("verification.completed");
        Assert.AreEqual(1, completed.Count);
        Assert.IsFalse(completed[0].GetProperty("passed").GetBoolean());
        Assert.AreEqual("build", completed[0].GetProperty("failedStep").GetString());
        Assert.AreEqual("exit-code", completed[0].GetProperty("failureKind").GetString());
        JsonElement steps = completed[0].GetProperty("steps");
        Assert.AreEqual(2, steps.GetArrayLength());
        Assert.AreEqual("restore", steps[0].GetProperty("kind").GetString());
        Assert.AreEqual("build", steps[1].GetProperty("kind").GetString());
        Assert.AreEqual(3, steps[1].GetProperty("exitCode").GetInt32());
        CollectionAssert.AreEqual(new[] { "restore", "build" }, scenario.ReadMarker(),
            "the test step must not run after the build failed.");
    }

    [TestMethod]
    public void TestFailureCarriesExitCodeAndFailureKind()
    {
        using var scenario = new WatcherRepairScenario("verify-test-failure", repairEnabled: false);
        string marker = Path.Combine(scenario.Root, "marker.txt");
        scenario.ReplaceStub("test",
            "@echo off",
            $"echo test>>\"{marker}\"",
            "echo Test run summary: Failed!",
            "echo   total: 1",
            "echo   failed: 1",
            "echo   succeeded: 0",
            "echo   skipped: 0",
            "echo   duration: 1ms",
            "exit /b 1");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WriteSample("class Sample { public int Value = 42; }");
        JsonElement closed = scenario.WaitForClosed(1);

        Assert.AreEqual("verification-failed", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(0, closed.GetProperty("attemptsUsed").GetInt32());
        JsonElement completed = scenario.Events("verification.completed")[0];
        Assert.IsFalse(completed.GetProperty("passed").GetBoolean());
        Assert.AreEqual("test", completed.GetProperty("failedStep").GetString());
        Assert.AreEqual("exit-code", completed.GetProperty("failureKind").GetString());
        JsonElement testStep = completed.GetProperty("steps")[2];
        Assert.AreEqual("test", testStep.GetProperty("kind").GetString());
        Assert.AreEqual(1, testStep.GetProperty("exitCode").GetInt32());
        Assert.IsFalse(testStep.GetProperty("timedOut").GetBoolean());
    }

    [TestMethod]
    public void VerificationTimeoutKillsProcessTree()
    {
        using var scenario = new WatcherRepairScenario("verify-timeout", repairEnabled: false,
            stepTimeoutSeconds: 2);
        string marker = Path.Combine(scenario.Root, "marker.txt");
        string tickerScript = Path.Combine(scenario.Root, "stubs", "ticker.ps1");
        scenario.ReplaceStub("test",
            "@echo off",
            $"echo test>>\"{marker}\"",
            $"start \"\" powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{tickerScript}\"",
            ":hang",
            "ping -n 30 127.0.0.1 >nul",
            "goto hang");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        var stopwatch = Stopwatch.StartNew();
        scenario.WriteSample("class Sample { public int Value = 42; }");
        JsonElement closed = scenario.WaitForClosed(1);
        stopwatch.Stop();

        Assert.IsTrue(stopwatch.Elapsed < TimeSpan.FromSeconds(20),
            $"the watcher must not hang after a verification timeout (took {stopwatch.Elapsed}).");
        Assert.AreEqual("verification-failed", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(0, closed.GetProperty("attemptsUsed").GetInt32());
        JsonElement completed = scenario.Events("verification.completed")[0];
        Assert.IsFalse(completed.GetProperty("passed").GetBoolean());
        Assert.AreEqual("test", completed.GetProperty("failedStep").GetString());
        Assert.AreEqual("timeout", completed.GetProperty("failureKind").GetString());
        JsonElement testStep = completed.GetProperty("steps")[2];
        Assert.IsTrue(testStep.GetProperty("timedOut").GetBoolean());
        Assert.AreEqual(0, scenario.ReadLines("repair-invocations.txt").Length);

        string tickerPath = Path.Combine(scenario.Root, "ticker.txt");
        scenario.WaitFor(() => File.Exists(tickerPath) && new FileInfo(tickerPath).Length > 0,
            TimeSpan.FromSeconds(5), "the verification child ticker must have written before the timeout.");
        Thread.Sleep(500);
        long tickerLength = new FileInfo(tickerPath).Length;
        Thread.Sleep(2500);
        Assert.AreEqual(tickerLength, new FileInfo(tickerPath).Length,
            "the ticker child process must stop after the verification timeout kills the process tree.");
        scenario.AssertStillRunning();
    }

    [TestMethod]
    public void JournalAndFailureReportTruncateOutputTail()
    {
        using var scenario = new WatcherRepairScenario("verify-truncate", repairAction: "none");
        string marker = Path.Combine(scenario.Root, "marker.txt");
        string bigScript = scenario.WriteFile("stubs/big-output.ps1",
            "$line = 'x' * 70000\n" +
            "Write-Output $line\n" +
            "Write-Output 'TAIL-MARKER-END'\n" +
            "exit 1\n");
        scenario.ReplaceStub("test",
            "@echo off",
            $"echo test>>\"{marker}\"",
            $"powershell.exe -NoProfile -ExecutionPolicy Bypass -File \"{bigScript}\"",
            "exit /b 1");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WriteSample("class Sample { public int Value = 42; }");
        JsonElement closed = scenario.WaitForClosed(1);

        Assert.AreEqual("repair-exhausted", closed.GetProperty("outcome").GetString());
        List<JsonElement> completed = scenario.Events("verification.completed");
        Assert.AreEqual(2, completed.Count);
        foreach (JsonElement eventEntry in completed)
        {
            JsonElement step = eventEntry.GetProperty("steps")[2];
            Assert.AreEqual("test", step.GetProperty("kind").GetString());
            Assert.AreEqual("exit-code", eventEntry.GetProperty("failureKind").GetString());
            AssertUtf8Tail(step, "outputTail", 8192);
            AssertUtf8Tail(step, "stdoutTail", 8192);
            AssertUtf8Tail(step, "stderrTail", 8192);
            StringAssert.Contains(step.GetProperty("outputTail").GetString()!, "TAIL-MARKER-END");
            StringAssert.Contains(step.GetProperty("stdoutTail").GetString()!, "TAIL-MARKER-END");
        }

        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length);
        string reportPath = scenario.ReadText("repair-env-report.txt").Trim();
        Assert.IsTrue(File.Exists(reportPath), $"the failure report must exist: {reportPath}");
        long reportLength = new FileInfo(reportPath).Length;
        Assert.IsTrue(reportLength <= 65536, $"the failure report must be at most 65536 bytes, got {reportLength}.");
        string report = File.ReadAllText(reportPath);
        StringAssert.Contains(report, "failedStep: test");
        StringAssert.Contains(report, "TAIL-MARKER-END");
        string strict = new UTF8Encoding(false, true).GetString(File.ReadAllBytes(reportPath));
        Assert.IsFalse(strict.Contains('\uFFFD'), "the report must be valid UTF-8 without replacement characters.");
        byte[] reportBytes = File.ReadAllBytes(reportPath);
        Assert.IsFalse(reportBytes.Length >= 3 && reportBytes[0] == 0xEF && reportBytes[1] == 0xBB &&
                       reportBytes[2] == 0xBF, "the failure report must be UTF-8 without BOM.");
    }

    [TestMethod]
    public void LongOutputWithoutNewlinesIsBoundedInBytesAndBothStreamsDrain()
    {
        using var scenario = new WatcherRepairScenario("verify-long-line", repairAction: "none");
        string marker = Path.Combine(scenario.Root, "marker.txt");
        string longScript = scenario.WriteFile("stubs/long-output.ps1",
            "$outText = ('x' * 1048576) + (([string][char]0x20AC) * 30000) + 'STDOUT-END'\n" +
            "$outBytes = [System.Text.Encoding]::UTF8.GetBytes($outText)\n" +
            "$outStream = [Console]::OpenStandardOutput()\n" +
            "$outStream.Write($outBytes, 0, $outBytes.Length)\n" +
            "$outStream.Flush()\n" +
            "$errText = ('y' * 1048576) + (([string][char]0x0416) * 30000) + 'STDERR-END'\n" +
            "$errBytes = [System.Text.Encoding]::UTF8.GetBytes($errText)\n" +
            "$errStream = [Console]::OpenStandardError()\n" +
            "$errStream.Write($errBytes, 0, $errBytes.Length)\n" +
            "$errStream.Flush()\n" +
            "exit 1\n");
        foreach (string kind in new[] { "restore", "build" })
        {
            scenario.ReplaceStub(kind,
                "@echo off",
                $"powershell.exe -NoProfile -ExecutionPolicy Bypass -File \"{longScript}\"",
                "exit /b 0");
        }

        scenario.ReplaceStub("test",
            "@echo off",
            $"echo test>>\"{marker}\"",
            $"powershell.exe -NoProfile -ExecutionPolicy Bypass -File \"{longScript}\"",
            "exit /b 1");
        scenario.StartWatcher();
        scenario.WaitForStarted();
        var stopwatch = Stopwatch.StartNew();
        scenario.WriteSample("class Sample { public int Value = 42; }");
        JsonElement closed = scenario.WaitForClosed(1);
        stopwatch.Stop();

        Assert.AreEqual("repair-exhausted", closed.GetProperty("outcome").GetString());
        Assert.AreEqual(1, closed.GetProperty("attemptsUsed").GetInt32());
        Assert.IsTrue(stopwatch.Elapsed < TimeSpan.FromSeconds(35),
            $"a multi-megabyte unterminated line must not hang the watcher (took {stopwatch.Elapsed}).");
        List<JsonElement> completed = scenario.Events("verification.completed");
        Assert.AreEqual(2, completed.Count);
        foreach (JsonElement eventEntry in completed)
        {
            JsonElement steps = eventEntry.GetProperty("steps");
            Assert.AreEqual(3, steps.GetArrayLength());
            foreach (JsonElement step in steps.EnumerateArray())
            {
                AssertUtf8Tail(step, "outputTail", 8192);
                AssertUtf8Tail(step, "stdoutTail", 8192);
                AssertUtf8Tail(step, "stderrTail", 8192);
                string stdoutTail = step.GetProperty("stdoutTail").GetString()!;
                string stderrTail = step.GetProperty("stderrTail").GetString()!;
                StringAssert.Contains(stdoutTail, "STDOUT-END", "the stdout pipe must be drained to the end.");
                StringAssert.Contains(stderrTail, "STDERR-END", "the stderr pipe must be drained to the end.");
                StringAssert.Contains(stdoutTail, "\u20AC", "the multibyte stdout tail must be decoded correctly.");
                StringAssert.Contains(stderrTail, "\u0416", "the multibyte stderr tail must be decoded correctly.");
                Assert.IsFalse(stdoutTail.Contains('\uFFFD'), "stdoutTail must not contain replacement characters.");
                Assert.IsFalse(stderrTail.Contains('\uFFFD'), "stderrTail must not contain replacement characters.");
                Assert.IsFalse(step.GetProperty("outputTail").GetString()!.Contains('\uFFFD'),
                    "outputTail must not contain replacement characters.");
            }
        }

        Assert.AreEqual(1, scenario.ReadLines("repair-invocations.txt").Length);
        string reportPath = scenario.ReadText("repair-env-report.txt").Trim();
        Assert.IsTrue(File.Exists(reportPath), $"the failure report must exist: {reportPath}");
        byte[] reportBytes = File.ReadAllBytes(reportPath);
        Assert.IsTrue(reportBytes.Length <= 65536,
            $"the failure report must be at most 65536 UTF-8 bytes, got {reportBytes.Length}.");
        Assert.IsFalse(reportBytes.Length >= 3 && reportBytes[0] == 0xEF && reportBytes[1] == 0xBB &&
                       reportBytes[2] == 0xBF, "the failure report must be UTF-8 without BOM.");
        string report = new UTF8Encoding(false, true).GetString(reportBytes);
        StringAssert.Contains(report, "failedStep: test");
        StringAssert.Contains(report, "...[output truncated]...");
        StringAssert.Contains(report, "STDOUT-END");
        StringAssert.Contains(report, "STDERR-END");
        Assert.IsFalse(report.Contains('\uFFFD'), "the failure report must not contain replacement characters.");
    }

    private static void AssertUtf8Tail(JsonElement step, string name, int maximumBytes)
    {
        string value = step.GetProperty(name).GetString()!;
        int bytes = Encoding.UTF8.GetByteCount(value);
        Assert.IsTrue(bytes <= maximumBytes,
            $"journal {name} must be at most {maximumBytes} UTF-8 bytes, got {bytes}.");
    }

    [TestMethod]
    public void BoundedOutputTailKeepsOnlyByteLimit()
    {
        var tail = new BoundedOutputTail(ProcessCommand.OutputTailLimit);
        byte[] chunk = Encoding.UTF8.GetBytes(new string('\u20AC', 4096));
        for (int index = 0; index < 300; index++)
        {
            tail.Append(chunk);
        }

        Assert.AreEqual(ProcessCommand.OutputTailLimit, tail.ByteCount,
            "the ring must never grow beyond the byte limit, regardless of the appended total.");
        byte[] stored = tail.ToArray();
        Assert.AreEqual(ProcessCommand.OutputTailLimit, stored.Length);
        string text = tail.ToString();
        Assert.IsTrue(Encoding.UTF8.GetByteCount(text) <= ProcessCommand.OutputTailLimit);
        Assert.IsFalse(text.Contains('\uFFFD'), "a leading split character must not become a replacement character.");
        Assert.IsTrue(text.All(character => character == '\u20AC'));

        var small = new BoundedOutputTail(16);
        small.Append(Encoding.UTF8.GetBytes("0123456789abcdef"));
        small.Append(Encoding.UTF8.GetBytes("TAIL"));
        Assert.AreEqual("456789abcdefTAIL", small.ToString());
    }

    [TestMethod]
    public void MissingStepExecutableStopsWithConfigurationError()
    {
        using var scenario = new WatcherRepairScenario("verify-missing-exe", repairAction: "fix");
        scenario.OverrideStepExecutable("test", Path.Combine(scenario.Root, "stubs", "missing-step.exe"));
        scenario.StartWatcher();
        scenario.WaitForStarted();
        scenario.WriteSample("class Sample { public int Value = 42; }");
        int exitCode = scenario.WaitForExit(TimeSpan.FromSeconds(20));

        Assert.AreEqual(2, exitCode, $"stderr: {scenario.Snapshot(stdout: false)}");
        string stderr = scenario.Snapshot(stdout: false);
        StringAssert.Contains(stderr, "CONFIGURATION ERROR:");
        StringAssert.Contains(stderr, "missing-step.exe");
        List<JsonElement> configurationErrors = scenario.Events("configuration.error");
        Assert.AreEqual(1, configurationErrors.Count);
        Assert.AreEqual("test", configurationErrors[0].GetProperty("step").GetString());
        StringAssert.Contains(configurationErrors[0].GetProperty("executable").GetString()!, "missing-step.exe");
        Assert.IsFalse(string.IsNullOrWhiteSpace(configurationErrors[0].GetProperty("message").GetString()));
        Assert.AreEqual(0, scenario.Events("verification.completed").Count);
        Assert.AreEqual(0, scenario.Events("repair.started").Count);
        Assert.AreEqual(0, scenario.ReadLines("repair-invocations.txt").Length,
            "the repair attempt must not be spent on a configuration error.");
        CollectionAssert.AreEqual(new[] { "restore", "build" }, scenario.ReadMarker());
        using JsonDocument state = JsonDocument.Parse(File.ReadAllBytes(scenario.StatePath));
        JsonElement episode = state.RootElement.GetProperty("episode");
        Assert.AreEqual("verifying", episode.GetProperty("status").GetString());
        Assert.AreEqual(0, episode.GetProperty("attemptsUsed").GetInt32());
    }
}
