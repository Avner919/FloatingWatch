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
