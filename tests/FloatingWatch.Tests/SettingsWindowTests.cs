using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using FloatingWatch.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using GlyphPath = System.Windows.Shapes.Path;

namespace FloatingWatch.Tests;

[TestClass]
public sealed class SettingsWindowTests
{
    private static readonly string[] CellNames = ["Digit1", "Digit2", "Colon", "Digit3", "Digit4"];

    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public void PrefersRightSideWithScaledSizeAndGap(double scale)
    {
        var work = new Rect(-2560, -200, 2560, 1440);
        var clock = new Rect(-1600, 100, 180 * scale, 76 * scale);

        Rect settings = SettingsWindow.PlaceSettings(clock, work, scale);

        Assert.AreEqual(new Size(320 * scale, 260 * scale), settings.Size);
        Assert.AreEqual(clock.Right + 8 * scale, settings.Left);
        Assert.IsTrue(work.Contains(settings));
        Assert.IsFalse(clock.IntersectsWith(settings));
    }

    [TestMethod]
    public void UsesLeftSideAndAlignsInsideBottomEdgeAtHighDpi()
    {
        var work = new Rect(-1920, -240, 1920, 1040);
        var clock = new Rect(-225, 705, 225, 95);

        Rect settings = SettingsWindow.PlaceSettings(clock, work, 1.25);

        Assert.AreEqual(new Rect(-635, 475, 400, 325), settings);
        Assert.IsTrue(work.Contains(settings));
        Assert.IsFalse(clock.IntersectsWith(settings));
    }

    [TestMethod]
    [DataRow(0, 84)]
    [DataRow(340, 424)]
    [DataRow(724, 456)]
    public void UsesBelowThenAboveWhenNeitherHorizontalSideFits(int clockTop, int expectedTop)
    {
        var work = new Rect(0, 0, 480, 800);
        var clock = new Rect(150, clockTop, 180, 76);

        Rect settings = SettingsWindow.PlaceSettings(clock, work, 1.0);

        Assert.AreEqual(new Size(320, 260), settings.Size);
        Assert.AreEqual((double)expectedTop, settings.Top);
        Assert.IsTrue(work.Contains(settings));
        Assert.IsFalse(clock.IntersectsWith(settings));
    }

    [TestMethod]
    public void AcceptsExactFitIncludingGap()
    {
        var work = new Rect(-508, 40, 508, 260);
        var clock = new Rect(-508, 40, 180, 76);

        Rect settings = SettingsWindow.PlaceSettings(clock, work, 1.0);

        Assert.AreEqual(new Rect(-320, 40, 320, 260), settings);
    }

    [TestMethod]
    public void ConstrainsSettingsToLargestFreeRegionWhenPreferredSizeCannotFit()
    {
        var work = new Rect(-400, 20, 400, 300);
        var clock = new Rect(-290, 20, 180, 76);

        Rect settings = SettingsWindow.PlaceSettings(clock, work, 1.0);

        Assert.IsTrue(work.Contains(settings));
        Assert.IsFalse(clock.IntersectsWith(settings));
        Assert.AreEqual(clock.Bottom + 8, settings.Top);
        Assert.AreEqual(320.0, settings.Width);
        Assert.AreEqual(216.0, settings.Height);
    }

    [STATestMethod]
    public void SettingsExposeEnglishLabelsAndFiveEnabledControls()
    {
        var dialog = new SettingsWindow();
        try
        {
            AssertSettingsContent(dialog);
            Assert.IsTrue(dialog.ThemeControl.IsEnabled);
            Assert.IsTrue(dialog.OpacityControl.IsEnabled);
            Assert.IsTrue(dialog.TimeFormatControl.IsEnabled);
            Assert.AreEqual(0, dialog.SizeControl.SelectedIndex);
            Assert.IsTrue(dialog.TopmostControl.IsChecked is true);
        }
        finally
        {
            dialog.Close();
        }
    }

    [STATestMethod]
    public void TimeFormatChangesImmediatelyInSettings()
    {
        var provider = new MutableTimeProvider(
            new DateTimeOffset(2026, 12, 15, 18, 5, 59, TimeSpan.Zero),
            TimeZoneInfo.CreateCustomTimeZone("TestUTC+03", TimeSpan.FromHours(3), "UTC+03", "UTC+03"));
        var clock = new MainWindow(provider);
        try
        {
            clock.Show();
            clock.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
            ContextMenu? menu = clock.ContextMenu;
            Assert.IsNotNull(menu);
            Assert.AreEqual("21:05", DisplayedTime(clock));

            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "09:06", dialog =>
            {
                var format = dialog.TimeFormatControl;
                Assert.IsTrue(format.IsEnabled, "Time format must be enabled.");
                Assert.IsTrue(format.IsVisible);
                Assert.AreEqual(0, format.SelectedIndex);
                Assert.AreEqual(2, format.Items.Count);
                Assert.AreEqual("24-hour (21:05)", ((ComboBoxItem)format.Items[0]).Content as string);
                Assert.AreEqual("12-hour (09:05)", ((ComboBoxItem)format.Items[1]).Content as string);

                // No dispatcher turn or provider change between selection and assertion.
                format.SelectedIndex = 1;
                Assert.AreEqual("09:05", DisplayedTime(clock));
                format.SelectedIndex = 0;
                Assert.AreEqual("21:05", DisplayedTime(clock));
                format.SelectedIndex = 1;
                Assert.AreEqual("09:05", DisplayedTime(clock));
                provider.UtcNow = provider.UtcNow.AddSeconds(1);
            });
            Assert.AreEqual("09:06", DisplayedTime(clock));

            provider.UtcNow = new DateTimeOffset(2026, 12, 15, 20, 59, 0, TimeSpan.Zero);
            clock.OnResume();
            Assert.AreEqual("11:59", DisplayedTime(clock));
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, false, "12:00", dialog =>
            {
                var format = dialog.TimeFormatControl;
                Assert.AreEqual(1, format.SelectedIndex);
                Assert.AreEqual("11:59", DisplayedTime(clock));
                format.SelectedIndex = 0;
                Assert.AreEqual("23:59", DisplayedTime(clock));

                provider.UtcNow = provider.UtcNow.AddMinutes(1);
                clock.OnResume();
                Assert.AreEqual("00:00", DisplayedTime(clock));
                format.SelectedIndex = 1;
                Assert.AreEqual("12:00", DisplayedTime(clock));
                format.SelectedIndex = 0;
                Assert.AreEqual("00:00", DisplayedTime(clock));

                provider.UtcNow = provider.UtcNow.AddHours(12);
                clock.OnResume();
                Assert.AreEqual("12:00", DisplayedTime(clock));
                format.SelectedIndex = 1;
                Assert.AreEqual("12:00", DisplayedTime(clock));
            });
        }
        finally
        {
            clock.Close();
        }
    }

    [STATestMethod]
    public void ThemeChangesOnlyClockGlyphs()
    {
        WithClock((clock, menu, _) =>
        {
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "11:59", dialog =>
            {
                var theme = dialog.ThemeControl;
                Assert.IsTrue(theme.IsEnabled, "Theme must be enabled.");
                Assert.IsTrue(theme.IsVisible);
                Assert.AreEqual(2, theme.Items.Count);
                Assert.AreEqual("Light", ((ComboBoxItem)theme.Items[0]).Content as string);
                Assert.AreEqual("Dark", ((ComboBoxItem)theme.Items[1]).Content as string);
                Assert.AreEqual(0, theme.SelectedIndex);
                AssertAppearance(clock, dialog, menu, false, 100);
                Rect[] bounds = GlyphBounds(clock);
                var menuBackground = menu.Background;
                var menuForeground = menu.Foreground;

                foreach (int index in new[] { 1, 0, 1 })
                {
                    theme.SelectedIndex = index;
                    AssertAppearance(clock, dialog, menu, index == 1, 100);
                    Assert.AreSame(menuBackground, menu.Background);
                    Assert.AreSame(menuForeground, menu.Foreground);
                    CollectionAssert.AreEqual(bounds, GlyphBounds(clock));
                }
            });

            ExerciseDialog(clock, menu, clock.SettingsMenuItem, false, "11:59", dialog =>
            {
                Assert.AreEqual(1, dialog.ThemeControl.SelectedIndex);
                AssertAppearance(clock, dialog, menu, true, 100);
            });
        });
    }

    [STATestMethod]
    public void DigitOpacityRemainsIndependentOfThemeAndTicks()
    {
        WithClock((clock, menu, provider) =>
        {
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "12:00", dialog =>
            {
                var slider = dialog.OpacityControl;
                Assert.IsTrue(slider.IsEnabled, "Digit opacity must be enabled.");
                Assert.IsTrue(slider.IsVisible);
                Assert.AreEqual(20.0, slider.Minimum);
                Assert.AreEqual(100.0, slider.Maximum);
                Assert.AreEqual(5.0, slider.TickFrequency);
                Assert.AreEqual(5.0, slider.SmallChange);
                Assert.AreEqual(5.0, slider.LargeChange);
                Assert.IsTrue(slider.IsSnapToTickEnabled);
                AssertOpacity(clock, dialog, menu, false, 100);

                slider.Value = 35;
                AssertOpacity(clock, dialog, menu, false, 35);
                dialog.ThemeControl.SelectedIndex = 1;
                AssertOpacity(clock, dialog, menu, true, 35);
                dialog.ThemeControl.SelectedIndex = 0;
                AssertOpacity(clock, dialog, menu, false, 35);
                dialog.ThemeControl.SelectedIndex = 1;
                AssertOpacity(clock, dialog, menu, true, 35);

                slider.Value = 20;
                AssertOpacity(clock, dialog, menu, true, 20);
                slider.Value = 100;
                AssertOpacity(clock, dialog, menu, true, 100);
                slider.Value = 36;
                AssertOpacity(clock, dialog, menu, true, 35);
                Assert.AreEqual("11:59", DisplayedTime(clock));
                provider.UtcNow = provider.UtcNow.AddSeconds(1);
            }, dialog => AssertOpacity(clock, dialog, menu, true, 35));

            ExerciseDialog(clock, menu, clock.SettingsMenuItem, false, "12:00", dialog =>
            {
                AssertOpacity(clock, dialog, menu, true, 35);
            });
        });
    }

    [STATestMethod]
    public void SizeChangesClockAndInputHostWhileSettingsIsOpen()
    {
        WithClock((clock, menu, provider) =>
        {
            nint visual = new WindowInteropHelper(clock).Handle;
            nint host = InputHost(visual);
            Rect initial = NativeBounds(visual);
            Rect enlarged = Rect.Empty;
            Rect[] cells = [];
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "08:08", dialog =>
            {
                var size = dialog.SizeControl;
                Assert.IsTrue(size.IsVisible);
                Assert.AreEqual(0, size.SelectedIndex);
                string[] labels = ["180 × 76", "270 × 114", "360 × 152"];
                Assert.AreEqual(labels.Length, size.Items.Count);
                for (int i = 0; i < labels.Length; i++)
                {
                    Assert.AreEqual(labels[i], ((ComboBoxItem)size.Items[i]).Content as string);
                }

                AssertClockSize(clock, dialog, host, initial, 180, 76);
                size.SelectedIndex = 1;
                Rect medium = AssertClockSize(clock, dialog, host, initial, 270, 114);
                size.SelectedIndex = 2;
                enlarged = AssertClockSize(clock, dialog, host, medium, 360, 152);
                cells = CellBounds(clock);
                provider.UtcNow = new DateTimeOffset(2026, 12, 16, 8, 8, 0, TimeSpan.Zero);
            }, dialog =>
            {
                Assert.AreEqual(2, dialog.SizeControl.SelectedIndex);
                Assert.AreEqual(enlarged, AssertClockSize(clock, dialog, host, enlarged, 360, 152));
                CollectionAssert.AreEqual(cells, CellBounds(clock));
            });
            Assert.AreEqual(enlarged, NativeBounds(visual));
            Assert.AreEqual(enlarged, NativeBounds(host));

            ExerciseDialog(clock, menu, clock.SettingsMenuItem, false, "08:08", dialog =>
            {
                Assert.AreEqual(2, dialog.SizeControl.SelectedIndex);
                Assert.AreEqual(enlarged, NativeBounds(visual));
                dialog.SizeControl.SelectedIndex = 0;
                Rect restored = AssertClockSize(clock, dialog, host, enlarged, 180, 76);
                Assert.AreEqual(initial.Size, restored.Size);
            });
            Assert.AreEqual(initial.Size, NativeBounds(visual).Size);
            Assert.AreEqual(NativeBounds(visual), NativeBounds(host));
        });
    }

    [STATestMethod]
    public void AlwaysOnTopChangesBothWindowsAndSurvivesDialogClose()
    {
        WithClock((clock, menu, provider) =>
        {
            nint visual = new WindowInteropHelper(clock).Handle;
            nint host = InputHost(visual);
            AssertTopmost(clock, host, true);
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "01:00", dialog =>
            {
                Assert.IsTrue(dialog.TopmostControl.IsVisible);
                Assert.IsTrue(dialog.TopmostControl.IsChecked is true);
                dialog.ThemeControl.SelectedIndex = 1;
                dialog.OpacityControl.Value = 35;
                dialog.TimeFormatControl.SelectedIndex = 1;
                dialog.SizeControl.SelectedIndex = 1;
                Rect bounds = NativeBounds(visual);
                foreach (bool enabled in new[] { false, true, false })
                {
                    dialog.TopmostControl.IsChecked = enabled;
                    AssertTopmost(clock, host, enabled);
                    Assert.AreEqual(bounds, NativeBounds(visual));
                    Assert.AreEqual(bounds, NativeBounds(host));
                    Assert.IsFalse(IsWindowEnabled(host));
                    Assert.IsFalse(IsWindowEnabled(visual));
                    Assert.IsTrue(IsWindowEnabled(new WindowInteropHelper(dialog).Handle));
                }

                provider.UtcNow = provider.UtcNow.AddHours(1).AddSeconds(1);
            }, dialog =>
            {
                AssertTopmost(clock, host, false);
                AssertOpacity(clock, dialog, menu, true, 35);
                Assert.AreEqual(1, dialog.TimeFormatControl.SelectedIndex);
                Assert.AreEqual(1, dialog.SizeControl.SelectedIndex);
            });
            AssertTopmost(clock, host, false);

            ExerciseDialog(clock, menu, clock.SettingsMenuItem, false, "01:00", dialog =>
            {
                Assert.IsTrue(dialog.TopmostControl.IsChecked is false);
                AssertTopmost(clock, host, false);
                dialog.TopmostControl.IsChecked = true;
                AssertTopmost(clock, host, true);
                AssertOpacity(clock, dialog, menu, true, 35);
                Assert.AreEqual(1, dialog.SizeControl.SelectedIndex);
                Assert.AreEqual(1, dialog.TimeFormatControl.SelectedIndex);
            });
            AssertTopmost(clock, host, true);
        });
    }

    [STATestMethod]
    public void SettingsMenuKeepsClockRunningAndRestoresCommandsAfterBothClosePaths()
    {
        var provider = new MutableTimeProvider(
            new DateTimeOffset(2026, 12, 15, 11, 59, 59, TimeSpan.Zero), TimeZoneInfo.Utc);
        var clock = new MainWindow(provider);
        bool closed = false;
        clock.Closed += (_, _) => closed = true;

        try
        {
            clock.Show();
            clock.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
            Assert.AreEqual("11:59", DisplayedTime(clock));
            Assert.IsFalse(clock.IsSettingsOpen);

            ContextMenu? menu = clock.ContextMenu;
            Assert.IsNotNull(menu);
            Assert.AreEqual(2, menu.Items.Count);
            var settings = menu.Items[0] as MenuItem;
            var exit = menu.Items[1] as MenuItem;
            Assert.IsNotNull(settings);
            Assert.IsNotNull(exit);
            Assert.AreEqual("Settings…", settings.Header as string);
            Assert.AreEqual("Exit", exit.Header as string);
            Assert.IsTrue(settings.IsEnabled);
            Assert.IsTrue(exit.IsEnabled);

            ExerciseDialog(clock, menu, settings, true, "12:00", _ =>
            {
                Assert.AreEqual("11:59", DisplayedTime(clock));
                provider.UtcNow = provider.UtcNow.AddSeconds(1);
            });
            Assert.AreEqual("12:00", DisplayedTime(clock));
            Assert.IsFalse(closed);
            AssertMenuRestored(clock, menu, settings, exit);

            ExerciseDialog(clock, menu, settings, false, "12:00");
            Assert.IsFalse(closed);
            AssertMenuRestored(clock, menu, settings, exit);
            Assert.IsTrue(exit.IsEnabled);
            exit.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, exit));
            Assert.IsTrue(closed, "Exit must close the main window.");
            Assert.IsFalse(clock.IsVisible);
        }
        finally
        {
            if (!closed)
            {
                clock.Close();
            }
        }
    }

    [STATestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void SettingsPreferencesRoundTripAfterDialogClose(bool useCloseButton)
    {
        using var profile = new TemporarySettingsProfile();
        var store = new RecordingStore(profile.SettingsPath);
        WithClock((clock, menu, _) =>
        {
            WaitForSave(clock);
            Assert.AreEqual("21:59", DisplayedTime(clock));
            Assert.AreEqual(1, store.Saves.Count);
            var initial = new SettingsStore(profile.SettingsPath).Load();
            Assert.AreEqual(SettingsReadStatus.Valid, initial.Status);
            Assert.AreEqual(WatchSettings.Default with { Placement = initial.Settings.Placement }, initial.Settings);
            Assert.AreEqual(initial.Settings, store.Saves[0]);
            AssertInitialPlacement(clock, initial.Settings.Placement);
            byte[] original = File.ReadAllBytes(profile.SettingsPath);
            nint host = InputHost(new WindowInteropHelper(clock).Handle);

            ExerciseDialog(clock, menu, clock.SettingsMenuItem, useCloseButton, "09:59", dialog =>
            {
                dialog.ThemeControl.SelectedIndex = 1;
                dialog.OpacityControl.Value = 35;
                dialog.TimeFormatControl.SelectedIndex = 1;
                dialog.TopmostControl.IsChecked = false;
                dialog.SizeControl.SelectedIndex = 1;
                AssertOpacity(clock, dialog, menu, true, 35);
                Assert.AreEqual("09:59", DisplayedTime(clock));
                AssertTopmost(clock, host, false);
            }, _ =>
            {
                Assert.AreEqual(1, store.Saves.Count);
                CollectionAssert.AreEqual(original, File.ReadAllBytes(profile.SettingsPath));
            });

            WaitForSave(clock);
            Assert.AreEqual(2, store.Saves.Count);
            var saved = new SettingsStore(profile.SettingsPath).Load();
            Assert.AreEqual(SettingsReadStatus.Valid, saved.Status);
            Assert.AreEqual(new WatchSettings("Dark", 35, "12-hour", false, saved.Settings.Placement, 270, 114),
                saved.Settings);
            Assert.AreEqual(saved.Settings, store.Saves[1]);
        }, store, 21);

        WithClock((clock, menu, _) =>
        {
            WaitForSave(clock);
            Assert.AreEqual("09:59", DisplayedTime(clock));
            Assert.AreEqual(1, clock.ClockSizeIndex);
            Assert.AreEqual(new Size(270, 114), clock.RequestedClockSize);
            AssertTopmost(clock, InputHost(new WindowInteropHelper(clock).Handle), false);
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, useCloseButton, "09:59", dialog =>
            {
                AssertOpacity(clock, dialog, menu, true, 35);
                Assert.AreEqual(1, dialog.TimeFormatControl.SelectedIndex);
                Assert.IsTrue(dialog.TopmostControl.IsChecked is false);
                Assert.AreEqual(1, dialog.SizeControl.SelectedIndex);
            });
            WaitForSave(clock);
        }, new SettingsStore(profile.SettingsPath), 21);
    }

    [STATestMethod]
    [DataRow("{", false, 100, "21:59", true)]
    [DataRow("{\"theme\":\"Unknown\",\"digitOpacity\":33,\"timeFormat\":\"12-hour\",\"alwaysOnTop\":false,\"sizeIndex\":2}", false, 35, "09:59", false)]
    [DataRow("{\"theme\":\"Dark\",\"digitOpacity\":10}", true, 100, "21:59", true)]
    public void StartupRepairsSettingsBeforeExit(string json, bool dark, int opacity, string time, bool topmost)
    {
        using var profile = new TemporarySettingsProfile();
        File.WriteAllText(profile.SettingsPath, json);
        WithClock((clock, _, _) =>
        {
            WaitForSave(clock);
            Assert.IsFalse(clock.HasSaveError);
            Assert.IsFalse(clock.IsSaveNoticeVisible);
            Assert.AreEqual(0, clock.SaveNoticeCount);
            Assert.AreEqual(dark, clock.UseDarkTheme);
            Assert.AreEqual(opacity, clock.DigitOpacityPercent);
            Assert.AreEqual(time, DisplayedTime(clock));
            Assert.AreEqual(topmost, clock.Topmost);
            Assert.AreEqual(0, clock.ClockSizeIndex);
            var repaired = new SettingsStore(profile.SettingsPath).Load();
            Assert.AreEqual(SettingsReadStatus.Valid, repaired.Status);
            Assert.AreEqual(new WatchSettings(dark ? "Dark" : "Light", opacity,
                time == "09:59" ? "12-hour" : "24-hour", topmost, repaired.Settings.Placement), repaired.Settings);
            AssertInitialPlacement(clock, repaired.Settings.Placement);
            profile.AssertOnlySettingsFile();
        }, new SettingsStore(profile.SettingsPath), 21);
    }

    [STATestMethod]
    public void UnavailableAtStartupPreservesDiskPreferencesWhenUserChangesOpacity()
    {
        using var profile = new TemporarySettingsProfile();
        File.WriteAllText(profile.SettingsPath,
            """{"theme":"Dark","digitOpacity":60,"timeFormat":"12-hour","alwaysOnTop":false,"widthDip":300.25,"heightDip":140.5}""");
        byte[] original = File.ReadAllBytes(profile.SettingsPath);
        var store = new RecordingStore(profile.SettingsPath);
        using var locked = File.Open(profile.SettingsPath, FileMode.Open, FileAccess.Read, FileShare.None);
        WithClock((clock, menu, _) =>
        {
            WaitForSave(clock);
            Assert.AreEqual(0, store.Saves.Count);
            Assert.AreEqual("21:59", DisplayedTime(clock));
            Assert.IsFalse(clock.UseDarkTheme);
            Assert.AreEqual(100, clock.DigitOpacityPercent);
            Assert.IsTrue(clock.Topmost);
            Assert.AreEqual(new Size(180, 76), clock.RequestedClockSize);
            Assert.AreEqual(0, clock.ClockSizeIndex);
            locked.Dispose();
            CollectionAssert.AreEqual(original, File.ReadAllBytes(profile.SettingsPath));
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "21:59", dialog =>
            {
                dialog.OpacityControl.Value = 35;
                Assert.AreEqual(35, clock.DigitOpacityPercent);
            });
            WaitForSave(clock);
            var merged = new SettingsStore(profile.SettingsPath).Load();
            Assert.AreEqual(SettingsReadStatus.Valid, merged.Status);
            Assert.AreEqual(new WatchSettings("Dark", 35, "12-hour", false, merged.Settings.Placement, 300.25, 140.5),
                merged.Settings);
            Assert.IsTrue(clock.UseDarkTheme);
            Assert.AreEqual(35, clock.DigitOpacityPercent);
            Assert.AreEqual("09:59", DisplayedTime(clock));
            Assert.IsFalse(clock.Topmost);
            Assert.AreEqual(new Size(300.25, 140.5), clock.RequestedClockSize);
            Assert.AreEqual(-1, clock.ClockSizeIndex);
            Assert.AreEqual(1, store.Saves.Count);
        }, store, 21);
    }

    [STATestMethod]
    public void UnavailableLocalSizeChangeMergesWithDiskAfterReload()
    {
        using var profile = new TemporarySettingsProfile();
        WithClock((clock, _, _) => WaitForSave(clock), new SettingsStore(profile.SettingsPath));
        WatchSettings baseSettings = new SettingsStore(profile.SettingsPath).Load().Settings;
        WatchSettings disk = baseSettings with
        {
            Theme = "Dark", DigitOpacity = 60, TimeFormat = "12-hour", AlwaysOnTop = false,
            WidthDip = 300.25, HeightDip = 140.5
        };
        var seedStore = new SettingsStore(profile.SettingsPath);
        Assert.AreEqual(SettingsReadStatus.Valid, seedStore.Load().Status);
        seedStore.SaveAsync(disk).GetAwaiter().GetResult();
        byte[] original = File.ReadAllBytes(profile.SettingsPath);
        var store = new RecordingStore(profile.SettingsPath);
        using var locked = File.Open(profile.SettingsPath, FileMode.Open, FileAccess.Read, FileShare.None);
        WithClock((clock, menu, _) =>
        {
            WaitForSave(clock);
            Assert.AreEqual(0, store.Saves.Count);
            Assert.AreEqual(new Size(180, 76), clock.RequestedClockSize);
            locked.Dispose();
            CollectionAssert.AreEqual(original, File.ReadAllBytes(profile.SettingsPath));
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "21:59", dialog =>
            {
                dialog.SizeControl.SelectedIndex = 1;
                Assert.AreEqual(new Size(270, 114), clock.RequestedClockSize);
            });
            WaitForSave(clock);
            var merged = new SettingsStore(profile.SettingsPath).Load();
            Assert.AreEqual(SettingsReadStatus.Valid, merged.Status);
            Assert.AreEqual(disk with { Placement = merged.Settings.Placement, WidthDip = 270, HeightDip = 114 },
                merged.Settings);
            Assert.IsTrue(clock.UseDarkTheme);
            Assert.AreEqual(60, clock.DigitOpacityPercent);
            Assert.IsTrue(clock.Use12Hour);
            Assert.IsFalse(clock.Topmost);
            Assert.AreEqual(new Size(270, 114), clock.RequestedClockSize);
            Assert.AreEqual(1, clock.ClockSizeIndex);
            Assert.AreEqual(1, store.Saves.Count);
        }, store, 21);
    }

    [STATestMethod]
    public void SettingsSaveRetriesLatestSnapshot()
    {
        using var profile = new TemporarySettingsProfile();
        var store = new RecordingStore(profile.SettingsPath);
        WithClock((clock, menu, provider) =>
        {
            WaitForSave(clock);
            WatchSettings initial = store.Saves.Single();
            store.FailNext();
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "21:59", dialog =>
            {
                dialog.ThemeControl.SelectedIndex = 1;
                dialog.OpacityControl.Value = 60;
            });
            WaitForSave(clock);
            Assert.AreEqual(2, store.Saves.Count);
            Assert.AreEqual(initial with { Theme = "Dark", DigitOpacity = 60 }, store.Saves[1]);
            Assert.AreEqual(initial, new SettingsStore(profile.SettingsPath).Load().Settings);
            Assert.IsTrue(clock.HasSaveError);
            Assert.IsTrue(clock.IsSaveNoticeVisible);
            Assert.AreEqual(1, clock.SaveNoticeCount);
            AssertMenuRestored(clock, menu, clock.SettingsMenuItem, clock.ExitMenuItem);

            ExerciseDialog(clock, menu, clock.SettingsMenuItem, false, "10:00", dialog =>
            {
                AssertOpacity(clock, dialog, menu, true, 60);
                dialog.OpacityControl.Value = 35;
                dialog.TimeFormatControl.SelectedIndex = 1;
                dialog.TopmostControl.IsChecked = false;
                provider.UtcNow = provider.UtcNow.AddSeconds(1);
            }, _ => Assert.AreEqual(2, store.Saves.Count));
            WaitForSave(clock);
            var latest = new WatchSettings("Dark", 35, "12-hour", false, initial.Placement);
            Assert.AreEqual(3, store.Saves.Count);
            Assert.AreEqual(latest, store.Saves[2]);
            Assert.AreEqual(latest, new SettingsStore(profile.SettingsPath).Load().Settings);
            Assert.IsFalse(clock.HasSaveError);
            Assert.IsFalse(clock.IsSaveNoticeVisible);
            Assert.AreEqual(1, clock.SaveNoticeCount);
        }, store, 21);
        Assert.AreEqual(3, store.Saves.Count);
    }

    [STATestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ExitWaitsForSettingsWrite(bool newerChanges)
    {
        using var profile = new TemporarySettingsProfile();
        var store = new RecordingStore(profile.SettingsPath);
        WithClock((clock, menu, _) =>
        {
            WaitForSave(clock);
            WatchSettings initial = store.Saves.Single();
            var first = store.DelayNext();
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "21:59", dialog =>
                dialog.ThemeControl.SelectedIndex = 1);
            WaitUntil(clock, () => store.Saves.Count == 2, "First write did not start.");
            WatchSettings older = initial with { Theme = "Dark" };
            Assert.AreEqual(older, store.Saves[1]);
            TaskCompletionSource? last = null;
            if (newerChanges)
            {
                last = store.DelayNext();
                ExerciseDialog(clock, menu, clock.SettingsMenuItem, false, "21:59", dialog =>
                    dialog.OpacityControl.Value = 60);
                ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "09:59", dialog =>
                {
                    dialog.OpacityControl.Value = 35;
                    dialog.TimeFormatControl.SelectedIndex = 1;
                    dialog.TopmostControl.IsChecked = false;
                });
            }

            int closed = 0;
            clock.Closed += (_, _) => closed++;
            RequestExit(clock);
            RequestExit(clock);
            clock.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            Assert.AreEqual(0, closed);
            Assert.IsTrue(clock.IsVisible);
            Assert.IsFalse(clock.PendingSave.IsCompleted);
            Assert.AreEqual(2, store.Saves.Count);
            Assert.AreEqual(initial, new SettingsStore(profile.SettingsPath).Load().Settings);
            first.SetResult();
            WatchSettings expected = older;
            if (last is not null)
            {
                WaitUntil(clock, () => store.Saves.Count == 3, "Latest write did not start.");
                Assert.AreEqual(older, new SettingsStore(profile.SettingsPath).Load().Settings);
                expected = new WatchSettings("Dark", 35, "12-hour", false, initial.Placement);
                Assert.AreEqual(expected, store.Saves[2]);
                Assert.AreEqual(0, closed);
                Assert.IsFalse(clock.PendingSave.IsCompleted);
                last.SetResult();
            }

            WaitForSave(clock);
            WaitUntil(clock, () => closed == 1, "Exit did not close the clock.");
            Assert.IsFalse(clock.IsVisible);
            Assert.AreEqual(newerChanges ? 3 : 2, store.Saves.Count);
            Assert.AreEqual(expected, new SettingsStore(profile.SettingsPath).Load().Settings);
            Assert.AreEqual(0, clock.SaveNoticeCount);
        }, store, 21);
    }

    [STATestMethod]
    public void ReleasedDragPersistsClampedPlacement()
    {
        const uint WM_LBUTTONDOWN = 0x0201;
        const uint WM_MOUSEMOVE = 0x0200;
        const uint WM_LBUTTONUP = 0x0202;
        const uint WM_CAPTURECHANGED = 0x0215;
        using var profile = new TemporarySettingsProfile();
        var store = new RecordingStore(profile.SettingsPath);
        Rect released = Rect.Empty;
        Size initialSize = Size.Empty;
        Size resizedSize = Size.Empty;
        WithClock((clock, _, _) =>
        {
            WaitForSave(clock);
            nint visual = new WindowInteropHelper(clock).Handle;
            nint host = InputHost(visual);
            initialSize = NativeBounds(visual).Size;
            clock.SetClockSize(1, null);
            WaitForSave(clock);
            Rect start = NativeBounds(visual);
            resizedSize = start.Size;
            Assert.AreNotEqual(initialSize, start.Size);
            Assert.AreEqual(new Size(270, 114), clock.RequestedClockSize);
            Assert.AreEqual(270, store.Saves[^1].WidthDip);
            Assert.AreEqual(114, store.Saves[^1].HeightDip);
            Rect work = WindowPlacement.GetWorkArea(start);
            int writes = store.Saves.Count;
            byte[] original = File.ReadAllBytes(profile.SettingsPath);
            var pointer = new Point(start.Right - 8, start.Bottom - 8);
            clock.PointerProvider = () => pointer;
            SendMessageW(host, WM_LBUTTONDOWN, 1, 0);
            pointer = new Point(work.Right + 4, work.Bottom + 4);
            SendMessageW(host, WM_MOUSEMOVE, 1, 0);
            Rect moving = NativeBounds(visual);
            Assert.IsFalse(work.Contains(moving));
            Assert.AreEqual(moving, NativeBounds(host));
            Assert.IsTrue(clock.PendingSave.IsCompleted);
            Assert.AreEqual(writes, store.Saves.Count);
            CollectionAssert.AreEqual(original, File.ReadAllBytes(profile.SettingsPath));

            SendMessageW(host, WM_LBUTTONUP, 0, 0);
            SendMessageW(host, WM_CAPTURECHANGED, 0, 0);
            WaitForSave(clock);
            released = NativeBounds(visual);
            Assert.AreEqual(released, NativeBounds(host));
            Assert.IsTrue(work.Contains(released));
            Assert.AreEqual(work.BottomRight, released.BottomRight);
            Assert.AreEqual(start.Size, released.Size);
            Assert.AreEqual(writes + 1, store.Saves.Count);
            var saved = new SettingsStore(profile.SettingsPath).Load();
            Assert.AreEqual(SettingsReadStatus.Valid, saved.Status);
            Assert.AreEqual(store.Saves[^1], saved.Settings);
            Assert.AreEqual(new SettingsPlacement(store.Saves[0].Placement.MonitorId, "Right", "Bottom",
                0, 0, (int)released.Right, (int)released.Bottom), saved.Settings.Placement);
            Assert.AreEqual(270d, saved.Settings.WidthDip);
            Assert.AreEqual(114d, saved.Settings.HeightDip);
            Assert.AreEqual(clock.RequestedClockSize.Width, saved.Settings.WidthDip);
            Assert.AreEqual(clock.RequestedClockSize.Height, saved.Settings.HeightDip);
        }, store);

        WithClock((clock, _, _) =>
        {
            WaitForSave(clock);
            nint visual = new WindowInteropHelper(clock).Handle;
            Rect restored = NativeBounds(visual);
            Assert.AreEqual(1, clock.ClockSizeIndex);
            Assert.AreEqual(new Size(270, 114), clock.RequestedClockSize);
            Assert.AreEqual(resizedSize, restored.Size);
            Assert.AreNotEqual(initialSize, restored.Size);
            Assert.AreEqual(released.BottomRight, restored.BottomRight);
            Assert.AreEqual(restored, NativeBounds(InputHost(visual)));
        }, new SettingsStore(profile.SettingsPath));
    }

    [STATestMethod]
    public void MissingStartupMonitorIsReplacedImmediately()
    {
        using var profile = new TemporarySettingsProfile();
        var store = new RecordingStore(profile.SettingsPath);
        ClockMonitor primary = WindowPlacement.GetMonitors().Single(m => m.IsPrimary);
        var replacement = primary with { Id = "replacement" };
        WithClock((clock, _, _) => WaitForSave(clock), store, monitors: () => [primary]);
        Assert.AreEqual(primary.Id, store.Saves.Single().Placement.MonitorId);
        WithClock((clock, _, _) =>
        {
            WaitForSave(clock);
            nint visual = new WindowInteropHelper(clock).Handle;
            Rect bounds = NativeBounds(visual);
            Assert.IsTrue(replacement.WorkArea.Contains(bounds));
            Assert.AreEqual(bounds, NativeBounds(InputHost(visual)));
            Assert.AreEqual(2, store.Saves.Count);
            Assert.AreEqual(WindowPlacement.CapturePlacement(bounds, replacement), store.Saves[1].Placement);
            Assert.AreEqual(store.Saves[1], new SettingsStore(profile.SettingsPath).Load().Settings);
        }, store, monitors: () => [replacement]);
    }

    [STATestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AppliesMonitorRemovalWhileSettingsOpen(bool delayOlderWrite)
    {
        using var profile = new TemporarySettingsProfile();
        var store = new RecordingStore(profile.SettingsPath);
        ClockMonitor original = WindowPlacement.GetMonitors().Single(m => m.IsPrimary);
        var replacement = original with { Id = "replacement" };
        ClockMonitor[] monitors = [original];
        WithClock((clock, menu, _) =>
        {
            WaitForSave(clock);
            WatchSettings initial = store.Saves.Single();
            Assert.AreEqual(original.Id, initial.Placement.MonitorId);
            TaskCompletionSource? older = null;
            if (delayOlderWrite)
            {
                older = store.DelayNext();
                ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "21:59", dialog =>
                    dialog.OpacityControl.Value = 60);
                WaitUntil(clock, () => store.Saves.Count == 2, "Older write did not start.");
            }

            int writes = store.Saves.Count;
            nint visual = new WindowInteropHelper(clock).Handle;
            Size sessionSize = Size.Empty;
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, null, "09:59", dialog =>
            {
                dialog.ThemeControl.SelectedIndex = 1;
                dialog.OpacityControl.Value = 35;
                dialog.TimeFormatControl.SelectedIndex = 1;
                dialog.TopmostControl.IsChecked = false;
                dialog.SizeControl.SelectedIndex = 1;
                sessionSize = NativeBounds(visual).Size;
            }, _ =>
            {
                monitors = [replacement];
                clock.QueueDisplayUpdate();
                clock.QueueDisplayUpdate();
            });
            clock.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            if (older is not null)
            {
                Assert.AreEqual(writes, store.Saves.Count);
                Assert.AreEqual(initial, new SettingsStore(profile.SettingsPath).Load().Settings);
                older.SetResult();
            }

            WaitForSave(clock);
            Rect moved = NativeBounds(visual);
            Assert.IsTrue(replacement.WorkArea.Contains(moved));
            Assert.AreEqual(sessionSize, moved.Size);
            Assert.AreEqual(moved, NativeBounds(InputHost(visual)));
            var expected = new WatchSettings("Dark", 35, "12-hour", false,
                WindowPlacement.CapturePlacement(moved, replacement), 270, 114);
            Assert.AreEqual(writes + 1, store.Saves.Count);
            Assert.AreEqual(expected, store.Saves[^1]);
            Assert.AreEqual(expected, new SettingsStore(profile.SettingsPath).Load().Settings);

            monitors = [original, replacement];
            clock.QueueDisplayUpdate();
            WaitForSave(clock);
            Assert.AreEqual(moved, NativeBounds(visual));
            Assert.AreEqual(moved, NativeBounds(InputHost(visual)));
            Assert.AreEqual(writes + 1, store.Saves.Count);
            Assert.AreEqual(expected, new SettingsStore(profile.SettingsPath).Load().Settings);
        }, store, 21, () => monitors);
    }

    [STATestMethod]
    public void NestedDisplayUpdateUsesLatestMonitorWithoutDuplicateWrite()
    {
        using var profile = new TemporarySettingsProfile();
        var store = new RecordingStore(profile.SettingsPath);
        WithClock((clock, _, _) =>
        {
            WaitForSave(clock);
            nint visual = new WindowInteropHelper(clock).Handle;
            var original = WindowPlacement.GetMonitors().Single(m => m.Id == store.Saves.Single().Placement.MonitorId);
            var latest = original with { Id = "latest" };
            bool nested = false;
            clock.MonitorProvider = () =>
            {
                if (nested)
                {
                    return [latest];
                }

                nested = true;
                clock.QueueDisplayUpdate();
                return [original];
            };
            clock.QueueDisplayUpdate();
            WaitForSave(clock);
            Rect bounds = NativeBounds(visual);
            Assert.AreEqual(bounds, NativeBounds(InputHost(visual)));
            Assert.IsTrue(latest.WorkArea.Contains(bounds));
            Assert.AreEqual(2, store.Saves.Count);
            Assert.AreEqual(WindowPlacement.CapturePlacement(bounds, latest), store.Saves[1].Placement);
            Assert.AreEqual(store.Saves[1], new SettingsStore(profile.SettingsPath).Load().Settings);
        }, store);
    }

    [STATestMethod]
    public void CleanExitDoesNotRewriteSettings()
    {
        using var profile = new TemporarySettingsProfile();
        WithClock((clock, _, _) => WaitForSave(clock), new SettingsStore(profile.SettingsPath));
        var store = new RecordingStore(profile.SettingsPath);
        WithClock((clock, _, _) =>
        {
            WaitForSave(clock);
            bool closed = false;
            clock.Closed += (_, _) => closed = true;
            RequestExit(clock);
            Assert.IsTrue(closed);
            Assert.IsFalse(clock.IsVisible);
        }, store);
        Assert.AreEqual(0, store.Saves.Count);
    }

    [STATestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ExitRetriesFailedWriteOnceWithoutAnotherNotice(bool failureBeforeExit)
    {
        using var profile = new TemporarySettingsProfile();
        var store = new RecordingStore(profile.SettingsPath);
        WithClock((clock, menu, _) =>
        {
            WaitForSave(clock);
            WatchSettings initial = store.Saves.Single();
            var first = store.DelayNext();
            store.FailNext();
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "11:59", dialog =>
                dialog.OpacityControl.Value = 35);
            WaitUntil(clock, () => store.Saves.Count == 2, "Write did not start.");
            if (failureBeforeExit)
            {
                first.SetException(new IOException("Write failed before Exit."));
                WaitForSave(clock);
                Assert.AreEqual(2, store.Saves.Count);
                Assert.IsTrue(clock.HasSaveError);
                Assert.AreEqual(1, clock.SaveNoticeCount);
            }

            bool closed = false;
            clock.Closed += (_, _) => closed = true;
            RequestExit(clock);
            if (!failureBeforeExit)
            {
                Assert.IsFalse(closed);
                first.SetException(new IOException("Write failed during Exit."));
            }

            WaitForSave(clock);
            WaitUntil(clock, () => closed, "Exit did not finish after the final failure.");
            Assert.AreEqual(3, store.Saves.Count);
            Assert.AreEqual(initial with { DigitOpacity = 35 }, store.Saves[1]);
            Assert.AreEqual(store.Saves[1], store.Saves[2]);
            Assert.AreEqual(initial, new SettingsStore(profile.SettingsPath).Load().Settings);
            Assert.AreEqual(failureBeforeExit ? 1 : 0, clock.SaveNoticeCount);
            Assert.IsFalse(clock.IsSaveNoticeVisible);
            Assert.IsFalse(clock.IsVisible);
        }, store);
    }

    [STATestMethod]
    public void SettingsSaveWarningFollowsFailureEpisode()
    {
        using var profile = new TemporarySettingsProfile();
        var store = new RecordingStore(profile.SettingsPath);
        WithClock((clock, menu, provider) =>
        {
            WaitForSave(clock);
            var first = store.DelayNext();
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "09:59", dialog =>
            {
                Assert.IsFalse(FindElement<TextBlock>(dialog, "SaveWarning").IsVisible);
                dialog.ThemeControl.SelectedIndex = 1;
                dialog.OpacityControl.Value = 35;
                dialog.TimeFormatControl.SelectedIndex = 1;
                dialog.TopmostControl.IsChecked = false;
            });
            WaitUntil(clock, () => store.Saves.Count == 2, "Write did not start.");
            nint active = GetActiveWindow();
            first.SetException(new IOException("First failure."));
            WaitForSave(clock);
            Assert.AreEqual(active, GetActiveWindow());
            Assert.IsTrue(clock.HasSaveError);
            Assert.IsTrue(clock.IsSaveNoticeVisible);
            Assert.AreEqual(1, clock.SaveNoticeCount);
            var elapsed = Stopwatch.StartNew();
            WaitUntil(clock, () => !clock.IsSaveNoticeVisible, "Notice did not expire.", 7);
            Assert.IsTrue(elapsed.Elapsed >= TimeSpan.FromSeconds(4.5), "Notice disappeared too early.");
            Assert.IsTrue(clock.HasSaveError);
            Assert.AreEqual(2, store.Saves.Count);

            store.FailNext();
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, false, "10:00", dialog =>
            {
                AssertSaveWarning(dialog);
                provider.UtcNow = provider.UtcNow.AddSeconds(1);
            });
            WaitForSave(clock);
            Assert.AreEqual(3, store.Saves.Count);
            Assert.AreEqual(store.Saves[1], store.Saves[2]);
            Assert.AreEqual(1, clock.SaveNoticeCount);
            Assert.IsFalse(clock.IsSaveNoticeVisible);
            Assert.IsTrue(clock.HasSaveError);
            Assert.AreEqual("10:00", DisplayedTime(clock));

            var retry = store.DelayNext();
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "10:00", dialog =>
            {
                AssertSaveWarning(dialog);
                AssertOpacity(clock, dialog, menu, true, 35);
                Assert.AreEqual(1, dialog.TimeFormatControl.SelectedIndex);
                Assert.IsTrue(dialog.TopmostControl.IsChecked is false);
            });
            WaitUntil(clock, () => store.Saves.Count == 4, "Unchanged Settings did not retry.");
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, false, "10:00", beforeClose: dialog =>
            {
                AssertSaveWarning(dialog);
                retry.SetResult();
                WaitForSave(clock);
                Assert.IsFalse(FindElement<TextBlock>(dialog, "SaveWarning").IsVisible);
                Assert.IsFalse(clock.HasSaveError);
                Assert.IsFalse(clock.IsSaveNoticeVisible);
            });
            WaitForSave(clock);
            Assert.AreEqual(4, store.Saves.Count);
            Assert.AreEqual(store.Saves[1], new SettingsStore(profile.SettingsPath).Load().Settings);

            store.FailNext();
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "10:00", dialog =>
                dialog.OpacityControl.Value = 55);
            WaitForSave(clock);
            Assert.IsTrue(clock.IsSaveNoticeVisible);
            Assert.AreEqual(2, clock.SaveNoticeCount);
            store.FailNext();
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, false, "10:00", AssertSaveWarning);
            WaitForSave(clock);
            Assert.AreEqual(6, store.Saves.Count);
            Assert.IsTrue(clock.HasSaveError);
            Assert.AreEqual(2, clock.SaveNoticeCount);
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "10:00", AssertSaveWarning);
            WaitForSave(clock);
            Assert.AreEqual(7, store.Saves.Count);
            Assert.IsFalse(clock.HasSaveError);
            Assert.IsFalse(clock.IsSaveNoticeVisible);
            Assert.AreEqual(2, clock.SaveNoticeCount);
        }, store, 21);
    }

    [STATestMethod]
    public void FailedStartupRepairShowsOneNoticeAndRetriesOnClose()
    {
        using var profile = new TemporarySettingsProfile();
        File.WriteAllText(profile.SettingsPath, "{");
        var store = new RecordingStore(profile.SettingsPath);
        store.FailNext();
        WithClock((clock, menu, _) =>
        {
            WaitForSave(clock);
            Assert.AreEqual(1, store.Saves.Count);
            Assert.IsTrue(clock.HasSaveError);
            Assert.IsTrue(clock.IsSaveNoticeVisible);
            Assert.AreEqual(1, clock.SaveNoticeCount);
            Assert.AreEqual("{", File.ReadAllText(profile.SettingsPath));
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "11:59", AssertSaveWarning);
            WaitForSave(clock);
            Assert.AreEqual(2, store.Saves.Count);
            Assert.IsFalse(clock.HasSaveError);
            Assert.IsFalse(clock.IsSaveNoticeVisible);
            Assert.AreEqual(1, clock.SaveNoticeCount);
            Assert.AreEqual(SettingsReadStatus.Valid, new SettingsStore(profile.SettingsPath).Load().Status);
        }, store);
    }

    [STATestMethod]
    public void RestoredNonPresetSizeIsExactAndSizeControlHasNoFalseSelection()
    {
        using var profile = new TemporarySettingsProfile();
        WithClock((clock, _, _) => WaitForSave(clock), new SettingsStore(profile.SettingsPath));
        SeedSettings(profile.SettingsPath, WatchSettings.Default with
        {
            WidthDip = 301.25, HeightDip = 127.5
        });
        byte[] seeded = File.ReadAllBytes(profile.SettingsPath);
        var store = new RecordingStore(profile.SettingsPath);
        WithClock((clock, menu, _) =>
        {
            WaitForSave(clock);
            Assert.AreEqual(0, store.Saves.Count);
            Assert.AreEqual(-1, clock.ClockSizeIndex);
            Assert.AreEqual(new Size(301.25, 127.5), clock.RequestedClockSize);
            nint visual = new WindowInteropHelper(clock).Handle;
            Rect before = NativeBounds(visual);
            double scale = WindowPlacement.GetScale(visual);
            Assert.AreEqual(301.25 * scale, before.Width, 1.0);
            Assert.AreEqual(127.5 * scale, before.Height, 1.0);
            Assert.AreEqual(before, NativeBounds(InputHost(visual)));
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "21:59", dialog =>
            {
                Assert.AreEqual(-1, dialog.SizeControl.SelectedIndex);
                Assert.AreEqual(3, dialog.SizeControl.Items.Count);
                Assert.AreEqual("180 × 76", ((ComboBoxItem)dialog.SizeControl.Items[0]).Content as string);
                Assert.AreEqual("270 × 114", ((ComboBoxItem)dialog.SizeControl.Items[1]).Content as string);
                Assert.AreEqual("360 × 152", ((ComboBoxItem)dialog.SizeControl.Items[2]).Content as string);
                dialog.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
                clock.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
                Assert.AreEqual(new Size(301.25, 127.5), clock.RequestedClockSize);
                Assert.AreEqual(before, NativeBounds(visual));
            });
            WaitForSave(clock);
            Assert.AreEqual(-1, clock.ClockSizeIndex);
            Assert.AreEqual(new Size(301.25, 127.5), clock.RequestedClockSize);
            Assert.AreEqual(before, NativeBounds(visual));
            CollectionAssert.AreEqual(seeded, File.ReadAllBytes(profile.SettingsPath));
            Assert.AreEqual(0, store.Saves.Count);
        }, store, 21);
        Assert.AreEqual(0, store.Saves.Count);
        CollectionAssert.AreEqual(seeded, File.ReadAllBytes(profile.SettingsPath));
    }

    [STATestMethod]
    public void ExitAndRelaunchRestoreBothSavedDimensionsAtSameDpi()
    {
        using var profile = new TemporarySettingsProfile();
        var store = new RecordingStore(profile.SettingsPath);
        WithClock((clock, menu, _) =>
        {
            WaitForSave(clock);
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "21:59", dialog =>
            {
                dialog.SizeControl.SelectedIndex = 2;
                Assert.AreEqual(new Size(360, 152), clock.RequestedClockSize);
                Assert.AreEqual(2, clock.ClockSizeIndex);
            });
            WaitForSave(clock);
            var saved = new SettingsStore(profile.SettingsPath).Load();
            Assert.AreEqual(SettingsReadStatus.Valid, saved.Status);
            Assert.AreEqual(360d, saved.Settings.WidthDip);
            Assert.AreEqual(152d, saved.Settings.HeightDip);
            byte[] beforeExit = File.ReadAllBytes(profile.SettingsPath);
            RequestExit(clock);
            Assert.IsFalse(clock.IsVisible);
            CollectionAssert.AreEqual(beforeExit, File.ReadAllBytes(profile.SettingsPath));
        }, store, 21);

        WithClock((clock, menu, _) =>
        {
            WaitForSave(clock);
            Assert.AreEqual(2, clock.ClockSizeIndex);
            Assert.AreEqual(new Size(360, 152), clock.RequestedClockSize);
            nint visual = new WindowInteropHelper(clock).Handle;
            double scale = WindowPlacement.GetScale(visual);
            Rect bounds = NativeBounds(visual);
            Assert.AreEqual(360 * scale, bounds.Width, 1.0);
            Assert.AreEqual(152 * scale, bounds.Height, 1.0);
            Assert.AreEqual(bounds, NativeBounds(InputHost(visual)));
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "21:59", dialog =>
                Assert.AreEqual(2, dialog.SizeControl.SelectedIndex));
        }, new SettingsStore(profile.SettingsPath), 21);
    }

    [STATestMethod]
    public void ClosingClockWithOpenSettingsPersistsSelectedSize()
    {
        using var profile = new TemporarySettingsProfile();
        var store = new RecordingStore(profile.SettingsPath);
        WithClock((clock, menu, _) =>
        {
            WaitForSave(clock);
            byte[] original = File.ReadAllBytes(profile.SettingsPath);
            ExceptionDispatchInfo? failure = null;
            bool applied = false;
            SettingsWindow? dialog = null;
            var poll = new DispatcherTimer(DispatcherPriority.Background, clock.Dispatcher)
            {
                Interval = TimeSpan.FromMilliseconds(25)
            };
            var timeout = new DispatcherTimer(DispatcherPriority.Send, clock.Dispatcher)
            {
                Interval = TimeSpan.FromSeconds(5)
            };
            poll.Tick += (_, _) =>
            {
                try
                {
                    if (applied)
                    {
                        return;
                    }

                    dialog ??= clock.OwnedWindows.OfType<SettingsWindow>().SingleOrDefault();
                    if (dialog is null || !dialog.IsLoaded || !dialog.IsVisible)
                    {
                        return;
                    }

                    applied = true;
                    poll.Stop();
                    dialog.SizeControl.SelectedIndex = 1;
                    Assert.AreEqual(new Size(270, 114), clock.RequestedClockSize);
                    Assert.AreEqual(1, clock.ClockSizeIndex);
                    Assert.AreEqual(1, store.Saves.Count);
                    CollectionAssert.AreEqual(original, File.ReadAllBytes(profile.SettingsPath));
                    clock.Close();
                }
                catch (Exception exception)
                {
                    poll.Stop();
                    failure = ExceptionDispatchInfo.Capture(exception);
                    timeout.Stop();
                    if (dialog is { IsVisible: true })
                    {
                        dialog.Close();
                    }

                    if (clock.IsVisible)
                    {
                        clock.Close();
                    }
                }
            };
            timeout.Tick += (_, _) =>
            {
                timeout.Stop();
                poll.Stop();
                failure ??= ExceptionDispatchInfo.Capture(
                    new TimeoutException("Closing the clock with Settings open did not finish."));
                if (dialog is { IsVisible: true })
                {
                    dialog.Close();
                }

                if (clock.IsVisible)
                {
                    clock.Close();
                }
            };
            try
            {
                poll.Start();
                timeout.Start();
                clock.SettingsMenuItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, clock.SettingsMenuItem));
                failure?.Throw();
                Assert.IsTrue(applied, "The Settings dialog was never opened.");
                WaitUntil(clock, () => !clock.IsVisible, "Clock did not close after saving the selected size.");
                WaitForSave(clock);
            }
            finally
            {
                poll.Stop();
                timeout.Stop();
                if (dialog is { IsVisible: true })
                {
                    dialog.Close();
                }
            }

            Assert.IsFalse(clock.HasSaveError);
            var saved = new SettingsStore(profile.SettingsPath).Load();
            Assert.AreEqual(SettingsReadStatus.Valid, saved.Status);
            Assert.AreEqual(270d, saved.Settings.WidthDip);
            Assert.AreEqual(114d, saved.Settings.HeightDip);
            Assert.AreEqual(2, store.Saves.Count);
            Assert.AreEqual(saved.Settings, store.Saves[^1]);
            Assert.AreEqual(180d, store.Saves[0].WidthDip);
            Assert.AreEqual(76d, store.Saves[0].HeightDip);
        }, store, 21);
    }

    [STATestMethod]
    [DataRow("")]
    [DataRow("\"widthDip\":300,")]
    [DataRow("\"heightDip\":140,")]
    [DataRow("\"widthDip\":-5,\"heightDip\":140,")]
    [DataRow("\"widthDip\":300,\"heightDip\":\"140\",")]
    [DataRow("\"widthDip\":300,\"heightDip\":4096.5,")]
    public void InvalidSavedSizeRepairsToStandardPresetThroughStartupSave(string sizeMembers)
    {
        using var profile = new TemporarySettingsProfile();
        WithClock((clock, _, _) => WaitForSave(clock), new SettingsStore(profile.SettingsPath));
        WatchSettings baseSettings = new SettingsStore(profile.SettingsPath).Load().Settings;
        WatchSettings seeded = baseSettings with
        {
            Theme = "Dark", DigitOpacity = 35, TimeFormat = "12-hour", AlwaysOnTop = false,
            WidthDip = 300, HeightDip = 140
        };
        var seedStore = new SettingsStore(profile.SettingsPath);
        Assert.AreEqual(SettingsReadStatus.Valid, seedStore.Load().Status);
        seedStore.SaveAsync(seeded).GetAwaiter().GetResult();
        string json = File.ReadAllText(profile.SettingsPath);
        const string validPair = "\"widthDip\":300,\"heightDip\":140,";
        Assert.IsTrue(json.Contains(validPair, StringComparison.Ordinal), json);
        File.WriteAllText(profile.SettingsPath, json.Replace(validPair, sizeMembers, StringComparison.Ordinal));

        var store = new RecordingStore(profile.SettingsPath);
        WithClock((clock, menu, _) =>
        {
            WaitForSave(clock);
            Assert.IsFalse(clock.HasSaveError);
            Assert.AreEqual(0, clock.ClockSizeIndex);
            Assert.AreEqual(new Size(180, 76), clock.RequestedClockSize);
            Assert.IsTrue(clock.UseDarkTheme);
            Assert.AreEqual(35, clock.DigitOpacityPercent);
            Assert.IsTrue(clock.Use12Hour);
            Assert.IsFalse(clock.Topmost);
            Assert.AreEqual(1, store.Saves.Count);
            var saved = new SettingsStore(profile.SettingsPath).Load();
            Assert.AreEqual(SettingsReadStatus.Valid, saved.Status);
            Assert.AreEqual(seeded with
            {
                Placement = saved.Settings.Placement, WidthDip = 180, HeightDip = 76
            }, saved.Settings);
            Assert.AreEqual(180d, saved.Settings.WidthDip);
            Assert.AreEqual(76d, saved.Settings.HeightDip);
            Assert.AreEqual(saved.Settings, store.Saves[0]);
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "09:59", dialog =>
                Assert.AreEqual(0, dialog.SizeControl.SelectedIndex));
            WaitForSave(clock);
            Assert.AreEqual(1, store.Saves.Count);
            Assert.AreEqual(new Size(180, 76), clock.RequestedClockSize);
        }, store, 21);
    }

    [STATestMethod]
    public void TooLargeSavedSizeIsFittedPersistedAndDoesNotGrowOnLargerScreen()
    {
        using var profile = new TemporarySettingsProfile();
        ClockMonitor primary = WindowPlacement.GetMonitors().Single(m => m.IsPrimary);
        var small = new ClockMonitor(primary.Id,
            new Rect(primary.WorkArea.Left, primary.WorkArea.Top, 400, 300), primary.Scale, primary.IsPrimary);
        WithClock((clock, _, _) => WaitForSave(clock), new SettingsStore(profile.SettingsPath),
            monitors: () => [small]);
        SeedSettings(profile.SettingsPath, WatchSettings.Default with { WidthDip = 360, HeightDip = 152 });
        var store = new RecordingStore(profile.SettingsPath);
        double fittedWidth = 0;
        double fittedHeight = 0;
        WithClock((clock, menu, _) =>
        {
            WaitForSave(clock);
            Assert.AreEqual(1, store.Saves.Count);
            Size fitted = clock.RequestedClockSize;
            Assert.IsTrue(fitted.Width < 360 && fitted.Width > 1, $"Width was {fitted.Width}.");
            Assert.IsTrue(fitted.Height < 152 && fitted.Height > 1, $"Height was {fitted.Height}.");
            Assert.AreEqual(360.0 / 152.0, fitted.Width / fitted.Height, 0.01);
            Assert.AreEqual(-1, clock.ClockSizeIndex);
            fittedWidth = fitted.Width;
            fittedHeight = fitted.Height;
            nint visual = new WindowInteropHelper(clock).Handle;
            double scale = WindowPlacement.GetScale(visual);
            Rect bounds = NativeBounds(visual);
            Assert.IsTrue(small.WorkArea.Contains(bounds), $"Clock {bounds} exceeds {small.WorkArea}.");
            Assert.AreEqual(fitted.Width * scale, bounds.Width, 1.5);
            Assert.AreEqual(fitted.Height * scale, bounds.Height, 1.5);
            Assert.AreEqual(bounds, NativeBounds(InputHost(visual)));
            var saved = new SettingsStore(profile.SettingsPath).Load();
            Assert.AreEqual(SettingsReadStatus.Valid, saved.Status);
            Assert.AreEqual(fitted.Width, saved.Settings.WidthDip, 0.01);
            Assert.AreEqual(fitted.Height, saved.Settings.HeightDip, 0.01);
            Assert.AreEqual(saved.Settings, store.Saves[^1]);
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "21:59", dialog =>
            {
                Assert.AreEqual(-1, dialog.SizeControl.SelectedIndex);
                dialog.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
                Assert.AreEqual(fitted, clock.RequestedClockSize);
            });
            WaitForSave(clock);
            Assert.AreEqual(new Size(fittedWidth, fittedHeight), clock.RequestedClockSize);
        }, store, 21, () => [small]);

        var large = new ClockMonitor(primary.Id,
            new Rect(primary.WorkArea.Left, primary.WorkArea.Top, 1600, 1000), primary.Scale, primary.IsPrimary);
        WithClock((clock, menu, _) =>
        {
            WaitForSave(clock);
            Assert.AreEqual(fittedWidth, clock.RequestedClockSize.Width, 0.01);
            Assert.AreEqual(fittedHeight, clock.RequestedClockSize.Height, 0.01);
            Assert.AreEqual(-1, clock.ClockSizeIndex);
            nint visual = new WindowInteropHelper(clock).Handle;
            double scale = WindowPlacement.GetScale(visual);
            Rect bounds = NativeBounds(visual);
            Assert.IsTrue(large.WorkArea.Contains(bounds), $"Clock {bounds} exceeds {large.WorkArea}.");
            Assert.AreEqual(Math.Round(fittedWidth * scale), bounds.Width, 1.0);
            Assert.AreEqual(Math.Round(fittedHeight * scale), bounds.Height, 1.0);
            var saved = new SettingsStore(profile.SettingsPath).Load();
            Assert.AreEqual(SettingsReadStatus.Valid, saved.Status);
            Assert.AreEqual(fittedWidth, saved.Settings.WidthDip, 0.01);
            Assert.AreEqual(fittedHeight, saved.Settings.HeightDip, 0.01);
            Assert.IsTrue(saved.Settings.WidthDip < 360, "The clock grew on a larger work area.");
            Assert.IsTrue(saved.Settings.HeightDip < 152, "The clock grew on a larger work area.");
        }, new SettingsStore(profile.SettingsPath), 21, () => [large]);
    }

    [STATestMethod]
    [DataRow(1d, 4096d)]
    [DataRow(4096d, 1d)]
    public void ExtremeAspectSizeFitsToPersistableDipAndSurvivesRelaunch(double widthDip, double heightDip)
    {
        using var profile = new TemporarySettingsProfile();
        ClockMonitor primary = WindowPlacement.GetMonitors().Single(m => m.IsPrimary);
        WithClock((clock, _, _) => WaitForSave(clock), new SettingsStore(profile.SettingsPath));
        SeedSettings(profile.SettingsPath, WatchSettings.Default with { WidthDip = widthDip, HeightDip = heightDip });

        // The fitted pair can be committed by CaptureCurrentPlacement during close when a
        // minimum physical window size makes UpdateDisplay return early; read it afterwards.
        WithClock((clock, _, _) => WaitForSave(clock), new SettingsStore(profile.SettingsPath), 21);
        var afterFit = new SettingsStore(profile.SettingsPath).Load();
        Assert.AreEqual(SettingsReadStatus.Valid, afterFit.Status);
        Assert.IsTrue(afterFit.Settings.WidthDip >= 1 && afterFit.Settings.WidthDip <= 4096,
            $"Saved widthDip {afterFit.Settings.WidthDip} is outside [1, 4096].");
        Assert.IsTrue(afterFit.Settings.HeightDip >= 1 && afterFit.Settings.HeightDip <= 4096,
            $"Saved heightDip {afterFit.Settings.HeightDip} is outside [1, 4096].");
        Assert.IsTrue(afterFit.Settings.WidthDip < widthDip || afterFit.Settings.HeightDip < heightDip,
            "The clock was not fitted to the available work area.");
        double fittedWidth = afterFit.Settings.WidthDip;
        double fittedHeight = afterFit.Settings.HeightDip;

        var store = new RecordingStore(profile.SettingsPath);
        WithClock((clock, _, _) =>
        {
            WaitForSave(clock);
            Assert.IsTrue(store.Saves.All(save =>
                    Math.Abs(save.WidthDip - fittedWidth) < 1e-9 && Math.Abs(save.HeightDip - fittedHeight) < 1e-9),
                "A relaunch rewrote the fitted size.");
            var reloaded = new SettingsStore(profile.SettingsPath).Load();
            Assert.AreEqual(SettingsReadStatus.Valid, reloaded.Status);
            Assert.AreEqual(fittedWidth, reloaded.Settings.WidthDip, 1e-9);
            Assert.AreEqual(fittedHeight, reloaded.Settings.HeightDip, 1e-9);
            Assert.AreEqual(fittedWidth, clock.RequestedClockSize.Width, 1e-9);
            Assert.AreEqual(fittedHeight, clock.RequestedClockSize.Height, 1e-9);
            Assert.AreEqual(-1, clock.ClockSizeIndex);
            nint visual = new WindowInteropHelper(clock).Handle;
            double scale = WindowPlacement.GetScale(visual);
            Rect bounds = NativeBounds(visual);
            Assert.IsTrue(primary.WorkArea.Contains(bounds), $"Clock {bounds} exceeds {primary.WorkArea}.");
            Size expected = WindowInputHost.FitClockSize(new Size(fittedWidth, fittedHeight),
                primary.WorkArea, scale);
            Assert.AreEqual(expected.Width, bounds.Width, 1.0);
            Assert.AreEqual(expected.Height, bounds.Height, 1.0);
        }, store, 21);
        var final = new SettingsStore(profile.SettingsPath).Load();
        Assert.AreEqual(SettingsReadStatus.Valid, final.Status);
        Assert.AreEqual(fittedWidth, final.Settings.WidthDip, 1e-9);
        Assert.AreEqual(fittedHeight, final.Settings.HeightDip, 1e-9);
        Assert.IsTrue(store.Saves.All(save =>
                Math.Abs(save.WidthDip - fittedWidth) < 1e-9 && Math.Abs(save.HeightDip - fittedHeight) < 1e-9),
            "A relaunch rewrote the fitted size.");
    }

    [STATestMethod]
    public void OpenSettingsSizeControlClearsPresetAfterLiveFit()
    {
        using var profile = new TemporarySettingsProfile();
        ClockMonitor primary = WindowPlacement.GetMonitors().Single(m => m.IsPrimary);
        var large = new ClockMonitor(primary.Id,
            new Rect(primary.WorkArea.Left, primary.WorkArea.Top, 1600, 1000), primary.Scale, primary.IsPrimary);
        ClockMonitor[] monitors = [large];
        WithClock((clock, menu, _) =>
        {
            WaitForSave(clock);
            clock.SetClockSize(2, null);
            WaitForSave(clock);
            Assert.AreEqual(2, clock.ClockSizeIndex);
            Assert.AreEqual(new Size(360, 152), clock.RequestedClockSize);
            var small = new ClockMonitor(primary.Id,
                new Rect(primary.WorkArea.Left, primary.WorkArea.Top, 400, 300), primary.Scale, primary.IsPrimary);
            ExerciseDialog(clock, menu, clock.SettingsMenuItem, true, "21:59",
                dialog =>
                {
                    Assert.AreEqual(2, dialog.SizeControl.SelectedIndex);
                    Assert.AreEqual(new Size(360, 152), clock.RequestedClockSize);
                },
                dialog =>
                {
                    monitors = [small];
                    clock.QueueDisplayUpdate();
                    WaitUntil(clock, () => clock.RequestedClockSize.Width < 360,
                        "Live fit did not reduce the clock.");
                    Assert.AreEqual(-1, clock.ClockSizeIndex);
                    Assert.AreEqual(-1, dialog.SizeControl.SelectedIndex);
                    Assert.IsTrue(dialog.IsVisible);
                });
            WaitForSave(clock);
            Size fitted = clock.RequestedClockSize;
            Assert.IsTrue(fitted.Width < 360 && fitted.Height < 152);
            Assert.AreEqual(-1, clock.ClockSizeIndex);
            var saved = new SettingsStore(profile.SettingsPath).Load();
            Assert.AreEqual(SettingsReadStatus.Valid, saved.Status);
            Assert.AreEqual(fitted.Width, saved.Settings.WidthDip, 0.01);
            Assert.AreEqual(fitted.Height, saved.Settings.HeightDip, 0.01);
        }, new SettingsStore(profile.SettingsPath), 21, () => monitors);
    }

    private static void SeedSettings(string path, WatchSettings settings)
    {
        var store = new SettingsStore(path);
        WatchSettings current = store.Load().Settings;
        store.SaveAsync(current with
        {
            WidthDip = settings.WidthDip,
            HeightDip = settings.HeightDip
        }).GetAwaiter().GetResult();
    }

    private static void AssertSaveWarning(SettingsWindow dialog)
    {
        var warning = FindElement<TextBlock>(dialog, "SaveWarning");
        Assert.IsTrue(warning.IsVisible);
        Assert.AreEqual("Settings couldn’t be saved. Changes are kept for this session.", warning.Text);
    }

    private static void RequestExit(MainWindow clock) =>
        clock.ExitMenuItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, clock.ExitMenuItem));

    private static void WaitUntil(MainWindow clock, Func<bool> condition, string message, int seconds = 5)
    {
        if (condition())
        {
            return;
        }

        var frame = new DispatcherFrame();
        var elapsed = Stopwatch.StartNew();
        var timer = new DispatcherTimer(DispatcherPriority.Background, clock.Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(20)
        };
        timer.Tick += (_, _) => frame.Continue = !condition() && elapsed.Elapsed < TimeSpan.FromSeconds(seconds);
        try
        {
            timer.Start();
            Dispatcher.PushFrame(frame);
        }
        finally
        {
            timer.Stop();
        }

        Assert.IsTrue(condition(), message);
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetActiveWindow();

    private static void AssertInitialPlacement(MainWindow clock, SettingsPlacement placement)
    {
        nint hwnd = new WindowInteropHelper(clock).Handle;
        Rect bounds = NativeBounds(hwnd);
        Rect work = WindowPlacement.GetWorkArea(bounds);
        double scale = WindowPlacement.GetScale(hwnd);
        Assert.IsTrue(work.Contains(bounds));
        Assert.IsFalse(string.IsNullOrWhiteSpace(placement.MonitorId));
        Assert.IsTrue(placement.HorizontalEdge is "Left" or "Right");
        Assert.IsTrue(placement.VerticalEdge is "Top" or "Bottom");
        bool right = placement.HorizontalEdge == "Right";
        bool top = placement.VerticalEdge == "Top";
        Assert.AreEqual<int?>((int)(right ? bounds.Right : bounds.Left), placement.AnchorX);
        Assert.AreEqual<int?>((int)(top ? bounds.Top : bounds.Bottom), placement.AnchorY);
        double horizontal = right ? work.Right - bounds.Right : bounds.Left - work.Left;
        double vertical = top ? bounds.Top - work.Top : work.Bottom - bounds.Bottom;
        Assert.IsNotNull(placement.HorizontalOffsetDip);
        Assert.IsNotNull(placement.VerticalOffsetDip);
        Assert.AreEqual(horizontal / scale, placement.HorizontalOffsetDip.GetValueOrDefault(), 0.01);
        Assert.AreEqual(vertical / scale, placement.VerticalOffsetDip.GetValueOrDefault(), 0.01);
        if (work.Width >= bounds.Width + 48 * scale && work.Height >= bounds.Height + 48 * scale)
        {
            Assert.AreEqual(24 * scale, work.Right - bounds.Right, 1.0);
            Assert.AreEqual(24 * scale, bounds.Top - work.Top, 1.0);
        }
    }

    private static void WaitForSave(MainWindow clock)
    {
        var elapsed = Stopwatch.StartNew();
        do
        {
            clock.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            Task pending = clock.PendingSave;
            if (pending.IsCompleted)
            {
                Assert.IsTrue(pending.IsCompletedSuccessfully, pending.Exception?.ToString() ?? "Save was cancelled.");
                return;
            }
        } while (elapsed.Elapsed < TimeSpan.FromSeconds(5));

        Assert.Fail("PendingSave did not finish within five seconds.");
    }

    private sealed class RecordingStore(string path) : ISettingsStore
    {
        private readonly SettingsStore _store = new(path);
        private readonly Queue<TaskCompletionSource> _steps = new();
        private readonly List<TaskCompletionSource> _gates = [];
        internal List<WatchSettings> Saves { get; } = [];

        public SettingsLoadResult Load() => _store.Load();

        internal TaskCompletionSource DelayNext()
        {
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _steps.Enqueue(gate);
            _gates.Add(gate);
            return gate;
        }

        internal void FailNext() => DelayNext().SetException(new IOException("Simulated save failure."));

        internal void ReleasePending()
        {
            foreach (var gate in _gates)
            {
                gate.TrySetResult();
            }
        }

        public async Task SaveAsync(WatchSettings settings)
        {
            Saves.Add(settings);
            if (_steps.TryDequeue(out var gate))
            {
                await gate.Task.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            }

            await _store.SaveAsync(settings).ConfigureAwait(false);
        }
    }

    private const uint GW_OWNER = 4;
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOPMOST = 0x00000008;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_APPWINDOW = 0x00040000;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetWindow(nint hwnd, uint command);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool GetWindowRect(nint hwnd, out NativeRect bounds);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern int GetWindowLongW(nint hwnd, int index);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool IsWindowEnabled(nint hwnd);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint SendMessageW(nint hwnd, uint message, nint wParam, nint lParam);

    private static nint InputHost(nint visual)
    {
        Assert.AreNotEqual(IntPtr.Zero, visual);
        nint host = GetWindow(visual, GW_OWNER);
        Assert.AreNotEqual(IntPtr.Zero, host, "The clock must have a native input owner.");
        Assert.AreNotEqual(visual, host);
        return host;
    }

    private static Rect NativeBounds(nint hwnd)
    {
        Assert.IsTrue(GetWindowRect(hwnd, out NativeRect bounds), $"GetWindowRect failed for HWND {hwnd}.");
        Assert.IsTrue(bounds.Right > bounds.Left && bounds.Bottom > bounds.Top);
        return new Rect(bounds.Left, bounds.Top, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top);
    }

    private static Rect[] CellBounds(MainWindow clock) => CellNames.Select(name =>
    {
        var cell = FindElement<GlyphPath>(clock, name);
        return cell.TransformToAncestor(clock).TransformBounds(new Rect(cell.RenderSize));
    }).ToArray();

    private static Rect AssertClockSize(MainWindow clock, SettingsWindow dialog, nint host,
        Rect previous, double width, double height)
    {
        clock.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
        clock.UpdateLayout();
        Assert.IsTrue(dialog.IsVisible);
        Assert.IsTrue(ComponentDispatcher.IsThreadModal);
        nint visual = new WindowInteropHelper(clock).Handle;
        Assert.AreEqual(host, InputHost(visual));
        Rect bounds = NativeBounds(visual);
        Assert.AreEqual(bounds, NativeBounds(host));
        Rect work = WindowPlacement.GetWorkArea(previous);
        double dpi = VisualTreeHelper.GetDpi(clock).DpiScaleX;
        double reserve = Math.Ceiling(8 * dpi) + Math.Min(Math.Ceiling(104 * dpi), Math.Floor(work.Height / 4));
        double availableHeight = work.Height > 2 * reserve ? work.Height - 2 * reserve : work.Height;
        double scale = Math.Min(dpi, Math.Min(work.Width / width, availableHeight / height));
        Assert.AreEqual(width * scale, bounds.Width, 1.0, "Clock width in physical pixels");
        Assert.AreEqual(height * scale, bounds.Height, 1.0, "Clock height in physical pixels");
        Assert.IsTrue(work.Contains(bounds));
        if (work.Contains(new Rect(previous.Location, bounds.Size)))
        {
            Assert.AreEqual(previous.Location, bounds.Location, "A fitting clock must keep its origin.");
        }

        Rect settings = NativeBounds(new WindowInteropHelper(dialog).Handle);
        Assert.IsTrue(work.Contains(settings), "Settings must stay inside the work area.");
        Assert.IsFalse(bounds.IntersectsWith(settings), "Settings must leave the clock visible.");
        Assert.IsTrue(FindCloseButton(dialog).IsEnabled);
        var viewport = new Rect(clock.RenderSize);
        Assert.AreEqual(bounds.Width, viewport.Width * dpi, 1.0);
        Assert.AreEqual(bounds.Height, viewport.Height * dpi, 1.0);
        double expectedScale = Math.Min(viewport.Width / 180, viewport.Height / 76);
        foreach (string name in CellNames)
        {
            var cell = FindElement<GlyphPath>(clock, name);
            Assert.IsTrue(cell.IsVisible && cell.StrokeThickness > 0, name);
            Assert.IsNotNull(cell.Stroke, name);
            var pen = new Pen(cell.Stroke, cell.StrokeThickness) { LineJoin = cell.StrokeLineJoin };
            Rect ink = cell.RenderedGeometry.GetRenderBounds(pen);
            Assert.IsTrue(ink.Width > 0 && ink.Height > 0, name);
            Rect rendered = cell.TransformToAncestor(clock).TransformBounds(ink);
            Assert.IsTrue(viewport.Contains(rendered), $"{name} including its stroke must fit inside the clock.");
            Assert.AreEqual(ink.Width * expectedScale, rendered.Width, 0.01, name);
            Assert.AreEqual(ink.Height * expectedScale, rendered.Height, 0.01, name);
        }

        return bounds;
    }

    private static void AssertTopmost(MainWindow clock, nint host, bool expected)
    {
        nint visual = new WindowInteropHelper(clock).Handle;
        Assert.AreEqual(host, InputHost(visual));
        Assert.AreEqual(expected, clock.Topmost);
        Assert.IsFalse(clock.ShowInTaskbar);
        foreach (nint hwnd in new[] { visual, host })
        {
            int style = GetWindowLongW(hwnd, GWL_EXSTYLE);
            Assert.IsTrue((style & WS_EX_TOOLWINDOW) != 0, $"Missing tool window style on HWND {hwnd}.");
            Assert.AreEqual(0, style & WS_EX_APPWINDOW);
            Assert.AreEqual(expected, (style & WS_EX_TOPMOST) != 0, $"WS_EX_TOPMOST on HWND {hwnd}");
        }
    }

    private static void AssertMenuRestored(MainWindow clock, ContextMenu menu, MenuItem settings, MenuItem exit)
    {
        const uint WM_RBUTTONDOWN = 0x0204;
        const uint WM_RBUTTONUP = 0x0205;
        nint visual = new WindowInteropHelper(clock).Handle;
        nint host = InputHost(visual);
        int openings = 0;
        void CountOpening(object sender, RoutedEventArgs args) => openings++;
        menu.Opened += CountOpening;
        try
        {
            SendMessageW(host, WM_RBUTTONDOWN, 2, 0);
            Assert.IsFalse(menu.IsOpen);
            SendMessageW(host, WM_RBUTTONUP, 0, 0);
            Assert.IsTrue(menu.IsOpen);
            SendMessageW(visual, WM_RBUTTONUP, 0, 0);
            Assert.AreEqual(1, openings);
            Assert.AreSame(menu, clock.ContextMenu);
            Assert.AreEqual(2, menu.Items.Count);
            Assert.AreSame(settings, menu.Items[0]);
            Assert.AreSame(exit, menu.Items[1]);
            Assert.IsTrue(settings.IsEnabled && exit.IsEnabled);
        }
        finally
        {
            menu.Opened -= CountOpening;
            menu.IsOpen = false;
            clock.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
        }
    }

    private static void WithClock(Action<MainWindow, ContextMenu, MutableTimeProvider> exercise,
        ISettingsStore? store = null, int hour = 11, Func<ClockMonitor[]>? monitors = null)
    {
        var provider = new MutableTimeProvider(
            new DateTimeOffset(2026, 12, 15, hour, 59, 59, TimeSpan.Zero), TimeZoneInfo.Utc);
        var clock = store is null ? new MainWindow(provider) : new MainWindow(provider, store);
        if (monitors is not null)
        {
            clock.MonitorProvider = monitors;
        }

        bool closed = false;
        clock.Closed += (_, _) => closed = true;
        try
        {
            clock.Show();
            clock.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
            ContextMenu? menu = clock.ContextMenu;
            Assert.IsNotNull(menu);
            exercise(clock, menu, provider);
        }
        finally
        {
            (store as RecordingStore)?.ReleasePending();
            if (!closed)
            {
                clock.Close();
            }

            if (store is not null)
            {
                WaitForSave(clock);
                WaitUntil(clock, () => closed, "Clock did not close after saving.");
            }
        }
    }

    private static T FindElement<T>(FrameworkElement root, string name) where T : FrameworkElement
    {
        var element = root.FindName(name) as T;
        Assert.IsNotNull(element, $"Missing {typeof(T).Name} {name}.");
        return element;
    }

    private static Rect[] GlyphBounds(MainWindow clock)
    {
        clock.UpdateLayout();
        return CellNames.Select(name =>
        {
            var cell = FindElement<GlyphPath>(clock, name);
            return cell.TransformToAncestor(clock).TransformBounds(cell.RenderedGeometry.Bounds);
        }).ToArray();
    }

    private static void AssertAppearance(MainWindow clock, SettingsWindow dialog, ContextMenu menu,
        bool dark, int percent)
    {
        var face = FindElement<Viewbox>(clock, "ClockFace");
        var glyphs = FindElement<Grid>(clock, "ClockGlyphs");
        Assert.IsTrue(face.IsAncestorOf(glyphs));
        Assert.AreEqual(Stretch.Uniform, face.Stretch);
        Assert.AreEqual(1.0, face.Opacity);
        Assert.AreEqual(percent / 100.0, glyphs.Opacity, 0.000001);
        Assert.AreEqual(CellNames.Length, glyphs.Children.Count);
        Assert.IsNull(glyphs.Background);
        Assert.AreEqual(1.0, clock.Opacity);
        Assert.IsTrue(clock.Background is SolidColorBrush { Color.A: 0 });
        Assert.AreEqual(1.0, dialog.Opacity);
        Assert.AreEqual(1.0, menu.Opacity);
        AssertBrush(dialog.Background, SystemColors.WindowColor, "Settings background");
        AssertBrush(dialog.Foreground, SystemColors.WindowTextColor, "Settings foreground");

        foreach (string name in CellNames)
        {
            var cell = FindElement<GlyphPath>(clock, name);
            Assert.IsTrue(glyphs.Children.Contains(cell), name);
            Assert.IsTrue(cell.IsVisible, name);
            Assert.AreEqual(1.0, cell.Opacity, name);
            Assert.IsTrue(cell.StrokeThickness > 0, name);
            AssertBrush(cell.Fill, dark ? Colors.White : Colors.Black, $"{name} fill");
            AssertBrush(cell.Stroke, dark ? Colors.Black : Colors.White, $"{name} stroke");
        }
    }

    private static void AssertBrush(Brush? brush, Color expected, string description)
    {
        var solid = brush as SolidColorBrush;
        Assert.IsNotNull(solid, description);
        Assert.AreEqual(expected, solid.Color, description);
        Assert.AreEqual(1.0, solid.Opacity, description);
    }

    private static void AssertOpacity(MainWindow clock, SettingsWindow dialog, ContextMenu menu,
        bool dark, int percent)
    {
        var value = FindElement<TextBlock>(dialog, "OpacityValue");
        Assert.IsTrue(value.IsVisible);
        Assert.AreEqual($"{percent}%", value.Text);
        Assert.AreEqual((double)percent, dialog.OpacityControl.Value);
        Assert.AreEqual(dark ? 1 : 0, dialog.ThemeControl.SelectedIndex);
        AssertAppearance(clock, dialog, menu, dark, percent);
    }

    private static void ExerciseDialog(MainWindow clock, ContextMenu menu, MenuItem settings,
        bool? useCloseButton, string expectedTime, Action<SettingsWindow>? onOpen = null,
        Action<SettingsWindow>? beforeClose = null)
    {
        nint visual = new WindowInteropHelper(clock).Handle;
        nint host = InputHost(visual);
        Assert.IsTrue(IsWindowEnabled(visual));
        Assert.IsTrue(IsWindowEnabled(host));
        SettingsWindow? dialog = null;
        ExceptionDispatchInfo? failure = null;
        bool observedModal = false;
        bool finished = false;
        var poll = new DispatcherTimer(DispatcherPriority.Background, clock.Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(25)
        };
        var timeout = new DispatcherTimer(DispatcherPriority.Send, clock.Dispatcher)
        {
            Interval = TimeSpan.FromSeconds(5)
        };

        void CloseDialogs()
        {
            SettingsWindow[] windows = PresentationSource.CurrentSources.OfType<HwndSource>()
                .Where(source => source.Dispatcher == clock.Dispatcher && !source.IsDisposed)
                .Select(source => source.RootVisual).OfType<SettingsWindow>().ToArray();
            foreach (SettingsWindow window in windows)
            {
                window.Close();
            }
        }

        timeout.Tick += (_, _) =>
        {
            timeout.Stop();
            poll.Stop();
            failure ??= ExceptionDispatchInfo.Capture(new TimeoutException(
                $"Settings did not complete within five seconds. Clock showed {DisplayedTime(clock)}."));
            CloseDialogs();
        };

        poll.Tick += (_, _) =>
        {
            try
            {
                if (dialog is null)
                {
                    dialog = clock.OwnedWindows.OfType<SettingsWindow>().SingleOrDefault();
                    if (dialog is null)
                    {
                        return;
                    }
                }

                if (!dialog.IsLoaded || !dialog.IsVisible)
                {
                    return;
                }

                Assert.IsTrue(ComponentDispatcher.IsThreadModal);
                Assert.IsTrue(clock.IsSettingsOpen);
                Assert.AreSame(clock, dialog.Owner);
                Assert.AreEqual(visual, GetWindow(new WindowInteropHelper(dialog).Handle, GW_OWNER));
                Assert.AreEqual(host, InputHost(visual));
                Assert.IsFalse(IsWindowEnabled(visual));
                Assert.IsFalse(IsWindowEnabled(host));
                Assert.IsFalse(menu.IsEnabled);
                Assert.IsFalse(ContextMenuService.GetIsEnabled(clock));
                Assert.IsFalse(menu.IsOpen);
                Assert.IsTrue(clock.IsVisible);

                if (!observedModal)
                {
                    observedModal = true;
                    AssertSettingsContent(dialog);
                    clock.ShowSettings();
                    Assert.AreEqual(1, clock.OwnedWindows.OfType<SettingsWindow>().Count());
                    Assert.AreSame(dialog, clock.OwnedWindows.OfType<SettingsWindow>().Single());
                    onOpen?.Invoke(dialog);
                }

                // Let the production DispatcherTimer perform the refresh inside ShowDialog.
                if (DisplayedTime(clock) != expectedTime)
                {
                    return;
                }

                poll.Stop();
                beforeClose?.Invoke(dialog);
                if (useCloseButton is null)
                {
                    // The queued display update must close the modal dialog before timeout.
                    finished = true;
                    return;
                }

                if (useCloseButton.Value)
                {
                    Button close = FindCloseButton(dialog);
                    close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, close));
                }
                else
                {
                    const uint WM_CLOSE = 0x0010;
                    SendMessageW(new WindowInteropHelper(dialog).Handle, WM_CLOSE, 0, 0);
                }

                finished = true;
            }
            catch (Exception exception)
            {
                poll.Stop();
                failure = ExceptionDispatchInfo.Capture(exception);
                CloseDialogs();
            }
        };

        try
        {
            Assert.IsTrue(menu.IsEnabled);
            Assert.IsTrue(settings.IsEnabled);
            poll.Start();
            timeout.Start();
            settings.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, settings));
            failure?.Throw();
            Assert.IsTrue(observedModal, "Settings must enter a modal dispatcher loop before returning.");
            Assert.IsTrue(finished, "Settings returned before the requested close action.");
            Assert.IsNotNull(dialog);
            Assert.IsFalse(dialog.IsVisible);
            Assert.IsFalse(clock.IsSettingsOpen);
            Assert.IsTrue(clock.IsEnabled);
            Assert.IsTrue(clock.IsVisible);
            Assert.AreEqual(host, InputHost(visual));
            Assert.IsTrue(IsWindowEnabled(visual));
            Assert.IsTrue(IsWindowEnabled(host));
            Assert.AreEqual(NativeBounds(visual), NativeBounds(host));
            Assert.AreSame(menu, clock.ContextMenu);
            Assert.IsTrue(menu.IsEnabled);
            Assert.IsTrue(settings.IsEnabled);
            Assert.IsTrue(clock.ExitMenuItem.IsEnabled);
            Assert.IsTrue(ContextMenuService.GetIsEnabled(clock));
            Assert.IsFalse(clock.OwnedWindows.OfType<SettingsWindow>().Any());
        }
        finally
        {
            poll.Stop();
            timeout.Stop();
            CloseDialogs();
        }
    }

    private static void AssertSettingsContent(SettingsWindow dialog)
    {
        Assert.AreEqual(Visibility.Visible, dialog.ThemeControl.Visibility);
        Assert.AreEqual(Visibility.Visible, dialog.OpacityControl.Visibility);
        string[] names = ["SizeControl", "TopmostControl"];
        foreach (string name in names)
        {
            var control = dialog.FindName(name) as FrameworkElement;
            Assert.IsNotNull(control, $"Missing {name}.");
            Assert.IsTrue(control.IsEnabled, $"{name} must be enabled.");
            Assert.AreEqual(Visibility.Visible, control.Visibility, name);
        }

        Assert.AreEqual(Visibility.Visible, dialog.TimeFormatControl.Visibility);
        string[] labels = ["Theme", "Digit opacity", "Size", "Always on top", "Time format"];
        string[] text = LogicalDescendants(dialog).Select(element => element switch
        {
            TextBlock block => block.Text,
            ContentControl { Content: string content } => content,
            HeaderedItemsControl { Header: string header } => header,
            _ => string.Empty
        }).Select(value => value.Trim().TrimEnd(':')).ToArray();
        foreach (string label in labels)
        {
            Assert.IsTrue(text.Contains(label, StringComparer.Ordinal), $"Missing settings text '{label}'.");
        }

        Button close = FindCloseButton(dialog);
        Assert.IsTrue(close.IsEnabled);
        Assert.AreEqual(Visibility.Visible, close.Visibility);
    }

    private static Button FindCloseButton(SettingsWindow dialog) =>
        LogicalDescendants(dialog).OfType<Button>().Single(button =>
            button.Content is "Close" or TextBlock { Text: "Close" });

    private static IEnumerable<DependencyObject> LogicalDescendants(DependencyObject parent)
    {
        foreach (DependencyObject child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
        {
            yield return child;
            foreach (DependencyObject descendant in LogicalDescendants(child))
            {
                yield return descendant;
            }
        }
    }

    private static string DisplayedTime(MainWindow clock) =>
        string.Concat(CellNames.Select(name => ((GlyphPath)clock.FindName(name)).Tag as string));
}
