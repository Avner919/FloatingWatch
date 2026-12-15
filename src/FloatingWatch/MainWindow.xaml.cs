using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using FloatingWatch.Core;

namespace FloatingWatch;

public partial class MainWindow : Window
{
    private const double DigitWidth = 38;
    private const double ColonWidth = 16;
    private const double GlyphPadding = 2;
    private const double DesignEmSize = 100;
    private const int WM_POWERBROADCAST = 0x0218;
    private const int PBT_APMRESUMEAUTOMATIC = 0x0012;
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_APPWINDOW = 0x00040000;

    private readonly ClockTime _clock;
    private readonly Dictionary<char, Geometry> _glyphs;
    private readonly Path[] _cells;
    private readonly DispatcherTimer _timer;
    private HwndSource? _source;
    private string? _displayedTime;

    internal GlyphTypeface ClockTypeface { get; }

    public MainWindow() : this(TimeProvider.System)
    {
    }

    internal MainWindow(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        InitializeComponent();

        WindowPlacement.PlaceInitial(this);
        _clock = new ClockTime(timeProvider);
        _cells = [Digit1, Digit2, Colon, Digit3, Digit4];
        ClockTypeface = new GlyphTypeface(new Uri(
            "pack://application:,,,/FloatingWatch;component/Fonts/Comforter-Regular.ttf",
            UriKind.Absolute));
        _glyphs = CreateGlyphs();
        _timer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _timer.Tick += OnTimerTick;
        RefreshTime();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        nint hwnd = new WindowInteropHelper(this).Handle;
        ApplyToolWindowStyle(hwnd);
        _source = HwndSource.FromHwnd(hwnd)
            ?? throw new InvalidOperationException("The clock window has no HWND source.");
        _source.AddHook(WindowProc);
        RefreshTime();
        _timer.Start();
    }

    protected override void OnClosed(EventArgs e)
    {
        _timer.Stop();
        _timer.Tick -= OnTimerTick;
        if (_source is { IsDisposed: false })
        {
            _source.RemoveHook(WindowProc);
        }

        _source = null;
        base.OnClosed(e);
    }

    private void OnTimerTick(object? sender, EventArgs e) => RefreshTime();

    internal void OnResume() => RefreshTime();

    private nint WindowProc(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == WM_POWERBROADCAST && wParam == PBT_APMRESUMEAUTOMATIC)
        {
            // HwndSource dispatches the hook on the window's UI thread.
            Dispatcher.Invoke(OnResume);
        }

        return 0;
    }

    private static void ApplyToolWindowStyle(nint hwnd)
    {
        int style = GetWindowLongW(hwnd, GWL_EXSTYLE);
        if (style == 0 && Marshal.GetLastPInvokeError() is int readError and not 0)
        {
            throw new Win32Exception(readError);
        }

        int updatedStyle = (style | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW;
        if (updatedStyle != style &&
            SetWindowLongW(hwnd, GWL_EXSTYLE, updatedStyle) == 0 &&
            Marshal.GetLastPInvokeError() is int writeError and not 0)
        {
            throw new Win32Exception(writeError);
        }
    }

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern int GetWindowLongW(nint hwnd, int index);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern int SetWindowLongW(nint hwnd, int index, int value);

    internal void RefreshTime()
    {
        string time = _clock.ReadLocalTime();
        if (time == _displayedTime)
        {
            return;
        }

        for (int i = 0; i < _cells.Length; i++)
        {
            char character = time[i];
            if (_displayedTime is not null && _displayedTime[i] == character)
            {
                continue;
            }

            _cells[i].Data = _glyphs[character];
            _cells[i].Tag = character.ToString();
        }

        _displayedTime = time;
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
