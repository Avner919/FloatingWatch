using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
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
    public void SettingsExposeFiveDisabledControlsAndEnglishExplanation()
    {
        var dialog = new SettingsWindow();
        try
        {
            AssertSettingsContent(dialog);
        }
        finally
        {
            dialog.Close();
        }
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

            ExerciseDialog(clock, menu, settings, provider, useCloseButton: true);
            Assert.AreEqual("12:00", DisplayedTime(clock));
            Assert.IsFalse(closed);

            ExerciseDialog(clock, menu, settings, provider, useCloseButton: false);
            Assert.IsFalse(closed);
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

    private static void ExerciseDialog(MainWindow clock, ContextMenu menu, MenuItem settings,
        MutableTimeProvider provider, bool useCloseButton)
    {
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
                Assert.IsFalse(menu.IsOpen);
                Assert.IsTrue(clock.IsVisible);

                if (!observedModal)
                {
                    observedModal = true;
                    AssertSettingsContent(dialog);
                    clock.ShowSettings();
                    Assert.AreEqual(1, clock.OwnedWindows.OfType<SettingsWindow>().Count());
                    Assert.AreSame(dialog, clock.OwnedWindows.OfType<SettingsWindow>().Single());
                    if (useCloseButton)
                    {
                        Assert.AreEqual("11:59", DisplayedTime(clock));
                        provider.UtcNow = provider.UtcNow.AddSeconds(1);
                        return;
                    }
                }

                // Let the production DispatcherTimer perform the refresh inside ShowDialog.
                if (DisplayedTime(clock) != "12:00")
                {
                    return;
                }

                poll.Stop();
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
            Assert.AreSame(menu, clock.ContextMenu);
            Assert.IsTrue(menu.IsEnabled);
            Assert.IsTrue(settings.IsEnabled);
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
        string[] names = ["ThemeControl", "OpacityControl", "SizeControl", "TopmostControl", "TimeFormatControl"];
        foreach (string name in names)
        {
            var control = dialog.FindName(name) as FrameworkElement;
            Assert.IsNotNull(control, $"Missing {name}.");
            Assert.IsFalse(control.IsEnabled, $"{name} must be disabled.");
            Assert.AreEqual(Visibility.Visible, control.Visibility, name);
        }

        string[] labels = ["Theme", "Digit opacity", "Size", "Always on top", "Time format",
            "These settings are unavailable in this release."];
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
