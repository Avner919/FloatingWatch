using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FloatingWatch.Tests;

[TestClass]
[DoNotParallelize]
public sealed class SingleInstanceProcessTests
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan ExitTimeout = TimeSpan.FromSeconds(10);
    private const uint GW_OWNER = 4;

    [TestMethod]
    public void SecondInstanceExitsQuietlyWithoutTouchingFirstOrSettings()
    {
        using var scenario = new InstanceScenario("quiet-second");
        string settingsPath = scenario.SettingsPath(scenario.Profile);

        Process first = scenario.Start(scenario.Profile);
        ClockState before = WaitForStableClock(first, settingsPath, "first instance");

        Process second = scenario.Start(scenario.Profile);
        RunResult secondResult = WaitForQuietExit(second, "second instance");
        Assert.AreEqual(0, secondResult.ExitCode, "The second instance must exit with code 0.");
        Assert.AreEqual("", secondResult.StandardOutput, "The second instance must not write to stdout.");
        Assert.AreEqual("", secondResult.StandardError, "The second instance must not write to stderr.");
        Assert.IsEmpty(secondResult.VisibleWindows, "The second instance must not show any window.");

        Assert.IsFalse(first.HasExited, "The first instance must keep running after the second launch.");
        ClockState after = CaptureClock(first, settingsPath);
        Assert.AreEqual(before.Windows, after.Windows,
            "The second launch must not change the first instance's windows or bounds.");
        CollectionAssert.AreEqual(before.SettingsBytes, after.SettingsBytes,
            "The second launch must not change the first instance's settings bytes.");

        string emptyProfile = Path.Combine(scenario.Root, "empty-profile");
        Directory.CreateDirectory(emptyProfile);
        Process third = scenario.Start(emptyProfile);
        RunResult thirdResult = WaitForQuietExit(third, "second instance with empty profile");
        Assert.AreEqual(0, thirdResult.ExitCode, "A second instance with another APPDATA must still exit with code 0.");
        Assert.AreEqual("", thirdResult.StandardOutput, "The blocked instance must not write to stdout.");
        Assert.AreEqual("", thirdResult.StandardError, "The blocked instance must not write to stderr.");
        Assert.IsEmpty(thirdResult.VisibleWindows, "The blocked instance must not show any window.");
        Assert.IsFalse(Directory.Exists(Path.Combine(emptyProfile, "WinWatch")),
            "The blocked instance must not create a settings directory in its APPDATA.");
        Assert.IsEmpty(Directory.GetFileSystemEntries(emptyProfile),
            "The blocked instance must not write anything into its APPDATA.");

        Assert.IsTrue(first.CloseMainWindow(), "Could not send the close command to the first clock.");
        Assert.IsTrue(first.WaitForExit((int)ExitTimeout.TotalMilliseconds),
            "The first clock did not exit after the close command.");
        Assert.AreEqual(0, first.ExitCode, "The first clock exited with an error.");

        Process relaunched = scenario.Start(scenario.Profile);
        WaitForStableClock(relaunched, settingsPath, "instance launched after Exit");
    }

    [TestMethod]
    public void SecondInstanceCannotSeeOrChangeFirstInstanceWindowState()
    {
        using var scenario = new InstanceScenario("untouched-first");
        string settingsPath = scenario.SettingsPath(scenario.Profile);

        Process first = scenario.Start(scenario.Profile);
        ClockState before = WaitForStableClock(first, settingsPath, "first instance");

        Process second = scenario.Start(scenario.Profile);
        RunResult secondResult = WaitForQuietExit(second, "second instance");
        Assert.AreEqual(0, secondResult.ExitCode, "The second instance must exit with code 0.");
        Assert.IsEmpty(secondResult.VisibleWindows, "The second instance must not show any window.");

        ClockState after = CaptureClock(first, settingsPath);
        Assert.AreEqual(before.Windows, after.Windows,
            "The first instance's window handles and bounds must stay exactly the same.");
        CollectionAssert.AreEqual(before.SettingsBytes, after.SettingsBytes,
            "The first instance's settings.json must stay byte-for-byte identical.");
        Assert.IsFalse(first.HasExited, "The first instance must keep running.");
    }

    // ----- helpers -----

    private sealed class InstanceScenario : IDisposable
    {
        private readonly List<Process> _processes = [];

        public InstanceScenario(string name)
        {
            Root = Path.Combine(Path.GetTempPath(), "FloatingWatch-SingleInstanceTests",
                name + "-" + Guid.NewGuid().ToString("N"));
            Profile = Path.Combine(Root, "profile");
            Directory.CreateDirectory(Profile);
            Scope = "t-" + Guid.NewGuid().ToString("N");
        }

        public string Root { get; }

        public string Profile { get; }

        public string Scope { get; }

        public string SettingsPath(string profile) => Path.Combine(profile, "WinWatch", "settings.json");

        public Process Start(string profile)
        {
            string exePath = FindBuiltClockExecutable();
            Directory.CreateDirectory(profile);
            var startInfo = new ProcessStartInfo(exePath)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(exePath)!,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            startInfo.Environment["APPDATA"] = profile;
            startInfo.Environment["FLOATINGWATCH_TEST_INSTANCE_SCOPE"] = Scope;
            Process process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("The built clock did not start.");
            _processes.Add(process);
            return process;
        }

        public void Dispose()
        {
            foreach (Process process in _processes)
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill(entireProcessTree: true);
                        process.WaitForExit(5000);
                    }
                }
                catch (InvalidOperationException)
                {
                    // The process already ended.
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    // The process already ended.
                }
                finally
                {
                    process.Dispose();
                }
            }

            try
            {
                Directory.Delete(Root, recursive: true);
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

    private sealed record RunResult(int ExitCode, string StandardOutput, string StandardError,
        IReadOnlyList<string> VisibleWindows);

    private sealed record ClockState(ClockWindows Windows, byte[] SettingsBytes);

    private readonly record struct ClockWindows(nint Visual, nint Host, NativeRect VisualRect, NativeRect HostRect);

    private static RunResult WaitForQuietExit(Process process, string label)
    {
        var visible = new List<string>();
        var watch = Stopwatch.StartNew();
        while (!process.HasExited)
        {
            CollectVisibleWindows(process.Id, visible);
            if (watch.Elapsed > ExitTimeout)
            {
                Assert.Fail($"{label}: the process did not exit within {ExitTimeout.TotalSeconds} s " +
                            $"and had {visible.Count} visible window(s): {string.Join("; ", visible)}.");
            }

            Thread.Sleep(10);
        }

        CollectVisibleWindows(process.Id, visible);
        return new RunResult(process.ExitCode, process.StandardOutput.ReadToEnd(),
            process.StandardError.ReadToEnd(), visible);
    }

    private static ClockState WaitForStableClock(Process process, string settingsPath, string label)
    {
        ClockState? previous = null;
        int stableReads = 0;
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < StartupTimeout)
        {
            if (process.HasExited)
            {
                Assert.Fail($"{label}: the process exited early with code {process.ExitCode}: " +
                            $"{process.StandardError.ReadToEnd()}");
            }

            ClockState? current = TryCaptureClock(process.Id, settingsPath);
            if (current is not null)
            {
                if (previous is not null && previous.Windows == current.Windows &&
                    previous.SettingsBytes.AsSpan().SequenceEqual(current.SettingsBytes))
                {
                    stableReads++;
                    if (stableReads >= 3)
                    {
                        return current;
                    }
                }
                else
                {
                    stableReads = 0;
                }

                previous = current;
            }

            Thread.Sleep(100);
        }

        Assert.Fail($"{label}: no stable visible clock windows and settings file for pid {process.Id} " +
                    $"within {StartupTimeout.TotalSeconds} s.");
        return previous!;
    }

    private static ClockState CaptureClock(Process process, string settingsPath)
    {
        ClockState? current = TryCaptureClock(process.Id, settingsPath);
        Assert.IsNotNull(current, $"No clock windows and settings file for pid {process.Id}.");
        return current;
    }

    private static ClockState? TryCaptureClock(int processId, string settingsPath)
    {
        ClockWindows? windows = FindClockWindows((uint)processId);
        if (windows is null || !File.Exists(settingsPath))
        {
            return null;
        }

        return new ClockState(windows.Value, File.ReadAllBytes(settingsPath));
    }

    private static string FindBuiltClockExecutable()
    {
        for (string? directory = AppContext.BaseDirectory; !string.IsNullOrEmpty(directory);
             directory = Directory.GetParent(directory)?.FullName)
        {
            string solution = Path.Combine(directory, "FloatingWatch.slnx");
            string executable = Path.Combine(directory, "src", "FloatingWatch", "bin", "Debug",
                "net11.0-windows", "FloatingWatch.exe");
            if (File.Exists(solution) && File.Exists(executable))
            {
                return executable;
            }
        }

        Assert.Fail("FloatingWatch.exe from the Debug command build was not found above the test output.");
        return "";
    }

    private static void CollectVisibleWindows(int processId, List<string> descriptions)
    {
        EnumWindows((window, _) =>
        {
            GetWindowThreadProcessId(window, out uint owner);
            if (owner == (uint)processId && IsWindowVisible(window))
            {
                var className = new StringBuilder(128);
                GetClassName(window, className, className.Capacity);
                string description = $"0x{window:X} class={className}";
                if (!descriptions.Contains(description))
                {
                    descriptions.Add(description);
                }
            }

            return true;
        }, 0);
    }

    private static ClockWindows? FindClockWindows(uint processId)
    {
        nint visual = 0;
        nint host = 0;
        EnumWindows((window, _) =>
        {
            GetWindowThreadProcessId(window, out uint owner);
            if (owner != processId || !IsWindowVisible(window))
            {
                return true;
            }

            var className = new StringBuilder(128);
            GetClassName(window, className, className.Capacity);
            if (className.ToString().StartsWith("HwndWrapper[FloatingWatch", StringComparison.Ordinal) &&
                GetWindow(window, GW_OWNER) != 0)
            {
                var title = new StringBuilder(128);
                GetWindowText(window, title, title.Capacity);
                if (title.ToString() == "FloatingWatch")
                {
                    visual = window;
                }
            }
            else if (className.ToString() == "Static" && GetWindow(window, GW_OWNER) == 0)
            {
                host = window;
            }

            return true;
        }, 0);

        if (visual == 0 || host == 0 || GetWindow(visual, GW_OWNER) != host)
        {
            return null;
        }

        if (!GetWindowRect(visual, out NativeRect visualRect) || !GetWindowRect(host, out NativeRect hostRect) ||
            visualRect.Left != hostRect.Left || visualRect.Top != hostRect.Top ||
            visualRect.Right != hostRect.Right || visualRect.Bottom != hostRect.Bottom ||
            visualRect.Right <= visualRect.Left || visualRect.Bottom <= visualRect.Top)
        {
            return null;
        }

        return new ClockWindows(visual, host, visualRect, hostRect);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    private delegate bool EnumWindowsProc(nint window, nint parameter);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool EnumWindows(EnumWindowsProc callback, nint parameter);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, EntryPoint = "GetClassNameW")]
    private static extern int GetClassName(nint window, StringBuilder className, int capacity);

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, EntryPoint = "GetWindowTextW")]
    private static extern int GetWindowText(nint window, StringBuilder title, int capacity);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool GetWindowRect(nint window, out NativeRect rectangle);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetWindow(nint window, uint command);
}
