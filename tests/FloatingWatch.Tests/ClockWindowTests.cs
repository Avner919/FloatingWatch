using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using GlyphPath = System.Windows.Shapes.Path;

[assembly: DoNotParallelize]

namespace FloatingWatch.Tests;

[TestClass]
public sealed class ClockWindowTests
{
    private static readonly string[] CellNames = ["Digit1", "Digit2", "Colon", "Digit3", "Digit4"];

    [STATestMethod]
    public void OpensWithProviderTime()
    {
        var provider = new MutableTimeProvider(
            new DateTimeOffset(2026, 12, 15, 4, 5, 37, TimeSpan.Zero),
            TimeZoneInfo.CreateCustomTimeZone("TestUTC+03", TimeSpan.FromHours(3), "UTC+03", "UTC+03"));
        var window = new MainWindow(provider);

        try
        {
            window.Show();
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
            Assert.IsTrue(window.IsLoaded);
            Assert.IsTrue(window.IsVisible);
            Assert.IsTrue(window.Topmost);
            Assert.IsFalse(window.ShowInTaskbar);

            const string expected = "07:05";
            GlyphPath[] cells = GetCells(window);

            for (int i = 0; i < cells.Length; i++)
            {
                string name = CellNames[i];
                GlyphPath path = cells[i];
                Assert.AreEqual(expected[i].ToString(), path.Tag as string, name);
                Assert.IsTrue(path.IsVisible && path.Opacity > 0, $"{name} is hidden.");
                Assert.IsTrue(path.ActualWidth > 0 && path.ActualHeight > 0, $"{name} has no layout area.");
                Assert.IsNotNull(path.Data, $"{name} has no glyph geometry.");
                Assert.IsFalse(path.Data.IsEmpty(), $"{name} has empty glyph geometry.");
                Assert.IsTrue(path.RenderedGeometry.GetArea() > 0, $"{name} has no rendered glyph area.");
                Assert.IsTrue(path.Fill is SolidColorBrush { Opacity: > 0, Color.A: > 0 }, $"{name} has no visible fill.");
            }

            GlyphTypeface typeface = window.ClockTypeface;
            Assert.IsTrue(typeface.FamilyNames.Values.Any(family =>
                string.Equals(family, "Comforter", StringComparison.OrdinalIgnoreCase)),
                "Expected the Comforter font family.");

            Uri source = typeface.FontUri;
            Assert.IsTrue(source.IsAbsoluteUri, $"Expected an absolute font resource URI, got {source}.");
            Assert.AreEqual("pack", source.Scheme);
            Assert.IsTrue(
                source.AbsoluteUri.Equals("pack://application:,,,/FloatingWatch;component/Fonts/Comforter-Regular.ttf", StringComparison.OrdinalIgnoreCase) ||
                source.AbsoluteUri.Equals("pack://application:,,,/Fonts/Comforter-Regular.ttf", StringComparison.OrdinalIgnoreCase),
                $"Expected the packaged Comforter resource, got {source}.");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(11, "11:59", "12:00")]
    [DataRow(23, "23:59", "00:00")]
    public void RefreshesAcrossMinuteWithoutMovingCells(int hour, string before, string after)
    {
        var provider = new MutableTimeProvider(
            new DateTimeOffset(2026, 12, 15, hour, 59, 59, TimeSpan.Zero),
            TimeZoneInfo.Utc);
        var window = new MainWindow(provider);

        try
        {
            GlyphPath[] cells = GetCells(window);
            AssertDisplayedTime(cells, before);
            Rect[] initialBounds = GetCellBounds(window, cells);
            Geometry[] initialGlyphs = cells.Select(cell => cell.Data).ToArray();

            provider.UtcNow = provider.UtcNow.AddSeconds(1);
            window.RefreshTime();

            AssertDisplayedTime(cells, after);
            Rect[] updatedBounds = GetCellBounds(window, cells);
            for (int i = 0; i < cells.Length; i++)
            {
                Assert.AreEqual(initialBounds[i], updatedBounds[i], $"{CellNames[i]} moved or resized.");
                if (before[i] != after[i])
                {
                    Assert.AreNotSame(initialGlyphs[i], cells[i].Data, $"{CellNames[i]} retained its previous glyph.");
                }
            }
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void RefreshesImmediatelyAfterProviderJump()
    {
        var provider = new MutableTimeProvider(
            new DateTimeOffset(2026, 12, 15, 20, 48, 12, TimeSpan.Zero),
            TimeZoneInfo.Utc);
        var window = new MainWindow(provider);

        try
        {
            GlyphPath[] cells = GetCells(window);
            AssertDisplayedTime(cells, "20:48");

            provider.UtcNow = provider.UtcNow.AddMinutes(17);
            window.RefreshTime();

            AssertDisplayedTime(cells, "21:05");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void OnResumeImmediatelyReadsCurrentLocalTime()
    {
        var provider = new MutableTimeProvider(
            new DateTimeOffset(2026, 12, 15, 20, 52, 31, TimeSpan.Zero),
            TimeZoneInfo.CreateCustomTimeZone("TestUTC+03", TimeSpan.FromHours(3), "UTC+03", "UTC+03"));
        var window = new MainWindow(provider);

        try
        {
            GlyphPath[] cells = GetCells(window);
            AssertDisplayedTime(cells, "23:52");

            provider.UtcNow = provider.UtcNow.AddMinutes(13);
            window.OnResume();

            AssertDisplayedTime(cells, "00:05");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void OnResumeKeepsActiveClockPresentation()
    {
        var provider = new MutableTimeProvider(
            new DateTimeOffset(2026, 12, 15, 17, 48, 12, TimeSpan.Zero),
            TimeZoneInfo.CreateCustomTimeZone("TestUTC+03", TimeSpan.FromHours(3), "UTC+03", "UTC+03"));
        var window = new MainWindow(provider);

        try
        {
            GlyphPath[] cells = GetCells(window);
            window.SetTimeFormat(use12Hour: true);
            window.SetDigitOpacity(35);
            window.SetTheme(useDarkTheme: true);
            AssertDisplayedTime(cells, "08:48");

            provider.UtcNow = provider.UtcNow.AddMinutes(17);
            window.OnResume();

            AssertDisplayedTime(cells, "09:05");
            Assert.IsTrue(window.Use12Hour);
            Assert.IsTrue(window.UseDarkTheme);
            Assert.AreEqual(35, window.DigitOpacityPercent);
            var glyphs = window.FindName("ClockGlyphs") as UIElement;
            Assert.IsNotNull(glyphs);
            Assert.AreEqual(0.35, glyphs.Opacity, 0.000001);
            Assert.AreEqual(1.0, window.Opacity);
            foreach (GlyphPath cell in cells)
            {
                Assert.IsTrue(glyphs.IsAncestorOf(cell), cell.Name);
                Assert.AreEqual(1.0, cell.Opacity, cell.Name);
                Assert.IsTrue(cell.Fill is SolidColorBrush { Opacity: 1 } fill && fill.Color == Colors.White, cell.Name);
                Assert.IsTrue(cell.Stroke is SolidColorBrush { Opacity: 1 } stroke && stroke.Color == Colors.Black, cell.Name);
            }
        }
        finally
        {
            window.Close();
        }
    }

    private static GlyphPath[] GetCells(MainWindow window)
    {
        return CellNames.Select(name =>
        {
            var path = window.FindName(name) as GlyphPath;
            Assert.IsNotNull(path, $"Missing WPF Path {name}.");
            return path;
        }).ToArray();
    }

    private static void AssertDisplayedTime(GlyphPath[] cells, string expected)
    {
        Assert.AreEqual(expected, string.Concat(cells.Select(cell => cell.Tag as string)));
        foreach (GlyphPath cell in cells)
        {
            Assert.IsNotNull(cell.Data, $"{cell.Name} has no glyph geometry.");
            Assert.IsFalse(cell.Data.IsEmpty(), $"{cell.Name} has empty glyph geometry.");
        }
    }

    private static Rect[] GetCellBounds(MainWindow window, GlyphPath[] cells)
    {
        var content = window.Content as FrameworkElement;
        Assert.IsNotNull(content);
        var size = new Size(window.Width, window.Height);
        content.Measure(size);
        content.Arrange(new Rect(size));
        content.UpdateLayout();

        var bounds = new Rect[cells.Length];
        for (int i = 0; i < cells.Length; i++)
        {
            GlyphPath cell = cells[i];
            Assert.IsTrue(cell.ActualWidth > 0 && cell.ActualHeight > 0, $"{cell.Name} has no layout area.");
            bounds[i] = new Rect(cell.TranslatePoint(new Point(0, 0), content), cell.RenderSize);
            if (i > 0)
            {
                Assert.IsTrue(bounds[i].Left > bounds[i - 1].Left, $"{cell.Name} is out of order.");
            }
        }

        return bounds;
    }
}

internal sealed class MutableTimeProvider(DateTimeOffset utcNow, TimeZoneInfo localTimeZone) : TimeProvider
{
    public DateTimeOffset UtcNow { get; set; } = utcNow.ToUniversalTime();

    public override DateTimeOffset GetUtcNow() => UtcNow;

    public override TimeZoneInfo LocalTimeZone { get; } = localTimeZone;
}
