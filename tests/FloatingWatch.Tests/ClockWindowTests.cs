using System;
using System.Linq;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using GlyphPath = System.Windows.Shapes.Path;

[assembly: DoNotParallelize]

namespace FloatingWatch.Tests;

[TestClass]
public sealed class ClockWindowTests
{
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

            const string expected = "07:05";
            string[] names = ["Digit1", "Digit2", "Colon", "Digit3", "Digit4"];

            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i];
                var path = window.FindName(name) as GlyphPath;
                Assert.IsNotNull(path, $"Missing WPF Path {name}.");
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
}

internal sealed class MutableTimeProvider(DateTimeOffset utcNow, TimeZoneInfo localTimeZone) : TimeProvider
{
    public DateTimeOffset UtcNow { get; set; } = utcNow.ToUniversalTime();

    public override DateTimeOffset GetUtcNow() => UtcNow;

    public override TimeZoneInfo LocalTimeZone { get; } = localTimeZone;
}
