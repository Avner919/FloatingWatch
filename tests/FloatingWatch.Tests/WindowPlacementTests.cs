using System.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FloatingWatch.Tests;

[TestClass]
public sealed class WindowPlacementTests
{
    [TestMethod]
    [DataRow(300, 240)]
    [DataRow(40, 30)]
    [DataRow(1740, 964)]
    public void ClampPreservesCoordinatesInsideWorkArea(int x, int y)
    {
        var work = new Rect(40, 30, 1880, 1010);
        var clock = new Rect(x, y, 180, 76);

        Assert.AreEqual(clock, WindowPlacement.ClampToWorkArea(clock, work));
    }

    [TestMethod]
    [DataRow(39, 200, 40, 200)]
    [DataRow(1741, 200, 1740, 200)]
    [DataRow(500, 29, 500, 30)]
    [DataRow(500, 965, 500, 964)]
    [DataRow(-25, -40, 40, 30)]
    [DataRow(1850, 1000, 1740, 964)]
    [DataRow(-3000, 2200, 40, 964)]
    public void ClampMovesOnlyOverflowingAxesByMinimumDistance(
        int x, int y, int expectedX, int expectedY)
    {
        var work = new Rect(40, 30, 1880, 1010);
        var clock = new Rect(x, y, 180, 76);

        Rect result = WindowPlacement.ClampToWorkArea(clock, work);

        Assert.AreEqual(new Rect(expectedX, expectedY, 180, 76), result);
        Assert.IsTrue(work.Contains(result));
        Assert.AreEqual(result, WindowPlacement.ClampToWorkArea(result, work));
    }

    [TestMethod]
    [DataRow(-1500, -150, -1500, -150)]
    [DataRow(-1930, -245, -1920, -240)]
    [DataRow(-170, 770, -225, 705)]
    [DataRow(-1000, 710, -1000, 705)]
    public void ClampUsesPhysicalDimensionsOnNegativeOriginMonitor(
        int x, int y, int expectedX, int expectedY)
    {
        var work = new Rect(-1920, -240, 1920, 1040);
        var clock = new Rect(x, y, 225, 95);

        Rect result = WindowPlacement.ClampToWorkArea(clock, work);

        Assert.AreEqual(new Rect(expectedX, expectedY, 225, 95), result);
        Assert.IsTrue(work.Contains(result));
    }

    [TestMethod]
    [DataRow(180, 76, 1, 1920, 1040, 180, 76)]
    [DataRow(270, 114, 1, 1920, 1040, 270, 114)]
    [DataRow(360, 152, 1, 1920, 1040, 360, 152)]
    [DataRow(180, 76, 2, 1920, 1040, 360, 152)]
    [DataRow(270, 114, 2, 1920, 1040, 540, 228)]
    [DataRow(360, 152, 2, 1920, 1040, 720, 304)]
    [DataRow(360, 152, 1, 301, 800, 301, 127)]
    [DataRow(360, 152, 2, 800, 600, 635, 268)]
    public void FitsRequestedClockAndLeavesRoomForSettings(
        int width, int height, int scale, int workWidth, int workHeight, int expectedWidth, int expectedHeight)
    {
        var requested = new Size(width, height);
        var work = new Rect(-workWidth, -240, workWidth, workHeight);
        Size pixels = WindowInputHost.FitClockSize(requested, work, scale);

        Assert.AreEqual(new Size(expectedWidth, expectedHeight), pixels);
        Assert.AreEqual(pixels.Width * requested.Height / requested.Width, pixels.Height, 1.0);

        Point[] origins =
        [
            new(work.Left - 10, work.Top - 10),
            new(work.Left + (work.Width - pixels.Width) / 2, work.Top + (work.Height - pixels.Height) / 2),
            new(work.Right - 1, work.Bottom - 1)
        ];
        foreach (Point origin in origins)
        {
            Rect clock = WindowPlacement.ClampToWorkArea(new Rect(origin, pixels), work);
            Assert.AreEqual(pixels, clock.Size);
            Assert.IsTrue(work.Contains(clock), $"Clock {clock} exceeds {work}.");

            Rect settings = SettingsWindow.PlaceSettings(clock, work, scale);
            Assert.IsTrue(settings.Width > 0 && settings.Height > 0);
            Assert.IsTrue(work.Contains(settings), $"Settings {settings} exceeds {work}.");
            Assert.IsFalse(clock.IntersectsWith(settings), $"Clock {clock} overlaps Settings {settings}.");
        }
    }

    [TestMethod]
    public void ClockStraddlingMonitorsClampsToSelectedWorkArea()
    {
        var left = new Rect(-1920, -120, 1920, 1040);
        var right = new Rect(0, 0, 1920, 1040);
        var clock = new Rect(-105, 300, 180, 76);

        Assert.IsTrue(clock.IntersectsWith(left));
        Assert.IsTrue(clock.IntersectsWith(right));
        Assert.AreEqual(new Rect(-180, 300, 180, 76),
            WindowPlacement.ClampToWorkArea(clock, left));
        Assert.AreEqual(new Rect(0, 300, 180, 76),
            WindowPlacement.ClampToWorkArea(clock, right));
    }
}
