using System;

using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using GlyphPath = System.Windows.Shapes.Path;

namespace FloatingWatch.Tests;

[TestClass]
public sealed class ReleaseReadinessTests
{
    private const uint GW_OWNER = 4;

    [STATestMethod]
    public void ComforterResourceIsReadableFromApplicationAssembly()
    {
        var uri = new Uri(
            "/FloatingWatch;component/Fonts/Comforter-Regular.ttf",
            UriKind.Relative);
        var resource = Application.GetResourceStream(uri);
        Assert.IsNotNull(resource, "The packaged Comforter resource is missing.");

        using var stream = resource.Stream;
        Assert.IsTrue(stream.CanRead, "The Comforter resource is unreadable.");
        Assert.AreNotEqual(-1, stream.ReadByte(), "The Comforter resource is empty.");
    }

    [STATestMethod]
    public void CloseDestroysClockAndInputHostWindows()
    {
        VerifyWindowLifetime(window => window.Close());
    }

    [STATestMethod]
    public void ExitDestroysClockAndInputHostWindows()
    {
        VerifyWindowLifetime(window =>
        {
            var menu = window.ContextMenu;
            Assert.IsNotNull(menu);
            var exit = menu.Items.OfType<MenuItem>().Single(item =>
                string.Equals(item.Header as string, "Exit", StringComparison.Ordinal));
            Assert.IsTrue(exit.IsEnabled);
            exit.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, exit));
        });
    }

    private static void VerifyWindowLifetime(Action<MainWindow> closeWindow)
    {
        var provider = new MutableTimeProvider(
            new DateTimeOffset(2026, 12, 15, 17, 8, 43, TimeSpan.Zero),
            TimeZoneInfo.Utc);
        var window = new MainWindow(provider);
        bool closed = false;
        window.Closed += (_, _) => closed = true;

        try
        {
            window.Show();
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Assert.IsTrue(window.IsLoaded);
            Assert.IsTrue(window.IsVisible);

            string[] names = ["Digit1", "Digit2", "Colon", "Digit3", "Digit4"];
            string displayedTime = string.Concat(names.Select(name =>
            {
                var cell = window.FindName(name) as GlyphPath;
                Assert.IsNotNull(cell, $"Missing clock cell {name}.");
                Assert.IsTrue(cell.IsVisible, $"Clock cell {name} is hidden.");
                Assert.IsTrue(cell.RenderedGeometry.GetArea() > 0, $"Clock cell {name} is empty.");
                return cell.Tag as string;
            }));
            Assert.AreEqual("17:08", displayedTime);

            nint clock = new WindowInteropHelper(window).Handle;
            Assert.AreNotEqual(nint.Zero, clock);
            Assert.IsTrue(IsWindow(clock), "The clock HWND is invalid.");

            nint inputHost = GetWindow(clock, GW_OWNER);
            Assert.AreNotEqual(nint.Zero, inputHost);
            Assert.AreNotEqual(clock, inputHost);
            Assert.IsTrue(IsWindow(inputHost), "The input host HWND is invalid.");
            Assert.IsTrue(IsWindowVisible(inputHost));

            closeWindow(window);
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

            Assert.IsTrue(closed, "The clock did not raise Closed.");
            Assert.IsFalse(window.IsVisible);
            Assert.IsFalse(IsWindow(clock), "The clock HWND survived closure.");
            Assert.IsFalse(IsWindow(inputHost), "The input host HWND survived closure.");
        }
        finally
        {
            if (!closed)
            {
                window.Close();
            }
        }
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetWindow(nint hwnd, uint command);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(nint hwnd);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint hwnd);
}
