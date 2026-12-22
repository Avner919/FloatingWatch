using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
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
    private const double MinimumClockDip = 1;
    private const double MaximumClockDip = 4096;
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
    private readonly SettingsSaveCoordinator? _saves;
    private SaveFailureNotice? _notice;
    private Task? _exitTask;
    private bool _exiting;
    private bool _allowClose;
    private long _version;
    private WatchSettings _committed = WatchSettings.Default;
    private SettingsPlacement _initialPlacement = WatchSettings.Default.Placement;
    private SettingsReadStatus _readStatus = SettingsReadStatus.Valid;
    private Changes _dialogChanges;
    private Changes _unsaved;
    private bool _applyAfterDialog;
    private bool _relocating;
    private bool _displayQueued;
    private long _displayGeneration;
    private Size _sessionSize = new(180, 76);
    internal Func<ClockMonitor[]> MonitorProvider { get; set; } = WindowPlacement.GetMonitors;
    internal Func<Point>? PointerProvider { get; set; }

    [Flags]
    private enum Changes
    {
        None = 0, Theme = 1, Opacity = 2, Format = 4, Topmost = 8, Placement = 16, Size = 32
    }

    internal Task PendingSave => _exitTask ?? _saves?.PendingSave ?? Task.CompletedTask;
    internal bool HasSaveError => _saves?.HasSaveError == true;
    internal bool IsSaveNoticeVisible => _notice?.IsVisible == true;
    internal int SaveNoticeCount { get; private set; }
    internal event EventHandler? SaveErrorChanged;

    private static readonly Size[] ClockSizes = [new(180, 76), new(270, 114), new(360, 152)];
    internal int ClockSizeIndex { get; private set; }
    internal Size RequestedClockSize => _sessionSize;
    internal SettingsWindow? ActiveSettings { get; private set; }

    internal GlyphTypeface ClockTypeface { get; }
    internal bool IsSettingsOpen { get; private set; }
    internal bool Use12Hour { get; private set; }
    internal bool UseDarkTheme { get; private set; }
    internal int DigitOpacityPercent { get; private set; } = 100;
    internal MenuItem SettingsMenuItem { get; }
    internal MenuItem ExitMenuItem { get; }

    public MainWindow() : this(TimeProvider.System, CreateSettingsStore())
    {
    }

    private static ISettingsStore CreateSettingsStore()
    {
        string? appData = Environment.GetEnvironmentVariable("APPDATA");
        if (string.IsNullOrWhiteSpace(appData) || !System.IO.Path.IsPathFullyQualified(appData))
        {
            appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData,
                Environment.SpecialFolderOption.DoNotVerify);
        }

        return new SettingsStore(System.IO.Path.Combine(appData, "WinWatch", "settings.json"));
    }

    internal MainWindow(TimeProvider timeProvider) : this(timeProvider, null)
    {
    }

    internal MainWindow(TimeProvider timeProvider, ISettingsStore? store)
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
            if (!IsSettingsOpen && !_exiting)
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
        ContextMenuOpening += (_, args) => args.Handled = IsSettingsOpen || _exiting;
        if (store is not null)
        {
            SettingsLoadResult loaded = LoadSettings(store);
            _readStatus = loaded.Status;
            _committed = loaded.Settings;
            _saves = new SettingsSaveCoordinator(Dispatcher, store, loaded.Status, MergeReloadedSettings);
            _saves.SaveErrorChanged += OnSaveErrorChanged;
            _saves.Saved += OnSaved;
            ApplyPreferences(_committed);
        }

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
        _saves?.Initialize(_committed);
        UpdateDisplay();
        _inputHost.SynchronizeTopmost();

        RefreshTime();
        _timer.Start();
    }

    private static SettingsLoadResult LoadSettings(ISettingsStore store)
    {
        try
        {
            return store.Load();
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            return new(SettingsReadStatus.Unavailable, WatchSettings.Default);
        }
    }

    private void ApplyPreferences(WatchSettings settings)
    {
        SetTheme(settings.Theme == "Dark");
        SetDigitOpacity(settings.DigitOpacity);
        SetTimeFormat(settings.TimeFormat == "12-hour");
        SetAlwaysOnTop(settings.AlwaysOnTop);
        ApplySessionSize(new Size(settings.WidthDip, settings.HeightDip));
    }

    private static int FindClockSizeIndex(Size size)
    {
        for (int index = 0; index < ClockSizes.Length; index++)
        {
            if (ClockSizes[index] == size)
            {
                return index;
            }
        }

        return -1;
    }

    private void ApplySessionSize(Size size)
    {
        _sessionSize = size;
        ClockSizeIndex = FindClockSizeIndex(size);
    }

    private void SyncActiveSizeControl()
    {
        if (ActiveSettings is { IsVisible: true } settings &&
            settings.SizeControl.SelectedIndex != ClockSizeIndex)
        {
            settings.SizeControl.SelectedIndex = ClockSizeIndex;
        }
    }

    internal void QueueDisplayUpdate()
    {
        _displayGeneration++;
        if (_displayQueued || _exiting || _inputHost is null || Dispatcher.HasShutdownStarted)
        {
            return;
        }

        _displayQueued = true;
        Dispatcher.InvokeAsync(() =>
        {
            _displayQueued = false;
            UpdateDisplay();
        }, DispatcherPriority.Loaded);
    }

    private void UpdateDisplay()
    {
        if (_exiting || _source is not { IsDisposed: false } source || _inputHost is not { } host)
        {
            return;
        }

        long generation = _displayGeneration;
        try
        {
            if (host.UpdateDrag())
            {
                return;
            }

            ClockMonitor[] monitors = MonitorProvider();
            if (monitors.Length == 0)
            {
                return;
            }

            SettingsPlacement placement = _committed.Placement;
            ClockMonitor? match = placement.MonitorId == WindowPlacement.AnchorOnly ? null :
                monitors.FirstOrDefault(m => string.Equals(m.Id, placement.MonitorId, StringComparison.OrdinalIgnoreCase));
            ClockMonitor target = match ?? (placement.AnchorX is int x && placement.AnchorY is int y
                ? WindowPlacement.SelectNearestWorkArea(new Point(x, y), monitors)
                : monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors[0]);
            if (match is null && placement.MonitorId is not null && ActiveSettings is { IsVisible: true } dialog &&
                (placement.MonitorId != WindowPlacement.AnchorOnly || placement.AnchorX is int ax &&
                    placement.AnchorY is int ay && !target.WorkArea.Contains(new Point(ax, ay))))
            {
                _relocating = true;
                dialog.Close();
                return;
            }

            nint hwnd = source.Handle;
            Rect desired = WindowPlacement.RestorePlacement(placement, RequestedClockSize, target);
            if (WindowPlacement.GetBounds(hwnd) != desired)
            {
                WindowPlacement.SetBounds(hwnd, desired);
            }

            target = target with { Scale = WindowPlacement.GetScale(hwnd) };
            desired = WindowPlacement.RestorePlacement(placement, RequestedClockSize, target);
            if (WindowPlacement.GetBounds(hwnd) != desired)
            {
                WindowPlacement.SetBounds(hwnd, desired);
            }

            host.Synchronize();
            if (ActiveSettings is { IsVisible: true } settings)
            {
                host.PlaceSettings(settings);
            }

            if (generation != _displayGeneration || !host.TryGetSynchronizedBounds(out Rect actual) || actual != desired)
            {
                return;
            }

            bool first = _initialPlacement.MonitorId is null;
            bool changed = RememberPlacement(actual, target);
            if (_relocating || (first && _readStatus is SettingsReadStatus.Missing or SettingsReadStatus.RepairRequired) ||
                (changed && (!first || _readStatus == SettingsReadStatus.Valid)))
            {
                _relocating = false;
                RequestSave();
            }
        }
        catch (Win32Exception)
        {
            // Keep the stable anchor until the next display notification.
        }
    }

    private bool RememberPlacement(Rect bounds, ClockMonitor monitor)
    {
        bool sizeChanged = false;
        if (bounds.Width < Math.Round(_sessionSize.Width * monitor.Scale) ||
            bounds.Height < Math.Round(_sessionSize.Height * monitor.Scale))
        {
            double factor = Math.Min(bounds.Width / _sessionSize.Width, bounds.Height / _sessionSize.Height) / monitor.Scale;
            // FitClockSize clamps physical pixels to at least 1 px independently, so
            // an extreme aspect ratio can re-derive a DIP value below 1. The saved
            // pair must stay inside the range SettingsStore accepts on the next start.
            Size fitted = new(
                Math.Clamp(_sessionSize.Width * factor, MinimumClockDip, MaximumClockDip),
                Math.Clamp(_sessionSize.Height * factor, MinimumClockDip, MaximumClockDip));
            if (fitted != _sessionSize)
            {
                _sessionSize = fitted;
                ClockSizeIndex = FindClockSizeIndex(fitted);
                sizeChanged = true;
                if (IsSettingsOpen)
                {
                    _dialogChanges |= Changes.Size;
                    SyncActiveSizeControl();
                }
                else
                {
                    _committed = _committed with { WidthDip = fitted.Width, HeightDip = fitted.Height };
                    if (_initialPlacement.MonitorId is not null || _readStatus != SettingsReadStatus.Unavailable)
                    {
                        _unsaved |= Changes.Size;
                    }
                }
            }
        }

        SettingsPlacement actual = WindowPlacement.CapturePlacement(bounds, monitor);
        bool changed = actual != _committed.Placement;
        if (changed && (_initialPlacement.MonitorId is not null || _readStatus != SettingsReadStatus.Unavailable))
        {
            _unsaved |= Changes.Placement;
        }

        _initialPlacement = actual;
        _committed = _committed with { Placement = actual };
        return changed || sizeChanged;
    }

    private WatchSettings CompletePlacement(WatchSettings settings)
    {
        SettingsPlacement p = settings.Placement;
        return settings with
        {
            Placement = new SettingsPlacement(
                p.MonitorId ?? _initialPlacement.MonitorId,
                p.HorizontalEdge ?? _initialPlacement.HorizontalEdge,
                p.VerticalEdge ?? _initialPlacement.VerticalEdge,
                p.HorizontalOffsetDip ?? _initialPlacement.HorizontalOffsetDip,
                p.VerticalOffsetDip ?? _initialPlacement.VerticalOffsetDip,
                p.AnchorX ?? _initialPlacement.AnchorX,
                p.AnchorY ?? _initialPlacement.AnchorY)
        };
    }

    private bool CaptureCurrentPlacement()
    {
        if (_source is not { IsDisposed: false } source || _inputHost is not { } host || host.IsDragging)
        {
            return false;
        }

        try
        {
            host.Synchronize();
            if (!host.TryGetSynchronizedBounds(out Rect bounds))
            {
                return false;
            }

            ClockMonitor[] monitors = MonitorProvider();
            ClockMonitor? monitor = monitors.FirstOrDefault(m => m.WorkArea.Contains(bounds) &&
                m.Id == _committed.Placement.MonitorId) ?? monitors.FirstOrDefault(m => m.WorkArea.Contains(bounds));
            if (monitor is null)
            {
                return false;
            }

            RememberPlacement(bounds, monitor with { Scale = WindowPlacement.GetScale(source.Handle) });
            return true;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    private static WatchSettings Merge(WatchSettings disk, WatchSettings local, Changes changes) => new(
        changes.HasFlag(Changes.Theme) ? local.Theme : disk.Theme,
        changes.HasFlag(Changes.Opacity) ? local.DigitOpacity : disk.DigitOpacity,
        changes.HasFlag(Changes.Format) ? local.TimeFormat : disk.TimeFormat,
        changes.HasFlag(Changes.Topmost) ? local.AlwaysOnTop : disk.AlwaysOnTop,
        changes.HasFlag(Changes.Placement) ? local.Placement : disk.Placement,
        changes.HasFlag(Changes.Size) ? local.WidthDip : disk.WidthDip,
        changes.HasFlag(Changes.Size) ? local.HeightDip : disk.HeightDip);

    private void CommitPreferences()
    {
        if (_saves is null)
        {
            return;
        }

        var live = new WatchSettings(UseDarkTheme ? "Dark" : "Light", DigitOpacityPercent,
            Use12Hour ? "12-hour" : "24-hour", Topmost, _committed.Placement,
            _sessionSize.Width, _sessionSize.Height);
        _committed = Merge(_committed, live, _dialogChanges);
        _unsaved |= _dialogChanges;
        _dialogChanges = Changes.None;
        if (!_relocating)
        {
            if (_initialPlacement.MonitorId is null)
            {
                CaptureCurrentPlacement();
            }

            RequestSave();
        }
    }

    private void RequestSave()
    {
        if (!_exiting && _initialPlacement.MonitorId is not null)
        {
            _saves?.RequestSave(_committed, ++_version, _unsaved != Changes.None);
        }
    }

    internal void CommitClockPlacement()
    {
        if (!_exiting && CaptureCurrentPlacement())
        {
            RequestSave();
        }
    }

    private WatchSettings MergeReloadedSettings(SettingsLoadResult loaded, long version)
    {
        if (version != _version)
        {
            return _committed;
        }

        _readStatus = loaded.Status;
        _committed = Merge(CompletePlacement(loaded.Settings), _committed, _unsaved);
        if (IsSettingsOpen)
        {
            _applyAfterDialog = true;
        }
        else if (!_exiting && _source is { IsDisposed: false })
        {
            ApplyPreferences(_committed);
            QueueDisplayUpdate();
        }

        return _committed;
    }

    private void OnSaved(long version)
    {
        _readStatus = SettingsReadStatus.Valid;
        if (version == _version)
        {
            _unsaved = Changes.None;
        }
    }

    private void OnSaveErrorChanged(object? sender, EventArgs e)
    {
        SaveErrorChanged?.Invoke(this, EventArgs.Empty);
        if (!HasSaveError || _exiting)
        {
            DismissNotice();
            return;
        }

        if (_source is { IsDisposed: false } source)
        {
            try
            {
                _notice = new SaveFailureNotice(this, source.Handle);
                _notice.Show();
                SaveNoticeCount++;
            }
            catch (Win32Exception)
            {
                // Settings still reports the error if the display becomes unavailable.
                DismissNotice();
            }
        }
    }

    private void DismissNotice()
    {
        _notice?.Dismiss();
        _notice = null;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_allowClose || e.Cancel || _saves is null)
        {
            return;
        }

        if (_exiting)
        {
            e.Cancel = true;
            return;
        }

        _exiting = true;
        DismissNotice();
        _clockMenu.IsOpen = false;
        _clockMenu.IsEnabled = false;
        _inputHost?.SetEnabled(false);
        if (ActiveSettings is { IsVisible: true } dialog)
        {
            dialog.Close();
            CommitPreferences();
        }

        if (_initialPlacement.MonitorId is null && !_displayQueued)
        {
            CaptureCurrentPlacement();
        }

        if (_initialPlacement.MonitorId is not null && _unsaved != Changes.None)
        {
            _saves.RequestSave(_committed, ++_version, true);
        }

        Task flush = _saves.FlushForExitAsync();
        if (flush.IsCompletedSuccessfully)
        {
            _allowClose = true;
            return;
        }

        e.Cancel = true;
        _exitTask = Dispatcher.InvokeAsync<Task>(async () =>
        {
            try
            {
                await flush;
            }
            finally
            {
                _allowClose = true;
                Close();
            }
        }).Task.Unwrap();
    }

    private void OnVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        _inputHost?.Synchronize();
    }

    protected override void OnClosed(EventArgs e)
    {
        DismissNotice();
        if (_saves is not null)
        {
            _saves.SaveErrorChanged -= OnSaveErrorChanged;
            _saves.Saved -= OnSaved;
        }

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
        if (_exiting || IsSettingsOpen || !IsVisible || _clockMenu.IsOpen || _source is null)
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
        if (_exiting || IsSettingsOpen || _source is not { IsDisposed: false } || _inputHost is null)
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

            var settings = new SettingsWindow(this) { Owner = this };
            ActiveSettings = settings;
            // Apply physical bounds again after WPF has adopted the target monitor's DPI.
            settings.SourceInitialized += (_, _) => _inputHost?.PlaceSettings(settings);
            settings.Loaded += (_, _) => _inputHost?.PlaceSettings(settings);
            settings.ShowDialog();
            if (!_exiting)
            {
                CommitPreferences();
            }
        }
        finally
        {
            ActiveSettings = null;
            IsSettingsOpen = false;
            if (_applyAfterDialog && !_exiting)
            {
                _applyAfterDialog = false;
                ApplyPreferences(_committed);
                QueueDisplayUpdate();
            }

            if (_relocating && !_exiting)
            {
                UpdateDisplay();
            }

            _inputHost?.SetEnabled(!_exiting);
            _clockMenu.IsEnabled = !_exiting;
            ContextMenuService.SetIsEnabled(this, !_exiting);
            _inputHost?.SynchronizeTopmost();
            _inputHost?.Synchronize();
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

        const int WM_DISPLAYCHANGE = 0x007E;
        const int WM_SETTINGCHANGE = 0x001A;
        const int SPI_SETWORKAREA = 0x002F;
        if (message == WM_DISPLAYCHANGE || (message == WM_SETTINGCHANGE && wParam == SPI_SETWORKAREA))
        {
            QueueDisplayUpdate();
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

    internal void SetClockSize(int sizeIndex, SettingsWindow? settings)
    {
        if ((uint)sizeIndex >= (uint)ClockSizes.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(sizeIndex));
        }

        Size requested = ClockSizes[sizeIndex];
        bool changed = requested != _sessionSize;
        _sessionSize = requested;
        ClockSizeIndex = sizeIndex;
        if (changed)
        {
            if (IsSettingsOpen)
            {
                _dialogChanges |= Changes.Size;
            }
            else
            {
                _committed = _committed with { WidthDip = requested.Width, HeightDip = requested.Height };
                _unsaved |= Changes.Size;
            }
        }

        if (_inputHost is null)
        {
            Width = RequestedClockSize.Width;
            Height = RequestedClockSize.Height;
            return;
        }

        _inputHost.ApplyRequestedSize();
        if (!_displayQueued && !_relocating)
        {
            CaptureCurrentPlacement();
        }

        if (settings is not null && settings != ActiveSettings)
        {
            _inputHost.PlaceSettings(settings);
        }

        if (changed && !IsSettingsOpen)
        {
            RequestSave();
        }

        SyncActiveSizeControl();
    }

    internal void SetAlwaysOnTop(bool enabled)
    {
        if (IsSettingsOpen && Topmost != enabled)
        {
            _dialogChanges |= Changes.Topmost;
        }

        Topmost = enabled;
        _inputHost?.SynchronizeTopmost();
    }

    internal void SetTheme(bool useDarkTheme)
    {
        if (IsSettingsOpen && UseDarkTheme != useDarkTheme)
        {
            _dialogChanges |= Changes.Theme;
        }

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
        int normalized = NormalizeDigitOpacity(percent);
        if (IsSettingsOpen && DigitOpacityPercent != normalized)
        {
            _dialogChanges |= Changes.Opacity;
        }

        DigitOpacityPercent = normalized;
        ClockGlyphs.Opacity = DigitOpacityPercent / 100.0;
    }

    internal void SetTimeFormat(bool use12Hour)
    {
        if (IsSettingsOpen && Use12Hour != use12Hour)
        {
            _dialogChanges |= Changes.Format;
        }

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
