using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using FloatingWatch.Core;

namespace FloatingWatch;

public partial class MainWindow : Window
{
    private const double DigitWidth = 38;
    private const double ColonWidth = 16;
    private const double GlyphPadding = 2;
    private const double DesignEmSize = 100;

    private readonly ClockTime _clock;
    private readonly Dictionary<char, Geometry> _glyphs;
    private readonly Path[] _cells;

    internal GlyphTypeface ClockTypeface { get; }

    public MainWindow() : this(TimeProvider.System)
    {
    }

    internal MainWindow(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        InitializeComponent();

        _clock = new ClockTime(timeProvider);
        _cells = [Digit1, Digit2, Colon, Digit3, Digit4];
        ClockTypeface = new GlyphTypeface(new Uri(
            "pack://application:,,,/FloatingWatch;component/Fonts/Comforter-Regular.ttf",
            UriKind.Absolute));
        _glyphs = CreateGlyphs();
        RefreshTime();
    }

    internal void RefreshTime()
    {
        string time = _clock.ReadLocalTime();
        for (int i = 0; i < _cells.Length; i++)
        {
            char character = time[i];
            _cells[i].Data = _glyphs[character];
            _cells[i].Tag = character.ToString();
        }
    }

    private Dictionary<char, Geometry> CreateGlyphs()
    {
        var glyphs = new Dictionary<char, Geometry>();
        Rect inkBounds = Rect.Empty;

        foreach (char character in "0123456789:")
        {
            ushort glyphIndex = ClockTypeface.CharacterToGlyphMap[character];
            Geometry outline = ClockTypeface.GetGlyphOutline(
                glyphIndex, DesignEmSize, DesignEmSize).Clone();
            glyphs.Add(character, outline);
            inkBounds.Union(outline.Bounds);
        }

        // Measure the entire alphabet once so the baseline stays fixed across time changes.
        double scaleY = (Height - 2 * GlyphPadding) / inkBounds.Height;
        double baseline = GlyphPadding - inkBounds.Top * scaleY;

        foreach (var (character, outline) in glyphs)
        {
            double cellWidth = character == ':' ? ColonWidth : DigitWidth;
            Rect bounds = outline.Bounds;
            double scaleX = Math.Min(scaleY, (cellWidth - 2 * GlyphPadding) / bounds.Width);
            double offsetX = (cellWidth - bounds.Width * scaleX) / 2 - bounds.Left * scaleX;

            outline.Transform = new MatrixTransform(scaleX, 0, 0, scaleY, offsetX, baseline);
            outline.Freeze();
        }

        return glyphs;
    }
}
