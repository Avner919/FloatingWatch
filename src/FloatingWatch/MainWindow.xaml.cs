using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
    private const double DesignHeight = 76;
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
    private readonly ContextMenu _clockMenu;
    private HwndSource? _source;
    private WindowInputHost? _inputHost;
    private string? _displayedTime;

    internal GlyphTypeface ClockTypeface { get; }
    internal bool IsSettingsOpen { get; private set; }
    internal bool Use12Hour { get; private set; }
    internal bool UseDarkTheme { get; private set; }
    internal int DigitOpacityPercent { get; private set; } = 100;
    internal MenuItem SettingsMenuItem { get; }
    internal MenuItem ExitMenuItem { get; }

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

        SettingsMenuItem = new MenuItem { Name = nameof(SettingsMenuItem), Header = "Settings…" };
        ExitMenuItem = new MenuItem { Name = nameof(ExitMenuItem), Header = "Exit" };
        SettingsMenuItem.Click += (_, _) => ShowSettings();
        ExitMenuItem.Click += (_, _) =>
        {
            if (!IsSettingsOpen)
            {
                Close();
            }
        };
        _clockMenu = new ContextMenu
        {
            PlacementTarget = this,
            Placement = PlacementMode.RelativePoint,
            Items = { SettingsMenuItem, ExitMenuItem }
        };
        ContextMenu = _clockMenu;
        RegisterName(nameof(SettingsMenuItem), SettingsMenuItem);
        RegisterName(nameof(ExitMenuItem), ExitMenuItem);
        ContextMenuOpening += (_, args) => args.Handled = IsSettingsOpen;
        RefreshTime();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        nint hwnd = new WindowInteropHelper(this).Handle;
        ApplyToolWindowStyle(hwnd);
        _source = HwndSource.FromHwnd(hwnd)
            ?? throw new InvalidOperationException("The clock window has no HWND source.");
        _inputHost = new WindowInputHost(this);
        _source.AddHook(WindowProc);
        IsVisibleChanged += OnVisibilityChanged;
        _inputHost.Synchronize();
        RefreshTime();
        _timer.Start();
    }

    private void OnVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        _inputHost?.Synchronize();
    }

    protected override void OnClosed(EventArgs e)
    {
        _timer.Stop();
        _timer.Tick -= OnTimerTick;
        IsVisibleChanged -= OnVisibilityChanged;
        _clockMenu.IsOpen = false;
        if (_source is { IsDisposed: false })
        {
            _source.RemoveHook(WindowProc);
        }

        _source = null;
        _inputHost?.Dispose();
        _inputHost = null;
        base.OnClosed(e);
    }

    internal void OpenClockMenu(Point screenPoint)
    {
        if (IsSettingsOpen || !IsVisible || _clockMenu.IsOpen || _source is null)
        {
            return;
        }

        Point local = PointFromScreen(screenPoint);
        _clockMenu.Placement = PlacementMode.RelativePoint;
        _clockMenu.PlacementTarget = this;
        _clockMenu.HorizontalOffset = local.X;
        _clockMenu.VerticalOffset = local.Y;
        _clockMenu.IsOpen = true;
    }

    internal void ShowSettings()
    {
        if (IsSettingsOpen || _source is not { IsDisposed: false } source || _inputHost is null)
        {
            return;
        }

        IsSettingsOpen = true;
        try
        {
            _clockMenu.IsOpen = false;
            _clockMenu.IsEnabled = false;
            ContextMenuService.SetIsEnabled(this, false);
            _inputHost.SetEnabled(false);

            Rect clock = WindowPlacement.GetBounds(source.Handle);
            Rect work = WindowPlacement.GetWorkArea(clock);
            double scale = WindowPlacement.GetScale(source.Handle);
            Rect bounds = SettingsWindow.PlaceSettings(clock, work, scale);
            var settings = new SettingsWindow(this)
            {
                Owner = this,
                Width = bounds.Width / scale,
                Height = bounds.Height / scale,
                Left = bounds.Left / scale,
                Top = bounds.Top / scale
            };
            // Apply screen pixels directly once the dialog has an HWND. WPF's initial
            // logical coordinates can use a different monitor's transform.
            settings.SourceInitialized += (_, _) =>
                WindowPlacement.SetBounds(new WindowInteropHelper(settings).Handle, bounds);
            settings.Loaded += (_, _) =>
                WindowPlacement.SetBounds(new WindowInteropHelper(settings).Handle, bounds);
            settings.ShowDialog();
        }
        finally
        {
            IsSettingsOpen = false;
            _inputHost?.SetEnabled(true);
            _clockMenu.IsEnabled = true;
            ContextMenuService.SetIsEnabled(this, true);
        }
    }

    private void OnTimerTick(object? sender, EventArgs e) => RefreshTime();

    internal void OnResume() => RefreshTime();

    private nint WindowProc(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == WM_POWERBROADCAST && wParam == PBT_APMRESUMEAUTOMATIC)
        {
            Dispatcher.Invoke(OnResume);
        }

        _inputHost?.ProcessClockMessage(hwnd, message, wParam, ref handled);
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

    internal void SetTheme(bool useDarkTheme)
    {
        UseDarkTheme = useDarkTheme;
        foreach (Path cell in _cells)
        {
            cell.Fill = useDarkTheme ? Brushes.White : Brushes.Black;
            cell.Stroke = useDarkTheme ? Brushes.Black : Brushes.White;
        }
    }

    internal static int NormalizeDigitOpacity(double percent) =>
        (int)Math.Round(Math.Clamp(percent, 20.0, 100.0) / 5.0, MidpointRounding.AwayFromZero) * 5;

    internal void SetDigitOpacity(int percent)
    {
        DigitOpacityPercent = NormalizeDigitOpacity(percent);
        ClockGlyphs.Opacity = DigitOpacityPercent / 100.0;
    }

    internal void SetTimeFormat(bool use12Hour)
    {
        Use12Hour = use12Hour;
        RefreshTime();
    }

    internal void RefreshTime()
    {
        string time = _clock.ReadLocalTime(Use12Hour);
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
        AutomationProperties.SetName(this, $"FloatingWatch, {time}");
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

        double scaleY = (DesignHeight - 2 * GlyphPadding) / inkBounds.Height;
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
