using System;
using System.Windows;
using FloatingWatch.Core;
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
    public void RestoresPlacementUsingNearestEdges()
    {
        var monitor = new ClockMonitor("left", new Rect(-2560, -200, 2560, 1440), 2, false);
        var bounds = new Rect(-588, 980, 540, 228);
        SettingsPlacement placement = WindowPlacement.CapturePlacement(bounds, monitor);
        Assert.AreEqual(new SettingsPlacement("left", "Right", "Bottom", 24, 16, -48, 1208), placement);
        Assert.AreEqual(bounds, WindowPlacement.RestorePlacement(placement, new Size(270, 114), monitor));

        var changed = monitor with { WorkArea = new Rect(-1920, -240, 1920, 1040), Scale = 1 };
        Assert.AreEqual(new Rect(-204, 708, 180, 76),
            WindowPlacement.RestorePlacement(placement, new Size(180, 76), changed));
        Assert.AreEqual(new Rect(-408, 1056, 360, 152),
            WindowPlacement.RestorePlacement(placement, new Size(180, 76), monitor));

        var centered = new Rect(-1460, 444, 360, 152);
        Assert.AreEqual(new SettingsPlacement("left", "Left", "Top", 550, 322, -1460, 444),
            WindowPlacement.CapturePlacement(centered, monitor));
    }

    [TestMethod]
    public void RestoredPlacementFitsSmallerWorkAreaProportionally()
    {
        var monitor = new ClockMonitor("small", new Rect(-300, -100, 300, 900), 2, true);
        var placement = new SettingsPlacement("small", "Right", "Bottom", 500, 600, -10, 800);
        Rect restored = WindowPlacement.RestorePlacement(placement, new Size(360, 152), monitor);
        Assert.IsTrue(monitor.WorkArea.Contains(restored));
        Assert.AreEqual(monitor.WorkArea.Location, restored.Location);
        Assert.AreEqual(300.0, restored.Width);
        Assert.AreEqual(300.0 * 152 / 360, restored.Height, 1.0);
    }

    [TestMethod]
    public void SelectsNearestWorkAreaByDistanceThenPrimaryAndStableIdentity()
    {
        var left = new ClockMonitor("A", new Rect(-2100, -100, 2000, 1000), 2, false);
        var right = new ClockMonitor("B", new Rect(100, 0, 800, 600), 1, true);
        Assert.AreEqual(left, WindowPlacement.SelectNearestWorkArea(new Point(-90, 300), [right, left]));
        Assert.AreEqual(right, WindowPlacement.SelectNearestWorkArea(new Point(0, 300), [left, right]));
        Assert.AreEqual(left, WindowPlacement.SelectNearestWorkArea(new Point(0, -90), [right, left]));
        var secondary = right with { IsPrimary = false };
        Assert.AreEqual(left, WindowPlacement.SelectNearestWorkArea(new Point(0, 300), [secondary, left]));
        Assert.AreEqual(left, WindowPlacement.SelectNearestWorkArea(new Point(0, 300), [left, secondary]));
    }

    [TestMethod]
    [DataRow(1, 2)]
    [DataRow(2, 1)]
    public void PreservesRelativeGrabPointAcrossDpi(int from, int to)
    {
        var grab = new Point(0.963, 0.917);
        var pointer = new Point(-37, -109);
        foreach (int scale in new[] { from, to, to, from })
        {
            var size = new Size(180 * scale, 76 * scale);
            Rect bounds = WindowInputHost.AtPointer(pointer, size, grab);
            Assert.AreEqual(size, bounds.Size);
            Assert.AreEqual(Math.Round(pointer.X - grab.X * size.Width), bounds.Left);
            Assert.AreEqual(Math.Round(pointer.Y - grab.Y * size.Height), bounds.Top);
            Assert.AreEqual(pointer.X, bounds.Left + bounds.Width * grab.X, 1.0);
            Assert.AreEqual(pointer.Y, bounds.Top + bounds.Height * grab.Y, 1.0);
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
