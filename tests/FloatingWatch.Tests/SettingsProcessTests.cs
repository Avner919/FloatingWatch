using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FloatingWatch.Tests;

[TestClass]
[DoNotParallelize]
public sealed class SettingsProcessTests
{
    private static readonly string[] ExpectedRootKeys =
        ["alwaysOnTop", "digitOpacity", "heightDip", "placement", "theme", "timeFormat", "widthDip"];
    private static readonly string[] ExpectedPlacementKeys =
        ["anchorX", "anchorY", "horizontalEdge", "horizontalOffsetDip", "monitorId", "verticalEdge", "verticalOffsetDip"];
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(15);
    private const int ExitTimeoutMilliseconds = 15000;
    private const uint GW_OWNER = 4;

    [TestMethod]
    public void BuiltClockStartsAndRepairsSettingsInChildProfile()
    {
        string exePath = FindBuiltClockExecutable();

        RunScenario(exePath, "missing", seedJson: null,
            expectedTheme: "Light", expectedOpacity: 100, expectedFormat: "24-hour", expectedTopmost: true);
        RunScenario(exePath, "truncated", seedJson: "{\"theme\":\"Dark\",\"digitOpacity\":35,",
            expectedTheme: "Light", expectedOpacity: 100, expectedFormat: "24-hour", expectedTopmost: true);
        RunScenario(exePath, "partial", seedJson:
            """
            {
              "theme": "Dark",
              "digitOpacity": 33,
              "timeFormat": "12-hour",
              "alwaysOnTop": false,
              "size": "360x152",
              "width": 360,
              "height": 152,
              "preset": 2
            }
            """,
            expectedTheme: "Dark", expectedOpacity: 35, expectedFormat: "12-hour", expectedTopmost: false);
    }

    private static void RunScenario(string exePath, string name, string? seedJson,
        string expectedTheme, int expectedOpacity, string expectedFormat, bool expectedTopmost)
    {
        string caseRoot = Path.Combine(Path.GetTempPath(), "FloatingWatch-SettingsProcessTests",
            Guid.NewGuid().ToString("N"));
        string profile = Path.Combine(caseRoot, "profile");
        string settingsPath = Path.Combine(profile, "WinWatch", "settings.json");
        string sentinelPath = Path.Combine(caseRoot, "outside-sentinel.txt");
        byte[] sentinel = [1, 2, 3, 4];
        Process? process = null;

        Directory.CreateDirectory(profile);
        File.WriteAllBytes(sentinelPath, sentinel);
        if (seedJson is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
            File.WriteAllText(settingsPath, seedJson, new UTF8Encoding(false));
        }
        else
        {
            Assert.IsFalse(File.Exists(settingsPath), $"{name}: the clean profile must be empty.");
        }

        try
        {
            string realAppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            Assert.IsTrue(Path.IsPathFullyQualified(profile), $"{name}: APPDATA must be absolute.");
            Assert.IsFalse(
                string.Equals(Path.GetFullPath(profile).TrimEnd(Path.DirectorySeparatorChar),
                    Path.GetFullPath(realAppData).TrimEnd(Path.DirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase),
                $"{name}: the child profile must not be the user's profile.");
            Assert.IsTrue(settingsPath.StartsWith(profile + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase), $"{name}: the settings path escaped the child profile.");

            var startInfo = new ProcessStartInfo(exePath)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(exePath)!
            };
            startInfo.Environment["APPDATA"] = profile;
            process = Process.Start(startInfo)
                ?? throw new InvalidOperationException($"{name}: the built clock did not start.");
            uint processId = (uint)process.Id;

            WaitUntil(() =>
            {
                ClockWindows? windows = FindClockWindows(processId);
                return windows is not null;
            }, StartupTimeout, $"{name}: no visible, equally sized clock and input windows for pid {processId}.", process);

            SettingsValue? settings = null;
            WaitUntil(() =>
            {
                if (!TryReadSettings(settingsPath, out SettingsValue value))
                {
                    return false;
                }

                if (value.Theme != expectedTheme || value.DigitOpacity != expectedOpacity ||
                    value.TimeFormat != expectedFormat || value.AlwaysOnTop != expectedTopmost)
                {
                    return false;
                }

                settings = value;
                return true;
            }, StartupTimeout,
                $"{name}: readable repaired settings did not appear for {expectedTheme}/{expectedOpacity}/{expectedFormat}/{expectedTopmost}.",
                process);

            Assert.IsNotNull(settings);
            AssertPlacement(settings, name);
            Assert.AreEqual(180d, settings.WidthDip, $"{name}: repaired width must be the default preset.");
            Assert.AreEqual(76d, settings.HeightDip, $"{name}: repaired height must be the default preset.");
            byte[] savedBeforeExit = File.ReadAllBytes(settingsPath);

            Assert.IsTrue(process.CloseMainWindow(), $"{name}: could not send the close command to the clock.");
            Assert.IsTrue(process.WaitForExit(ExitTimeoutMilliseconds),
                $"{name}: the clock did not exit after the close command.");
            Assert.AreEqual(0, process.ExitCode, $"{name}: the clock exited with an error.");

            AssertOnlyExpectedFiles(caseRoot, profile, settingsPath, sentinelPath, name);
            CollectionAssert.AreEqual(sentinel, File.ReadAllBytes(sentinelPath),
                $"{name}: the clock wrote outside its isolated profile.");
            CollectionAssert.AreEqual(savedBeforeExit, File.ReadAllBytes(settingsPath),
                $"{name}: a clean close rewrote the settings.");
        }
        finally
        {
            if (process is not null)
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill();
                        process.WaitForExit(5000);
                    }
                }
                catch (InvalidOperationException)
                {
                    // The process already ended and was disposed by the test host.
                }
                finally
                {
                    process.Dispose();
                }
            }

            try
            {
                Directory.Delete(caseRoot, recursive: true);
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

    private static void AssertPlacement(SettingsValue value, string name)
    {
        Assert.IsFalse(string.IsNullOrWhiteSpace(value.MonitorId), $"{name}: missing monitor identity.");
        Assert.IsTrue(value.HorizontalEdge is "Left" or "Right", $"{name}: invalid horizontal edge.");
        Assert.IsTrue(value.VerticalEdge is "Top" or "Bottom", $"{name}: invalid vertical edge.");
        Assert.IsTrue(double.IsFinite(value.HorizontalOffsetDip) && value.HorizontalOffsetDip >= 0,
            $"{name}: invalid horizontal offset.");
        Assert.IsTrue(double.IsFinite(value.VerticalOffsetDip) && value.VerticalOffsetDip >= 0,
            $"{name}: invalid vertical offset.");
    }

    private static void AssertOnlyExpectedFiles(string caseRoot, string profile, string settingsPath,
        string sentinelPath, string name)
    {
        string[] expectedFiles = new[] { settingsPath, sentinelPath }
            .Select(Path.GetFullPath).OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray();
        string[] actualFiles = Directory.GetFiles(caseRoot, "*", SearchOption.AllDirectories)
            .Select(Path.GetFullPath).OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray();
        CollectionAssert.AreEqual(expectedFiles, actualFiles,
            $"{name}: a backup, temporary file, or write outside WinWatch survived.");

        string[] expectedDirectories = new[] { profile, Path.GetDirectoryName(settingsPath)! }
            .Select(Path.GetFullPath).OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray();
        string[] actualDirectories = Directory.GetDirectories(caseRoot, "*", SearchOption.AllDirectories)
            .Select(Path.GetFullPath).OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray();
        CollectionAssert.AreEqual(expectedDirectories, actualDirectories,
            $"{name}: an unexpected directory was created.");
    }

    private static void WaitUntil(Func<bool> condition, TimeSpan timeout, string message, Process process)
    {
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < timeout)
        {
            if (condition())
            {
                return;
            }

            if (process.HasExited)
            {
                Assert.Fail($"{message} The process exited early with code {process.ExitCode}.");
            }

            Thread.Sleep(50);
        }

        Assert.Fail(message);
    }

    private static bool TryReadSettings(string path, out SettingsValue value)
    {
        value = default!;
        try
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(path));
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            string[] rootKeys = root.EnumerateObject().Select(property => property.Name)
                .OrderBy(key => key, StringComparer.Ordinal).ToArray();
            if (!rootKeys.SequenceEqual(ExpectedRootKeys) ||
                !root.TryGetProperty("theme", out JsonElement theme) || theme.ValueKind != JsonValueKind.String ||
                !root.TryGetProperty("digitOpacity", out JsonElement opacity) ||
                opacity.ValueKind != JsonValueKind.Number || !opacity.TryGetInt32(out int digitOpacity) ||
                !root.TryGetProperty("timeFormat", out JsonElement format) || format.ValueKind != JsonValueKind.String ||
                !root.TryGetProperty("alwaysOnTop", out JsonElement topmost) ||
                topmost.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
                !root.TryGetProperty("widthDip", out JsonElement width) ||
                width.ValueKind != JsonValueKind.Number || !width.TryGetDouble(out double widthDip) ||
                !double.IsFinite(widthDip) ||
                !root.TryGetProperty("heightDip", out JsonElement height) ||
                height.ValueKind != JsonValueKind.Number || !height.TryGetDouble(out double heightDip) ||
                !double.IsFinite(heightDip) ||
                !root.TryGetProperty("placement", out JsonElement placement) ||
                placement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            string[] placementKeys = placement.EnumerateObject().Select(property => property.Name)
                .OrderBy(key => key, StringComparer.Ordinal).ToArray();
            if (!placementKeys.SequenceEqual(ExpectedPlacementKeys) ||
                !placement.TryGetProperty("monitorId", out JsonElement monitorId) ||
                monitorId.ValueKind != JsonValueKind.String ||
                !placement.TryGetProperty("horizontalEdge", out JsonElement horizontalEdge) ||
                horizontalEdge.ValueKind != JsonValueKind.String ||
                !placement.TryGetProperty("verticalEdge", out JsonElement verticalEdge) ||
                verticalEdge.ValueKind != JsonValueKind.String ||
                !placement.TryGetProperty("horizontalOffsetDip", out JsonElement horizontalOffset) ||
                horizontalOffset.ValueKind != JsonValueKind.Number ||
                !horizontalOffset.TryGetDouble(out double horizontalOffsetDip) ||
                !placement.TryGetProperty("verticalOffsetDip", out JsonElement verticalOffset) ||
                verticalOffset.ValueKind != JsonValueKind.Number ||
                !verticalOffset.TryGetDouble(out double verticalOffsetDip) ||
                !placement.TryGetProperty("anchorX", out JsonElement anchorX) ||
                anchorX.ValueKind != JsonValueKind.Number || !anchorX.TryGetInt32(out int anchorXValue) ||
                !placement.TryGetProperty("anchorY", out JsonElement anchorY) ||
                anchorY.ValueKind != JsonValueKind.Number || !anchorY.TryGetInt32(out int anchorYValue))
            {
                return false;
            }

            value = new SettingsValue(theme.GetString()!, digitOpacity, format.GetString()!,
                topmost.GetBoolean(), widthDip, heightDip, monitorId.GetString()!, horizontalEdge.GetString()!,
                verticalEdge.GetString()!, horizontalOffsetDip, verticalOffsetDip, anchorXValue, anchorYValue);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException
                                              or InvalidOperationException)
        {
            return false;
        }
    }

    private static ClockWindows? FindClockWindows(uint processId)
    {
        nint visual = 0;
        nint host = 0;
        EnumWindowsProc callback = (window, _) =>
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
        };

        Assert.IsTrue(EnumWindows(callback, 0), "EnumWindows failed.");
        GC.KeepAlive(callback);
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

        return new ClockWindows(visual, host);
    }

    private sealed record SettingsValue(string Theme, int DigitOpacity, string TimeFormat, bool AlwaysOnTop,
        double WidthDip, double HeightDip, string MonitorId, string HorizontalEdge, string VerticalEdge,
        double HorizontalOffsetDip, double VerticalOffsetDip, int AnchorX, int AnchorY);

    private readonly record struct ClockWindows(nint Visual, nint Host);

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
