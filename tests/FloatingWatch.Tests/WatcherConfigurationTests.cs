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
public sealed class WatcherConfigurationTests
{
    [TestMethod]
    public async Task DefaultConfigSynthesizesLockedRestoreBuildAndTest()
    {
        string repositoryRoot = FindRepositoryRoot();
        int probeCalls = 0;
        WatcherConfiguration configuration = await WatcherConfiguration.LoadAsync(
            Path.Combine(repositoryRoot, "watcher.json"),
            (executable, workingDirectory, _) =>
            {
                probeCalls++;
                Assert.AreEqual(Path.GetFullPath(repositoryRoot), Path.GetFullPath(workingDirectory));
                return Task.FromResult(new SdkProbeResult(true, 0, "11.0.100\n", ""));
            });

        Assert.AreEqual(1, probeCalls, "The tracked watcher.json must probe the SDK because steps is empty.");
        Assert.AreEqual(Path.GetFullPath(repositoryRoot), configuration.Root);
        Assert.AreEqual(Path.Combine(repositoryRoot, "artifacts", "watcher"), configuration.StateDirectory);
        Assert.AreEqual(1500, configuration.DebounceMilliseconds);
        Assert.AreEqual(900, configuration.Verification.TimeoutSeconds);
        Assert.IsNull(configuration.Verification.DotnetPath);
        Assert.IsNull(configuration.Repair.Command);
        Assert.AreEqual(900, configuration.Repair.TimeoutSeconds);
        Assert.AreEqual(0, configuration.Repair.Arguments.Count);
        CollectionAssert.AreEqual(
            new[]
            {
                Path.Combine(repositoryRoot, "src"), Path.Combine(repositoryRoot, "tests"),
                Path.Combine(repositoryRoot, "FloatingWatch.slnx"), Path.Combine(repositoryRoot, "global.json")
            },
            configuration.Watch.ToArray());
        CollectionAssert.AreEqual(new[] { "bin", "obj", ".git", ".artifacts", "artifacts", ".vs" },
            configuration.ExcludeDirectories.ToArray());

        VerificationStep[] steps = configuration.Verification.Steps.ToArray();
        CollectionAssert.AreEqual(new[] { "restore", "build", "test" }, steps.Select(step => step.Kind).ToArray());
        CollectionAssert.AreEqual(
            new[] { "restore", "FloatingWatch.slnx", "--locked-mode", "--source", "https://api.nuget.org/v3/index.json" },
            steps[0].Arguments.ToArray());
        CollectionAssert.AreEqual(
            new[] { "build", "FloatingWatch.slnx", "--no-restore", "-warnaserror" },
            steps[1].Arguments.ToArray());
        CollectionAssert.AreEqual(
            new[] { "test", "--solution", "FloatingWatch.slnx", "--no-build", "--no-restore", "--output", "Detailed" },
            steps[2].Arguments.ToArray());
        Assert.IsTrue(steps.All(step => step.TimeoutSeconds == 900));
        Assert.IsTrue(steps.All(step => !string.IsNullOrWhiteSpace(step.Executable)));
        Assert.AreEqual(steps[0].Executable, steps[1].Executable);
        Assert.AreEqual(steps[0].Executable, steps[2].Executable);
    }

    [TestMethod]
    public async Task ExplicitStepsAreUsedWithoutSdkProbe()
    {
        using var tree = new TempConfigTree();
        Dictionary<string, object?> config = CreateConfig();
        var verification = (Dictionary<string, object?>)config["verification"]!;
        verification["steps"] = new object[]
        {
            new Dictionary<string, object?>
            {
                ["kind"] = "restore", ["executable"] = "restore-tool.exe",
                ["arguments"] = new[] { "one", "two words", "--flag=value" }, ["timeoutSeconds"] = 7
            },
            new Dictionary<string, object?>
            {
                ["kind"] = "build", ["executable"] = "build-tool.exe", ["arguments"] = Array.Empty<string>()
            },
            new Dictionary<string, object?>
            {
                ["kind"] = "test", ["executable"] = "test-tool.exe", ["arguments"] = new[] { "test" },
                ["timeoutSeconds"] = 11
            }
        };
        string configPath = tree.WriteConfig(config);

        WatcherConfiguration loaded = await WatcherConfiguration.LoadAsync(configPath,
            (_, _, _) => throw new InvalidOperationException("The SDK probe must not run for explicit steps."));

        VerificationStep[] steps = loaded.Verification.Steps.ToArray();
        Assert.AreEqual(3, steps.Length);
        CollectionAssert.AreEqual(new[] { "restore", "build", "test" }, steps.Select(step => step.Kind).ToArray());
        Assert.AreEqual("restore-tool.exe", steps[0].Executable);
        CollectionAssert.AreEqual(new[] { "one", "two words", "--flag=value" }, steps[0].Arguments.ToArray());
        Assert.AreEqual(7, steps[0].TimeoutSeconds);
        Assert.AreEqual("build-tool.exe", steps[1].Executable);
        Assert.AreEqual(0, steps[1].Arguments.Count);
        Assert.AreEqual(900, steps[1].TimeoutSeconds);
        Assert.AreEqual("test-tool.exe", steps[2].Executable);
        Assert.AreEqual(11, steps[2].TimeoutSeconds);
    }

    [TestMethod]
    public async Task ConfigurationRejectsEscapingPathsAndUnknownFields()
    {
        using var tree = new TempConfigTree();
        var fakeProbe = new Func<string, string, CancellationToken, Task<SdkProbeResult>>((_, _, _) =>
            Task.FromResult(new SdkProbeResult(true, 0, "11.0.100", "")));

        async Task AssertRejectedAsync(Dictionary<string, object?> badConfig, string because)
        {
            string path = tree.WriteConfig(badConfig);
            await AssertThrowsAsync<WatcherConfigurationException>(
                () => WatcherConfiguration.LoadAsync(path, fakeProbe), because);
        }

        Dictionary<string, object?> watchParent = CreateConfig();
        watchParent["watch"] = new[] { "src", "../outside" };
        await AssertRejectedAsync(watchParent, "watch containing '..' must be rejected.");

        Dictionary<string, object?> watchAbsolute = CreateConfig();
        watchAbsolute["watch"] = new[] { Path.Combine(tree.Root, "src") };
        await AssertRejectedAsync(watchAbsolute, "an absolute watch path must be rejected.");

        Dictionary<string, object?> watchEscape = CreateConfig();
        watchEscape["watch"] = new[] { "src" };
        watchEscape["root"] = "nested";
        Directory.CreateDirectory(Path.Combine(tree.Root, "nested"));
        await AssertRejectedAsync(watchEscape, "a watch entry resolving outside the root must be rejected.");

        Dictionary<string, object?> stateParent = CreateConfig();
        stateParent["stateDirectory"] = "../outside-state";
        await AssertRejectedAsync(stateParent, "stateDirectory containing '..' must be rejected.");

        Dictionary<string, object?> stateAbsolute = CreateConfig();
        stateAbsolute["stateDirectory"] = Path.Combine(tree.Root, "state");
        await AssertRejectedAsync(stateAbsolute, "an absolute stateDirectory must be rejected.");

        Dictionary<string, object?> stateEscape = CreateConfig();
        stateEscape["root"] = "nested";
        stateEscape["stateDirectory"] = "state";
        await AssertRejectedAsync(stateEscape, "a stateDirectory outside the root must be rejected.");

        Dictionary<string, object?> unknownTopLevel = CreateConfig();
        unknownTopLevel["unexpected"] = true;
        await AssertRejectedAsync(unknownTopLevel, "an unknown top-level field must be rejected.");

        Dictionary<string, object?> unknownVerification = CreateConfig();
        ((Dictionary<string, object?>)unknownVerification["verification"]!)["unexpected"] = true;
        await AssertRejectedAsync(unknownVerification, "an unknown verification field must be rejected.");

        Dictionary<string, object?> unknownStep = CreateConfig();
        var steps = (object[])((Dictionary<string, object?>)unknownStep["verification"]!)["steps"]!;
        ((Dictionary<string, object?>)steps[0])["unexpected"] = true;
        await AssertRejectedAsync(unknownStep, "an unknown step field must be rejected.");

        Dictionary<string, object?> unknownRepair = CreateConfig();
        ((Dictionary<string, object?>)unknownRepair["repair"]!)["unexpected"] = true;
        await AssertRejectedAsync(unknownRepair, "an unknown repair field must be rejected.");

        Dictionary<string, object?> emptyWatch = CreateConfig();
        emptyWatch["watch"] = Array.Empty<string>();
        await AssertRejectedAsync(emptyWatch, "an empty watch array must be rejected.");
    }

    [TestMethod]
    public async Task SdkOtherThan1100100BlocksStartupWithoutRunningSteps()
    {
        using var tree = new TempConfigTree();
        Dictionary<string, object?> config = CreateConfig();
        var verification = (Dictionary<string, object?>)config["verification"]!;
        verification["steps"] = Array.Empty<object>();
        string configPath = tree.WriteConfig(config);

        int probeCalls = 0;
        WatcherConfigurationException exception = await AssertThrowsAsync<WatcherConfigurationException>(
            () => WatcherConfiguration.LoadAsync(configPath, (_, _, _) =>
            {
                probeCalls++;
                return Task.FromResult(new SdkProbeResult(true, 0, "11.0.101\n", ""));
            }), "A different SDK version must be rejected.");
        Assert.AreEqual(1, probeCalls);
        StringAssert.Contains(exception.Message, "11.0.101");
        StringAssert.Contains(exception.Message, "11.0.100");

        // The real watch command must print a configuration error, exit with 2 and never create state or run steps.
        using var realTree = new TempConfigTree();
        Dictionary<string, object?> realConfig = CreateConfig();
        var realVerification = (Dictionary<string, object?>)realConfig["verification"]!;
        realVerification["steps"] = Array.Empty<object>();
        string? gitPath = FindExecutableOnPath("git.exe");
        Assert.IsNotNull(gitPath, "git.exe is required to produce a real, non-11.0.100 version output.");
        realVerification["dotnetPath"] = gitPath;
        string realConfigPath = realTree.WriteConfig(realConfig);
        string exePath = FindBuiltWatcherExecutable();
        var startInfo = new ProcessStartInfo(exePath)
        {
            UseShellExecute = false,
            WorkingDirectory = realTree.Root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("watch");
        startInfo.ArgumentList.Add("--config");
        startInfo.ArgumentList.Add(realConfigPath);
        using var process = Process.Start(startInfo)!;
        string stdout = await process.StandardOutput.ReadToEndAsync();
        string stderr = await process.StandardError.ReadToEndAsync();
        Assert.IsTrue(process.WaitForExit(15000), "The watcher hung on an unsupported SDK version.");
        Assert.AreEqual(2, process.ExitCode, $"stdout: {stdout}\nstderr: {stderr}");
        StringAssert.Contains(stderr, "CONFIGURATION ERROR:");
        StringAssert.Contains(stderr, "11.0.100");
        Assert.IsFalse(Directory.Exists(Path.Combine(realTree.Root, "artifacts")),
            "Startup must stop before creating state or running any step.");
        Assert.AreEqual("", stdout.Trim());
    }

    [TestMethod]
    public async Task DebounceRangeAndTimeoutRangeAreValidated()
    {
        using var tree = new TempConfigTree();
        var neverProbe = new Func<string, string, CancellationToken, Task<SdkProbeResult>>((_, _, _) =>
            throw new InvalidOperationException("probe must not run"));

        async Task<WatcherConfiguration> LoadAsync(Dictionary<string, object?> config)
        {
            return await WatcherConfiguration.LoadAsync(tree.WriteConfig(config), neverProbe);
        }

        async Task AssertRejectedAsync(Dictionary<string, object?> config, string because)
        {
            await AssertThrowsAsync<WatcherConfigurationException>(
                () => WatcherConfiguration.LoadAsync(tree.WriteConfig(config), neverProbe), because);
        }

        Dictionary<string, object?> debounceNegative = CreateConfig();
        debounceNegative["debounceMilliseconds"] = -1;
        await AssertRejectedAsync(debounceNegative, "debounceMilliseconds below zero must be rejected");

        Dictionary<string, object?> debounceTooLarge = CreateConfig();
        debounceTooLarge["debounceMilliseconds"] = 60001;
        await AssertRejectedAsync(debounceTooLarge, "debounceMilliseconds above 60000 must be rejected");

        Dictionary<string, object?> debounceMinimum = CreateConfig();
        debounceMinimum["debounceMilliseconds"] = 0;
        Assert.AreEqual(0, (await LoadAsync(debounceMinimum)).DebounceMilliseconds);
        Dictionary<string, object?> debounceMaximum = CreateConfig();
        debounceMaximum["debounceMilliseconds"] = 60000;
        Assert.AreEqual(60000, (await LoadAsync(debounceMaximum)).DebounceMilliseconds);

        foreach (int badTimeout in new[] { 0, 3601 })
        {
            Dictionary<string, object?> verificationTimeout = CreateConfig();
            ((Dictionary<string, object?>)verificationTimeout["verification"]!)["timeoutSeconds"] = badTimeout;
            await AssertRejectedAsync(verificationTimeout, "verification timeout out of range must be rejected");

            Dictionary<string, object?> stepTimeout = CreateConfig();
            var steps = (object[])((Dictionary<string, object?>)stepTimeout["verification"]!)["steps"]!;
            ((Dictionary<string, object?>)steps[0])["timeoutSeconds"] = badTimeout;
            await AssertRejectedAsync(stepTimeout, "step timeout out of range must be rejected");

            Dictionary<string, object?> repairTimeout = CreateConfig();
            ((Dictionary<string, object?>)repairTimeout["repair"]!)["timeoutSeconds"] = badTimeout;
            await AssertRejectedAsync(repairTimeout, "repair timeout out of range must be rejected");
        }

        Dictionary<string, object?> maximums = CreateConfig();
        ((Dictionary<string, object?>)maximums["verification"]!)["timeoutSeconds"] = 3600;
        var maximumSteps = (object[])((Dictionary<string, object?>)maximums["verification"]!)["steps"]!;
        ((Dictionary<string, object?>)maximumSteps[0])["timeoutSeconds"] = 3600;
        ((Dictionary<string, object?>)maximums["repair"]!)["timeoutSeconds"] = 3600;
        WatcherConfiguration loaded = await LoadAsync(maximums);
        Assert.AreEqual(3600, loaded.Verification.Steps[0].TimeoutSeconds);
        Assert.AreEqual(3600, loaded.Repair.TimeoutSeconds);
    }

    private static async Task<T> AssertThrowsAsync<T>(Func<Task> action, string message) where T : Exception
    {
        try
        {
            await action();
        }
        catch (T exception)
        {
            return exception;
        }
        catch (Exception exception)
        {
            Assert.Fail($"{message} Unexpected exception type {exception.GetType().Name}: {exception.Message}");
        }

        Assert.Fail($"{message} Expected {typeof(T).Name} but no exception was thrown.");
        throw new AssertFailedException("unreachable");
    }

    private static Dictionary<string, object?> CreateConfig()
    {
        return new Dictionary<string, object?>
        {
            ["root"] = ".",
            ["watch"] = new[] { "src" },
            ["excludeDirectories"] = new[] { "bin", "obj", ".git", ".artifacts", "artifacts", ".vs" },
            ["debounceMilliseconds"] = 1500,
            ["stateDirectory"] = "artifacts/watcher",
            ["verification"] = new Dictionary<string, object?>
            {
                ["solution"] = "FloatingWatch.slnx",
                ["dotnetPath"] = null,
                ["timeoutSeconds"] = 900,
                ["steps"] = new object[]
                {
                    new Dictionary<string, object?>
                    {
                        ["kind"] = "restore", ["executable"] = "cmd.exe", ["arguments"] = new[] { "a" }
                    },
                    new Dictionary<string, object?>
                    {
                        ["kind"] = "build", ["executable"] = "cmd.exe", ["arguments"] = new[] { "b" }
                    },
                    new Dictionary<string, object?>
                    {
                        ["kind"] = "test", ["executable"] = "cmd.exe", ["arguments"] = new[] { "c" }
                    }
                }
            },
            ["repair"] = new Dictionary<string, object?>
            {
                ["command"] = null, ["arguments"] = Array.Empty<string>(), ["timeoutSeconds"] = 900
            }
        };
    }

    private static string FindRepositoryRoot()
    {
        for (string? directory = AppContext.BaseDirectory; !string.IsNullOrEmpty(directory);
             directory = Directory.GetParent(directory)?.FullName)
        {
            if (File.Exists(Path.Combine(directory, "FloatingWatch.slnx")))
            {
                return Path.GetFullPath(directory);
            }
        }

        Assert.Fail("FloatingWatch.slnx was not found above the test output.");
        return "";
    }

    private static string FindBuiltWatcherExecutable()
    {
        string root = FindRepositoryRoot();
        string executable = Path.Combine(root, "src", "FloatingWatch.Watcher", "bin", "Debug", "net11.0",
            "FloatingWatch.Watcher.exe");
        Assert.IsTrue(File.Exists(executable), $"The built watcher exe was not found at {executable}.");
        return executable;
    }

    private static string? FindExecutableOnPath(string fileName)
    {
        string? path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        foreach (string directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                string candidate = Path.Combine(directory.Trim(), fileName);
                if (File.Exists(candidate))
                {
                    return Path.GetFullPath(candidate);
                }
            }
            catch (ArgumentException)
            {
            }
        }

        return null;
    }

    private sealed class TempConfigTree : IDisposable
    {
        internal TempConfigTree()
        {
            Root = Path.Combine(Path.GetTempPath(), "FloatingWatch-WatcherConfigurationTests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(Root, "src"));
        }

        internal string Root { get; }

        internal string WriteConfig(Dictionary<string, object?> configuration)
        {
            string path = Path.Combine(Root, "watcher.json");
            File.WriteAllText(path, JsonSerializer.Serialize(configuration, new JsonSerializerOptions
            {
                WriteIndented = true
            }), new UTF8Encoding(false));
            return path;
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
