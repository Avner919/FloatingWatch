using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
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

    private static void WithClock(Action<MainWindow, ContextMenu, MutableTimeProvider> exercise)
    {
        var provider = new MutableTimeProvider(
            new DateTimeOffset(2026, 12, 15, 11, 59, 59, TimeSpan.Zero), TimeZoneInfo.Utc);
        var clock = new MainWindow(provider);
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
            clock.Close();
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
        bool useCloseButton, string expectedTime, Action<SettingsWindow>? onOpen = null,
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
                if (useCloseButton)
                {
                    Button close = FindCloseButton(dialog);
                    close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, close));
                }
                else
                {
                    dialog.Close();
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
