using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace FloatingWatch;

// A non-rendering owner receives input where Windows skips zero-alpha clock pixels.
internal sealed class WindowInputHost : IDisposable
{
    private const uint WS_POPUP = 0x80000000;
    private const uint WS_EX_NOREDIRECTIONBITMAP = 0x00200000;
    private const uint WS_EX_TOOLWINDOW = 0x00000080;
    private const uint WS_EX_TOPMOST = 0x00000008;
    private const int GWLP_HWNDPARENT = -8;
    private const int GWL_EXSTYLE = -20;
    private const uint GW_OWNER = 4;
    private const uint GW_HWNDNEXT = 2;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_NOOWNERZORDER = 0x0200;
    private const uint OrderFlags = SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE | SWP_NOOWNERZORDER;
    private static readonly nint HWND_TOPMOST = -1;
    private static readonly nint HWND_NOTOPMOST = -2;
    private const int WM_PAINT = 0x000F;
    private const int WM_CLOSE = 0x0010;
    private const int WM_CANCELMODE = 0x001F;
    private const int WM_ERASEBKGND = 0x0014;
    private const int WM_SHOWWINDOW = 0x0018;
    private const int WM_WINDOWPOSCHANGED = 0x0047;
    private const int WM_NCHITTEST = 0x0084;
    private const int WM_MOUSEMOVE = 0x0200;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_LBUTTONDBLCLK = 0x0203;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_RBUTTONUP = 0x0205;
    private const int WM_RBUTTONDBLCLK = 0x0206;
    private const int WM_CAPTURECHANGED = 0x0215;
    private const int WM_DPICHANGED = 0x02E0;
    private const int WM_DESTROY = 0x0002;
    private const int SW_HIDE = 0;
    private const int SW_SHOWNOACTIVATE = 4;
    private const int HTCLIENT = 1;
    private const int MK_LBUTTON = 1;
    private const nuint SubclassId = 1;

    private readonly MainWindow _window;
    private readonly nint _clock;
    private readonly SubclassProc _subclass;
    private bool _synchronizing;
    private bool _changingOrder;
    private bool _retryPending;
    private bool _placingSettings;
    private nint _host;
    private nint _capture;
    private Point _relativeGrab;
    private Point? _releasedPointer;
    private bool _enabled = true;
    private bool _moving;
    private long _dpiGeneration;
    internal bool IsDragging => _capture != 0 || _releasedPointer.HasValue;
    private bool _visible;

    internal WindowInputHost(MainWindow window)
    {
        _window = window;
        _clock = new WindowInteropHelper(window).Handle;
        _subclass = HostProc;
        Rect bounds = WindowPlacement.GetBounds(_clock);
        uint style = WS_EX_NOREDIRECTIONBITMAP | WS_EX_TOOLWINDOW;
        if (window.Topmost)
        {
            style |= WS_EX_TOPMOST;
        }

        // The system STATIC class needs no application-wide class registration.
        // Its subclass suppresses all painting and supplies a client hit target.
        _host = CreateWindowExW(style, "STATIC", string.Empty, WS_POPUP,
            (int)bounds.Left, (int)bounds.Top, (int)bounds.Width, (int)bounds.Height,
            0, 0, 0, 0);
        if (_host == 0)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        try
        {
            if (!SetWindowSubclass(_host, _subclass, SubclassId, 0))
            {
                throw new InvalidOperationException("Cannot attach the clock input handler.");
            }

            SetOwner(_clock, _host);
        }
        catch
        {
            RemoveWindowSubclass(_host, _subclass, SubclassId);
            DestroyWindow(_host);
            _host = 0;
            throw;
        }
    }

    private bool HasLivePair => _host != 0 && IsWindow(_clock) && IsWindow(_host) &&
        GetWindow(_clock, GW_OWNER) == _host;

    internal bool TryGetSynchronizedBounds(out Rect bounds)
    {
        bounds = Rect.Empty;
        if (!HasLivePair)
        {
            return false;
        }

        bounds = WindowPlacement.GetBounds(_clock);
        return bounds.Width > 0 && bounds.Height > 0 && bounds == WindowPlacement.GetBounds(_host);
    }

    internal void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        if (!enabled)
        {
            EndDrag(true);
        }

        if (HasLivePair)
        {
            EnableWindow(_host, enabled);
        }
    }

    private void RecoverPlacement()
    {
        _releasedPointer = null;
        EndDrag(false);
        if (_retryPending || _host == 0 || _window.Dispatcher.HasShutdownStarted)
        {
            return;
        }

        _retryPending = true;
        _window.Dispatcher.InvokeAsync(() =>
        {
            try
            {
                if (HasLivePair)
                {
                    ApplyRequestedSize();
                    SynchronizeTopmost();
                }
            }
            finally
            {
                _retryPending = false;
            }
        }, DispatcherPriority.Loaded);
    }

    private static Rect GetValidWorkArea(Rect bounds)
    {
        Rect work = WindowPlacement.GetWorkArea(bounds);
        if (work.IsEmpty || work.Width < 1 || work.Height < 1)
        {
            throw new Win32Exception(1168);
        }

        return work;
    }

    internal static Size FitClockSize(Size requested, Rect work, double scale)
    {
        if (!double.IsFinite(scale) || scale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(scale));
        }

        if (requested.IsEmpty || !double.IsFinite(requested.Width) || !double.IsFinite(requested.Height) ||
            requested.Width <= 0 || requested.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(requested));
        }

        if (work.IsEmpty || !double.IsFinite(work.Width) || !double.IsFinite(work.Height) ||
            work.Width < 1 || work.Height < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(work));
        }

        double width = Math.Floor(work.Width);
        double height = Math.Floor(work.Height);
        double reserve = Math.Ceiling(8 * scale) + Math.Min(Math.Ceiling(104 * scale), Math.Floor(height / 4));
        double budget = height - 2 * reserve;
        if (budget < 1)
        {
            budget = height;
        }

        double factor = Math.Min(scale, Math.Min(width / requested.Width, budget / requested.Height));
        return new Size(Math.Clamp(Math.Round(requested.Width * factor), 1, width),
            Math.Clamp(Math.Round(requested.Height * factor), 1, budget));
    }

    internal void ApplyRequestedSize()
    {
        if (!HasLivePair)
        {
            RecoverPlacement();
            return;
        }

        if (_moving)
        {
            QueueDpiUpdate();
            return;
        }

        if (_capture != 0)
        {
            MoveToPointer();
            return;
        }

        _moving = true;
        try
        {
            Rect current = WindowPlacement.GetBounds(_clock);
            Rect work = GetValidWorkArea(current);
            Size size = FitClockSize(_window.RequestedClockSize, work, WindowPlacement.GetScale(_clock));
            Rect desired = WindowPlacement.ClampToWorkArea(new Rect(current.Location, size), work);
            if (desired != current)
            {
                WindowPlacement.SetBounds(_clock, desired);
            }

            Synchronize();
            if (_window.ActiveSettings is { } settings)
            {
                PlaceSettings(settings);
            }
        }
        catch (Win32Exception)
        {
            RecoverPlacement();
        }
        finally
        {
            _moving = false;
        }
    }

    internal void PlaceSettings(SettingsWindow settings)
    {
        if (_placingSettings || !HasLivePair)
        {
            return;
        }

        nint dialog = new WindowInteropHelper(settings).Handle;
        if (dialog == 0 || !IsWindow(dialog) || GetWindow(dialog, GW_OWNER) != _clock)
        {
            return;
        }

        _placingSettings = true;
        try
        {
            Rect clock = WindowPlacement.GetBounds(_clock);
            Rect desired = SettingsWindow.PlaceSettings(clock, GetValidWorkArea(clock),
                WindowPlacement.GetScale(_clock));
            if (WindowPlacement.GetBounds(dialog) != desired)
            {
                WindowPlacement.SetBounds(dialog, desired);
            }
        }
        catch (Win32Exception)
        {
            RecoverPlacement();
        }
        finally
        {
            _placingSettings = false;
        }
    }

    private static bool IsTopmost(nint hwnd)
    {
        int style = GetWindowLongW(hwnd, GWL_EXSTYLE);
        if (style == 0 && Marshal.GetLastPInvokeError() is int error and not 0)
        {
            throw new Win32Exception(error);
        }

        return (style & WS_EX_TOPMOST) != 0;
    }

    private static void SetOrder(nint hwnd, nint after)
    {
        if (!SetWindowPos(hwnd, after, 0, 0, 0, 0, OrderFlags))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    internal void SynchronizeTopmost()
    {
        if (_changingOrder || _host == 0)
        {
            return;
        }

        if (!HasLivePair)
        {
            RecoverPlacement();
            return;
        }

        _changingOrder = true;
        try
        {
            bool enabled = _window.Topmost;
            nint band = enabled ? HWND_TOPMOST : HWND_NOTOPMOST;
            // Promoting an owner also promotes its owned windows. Demotion propagates
            // in the opposite direction, so re-read the second style after the first call.
            nint first = enabled ? _host : _clock;
            nint second = enabled ? _clock : _host;
            if (IsTopmost(first) != enabled)
            {
                SetOrder(first, band);
            }

            if (!HasLivePair)
            {
                RecoverPlacement();
                return;
            }

            if (IsTopmost(second) != enabled)
            {
                SetOrder(second, band);
            }

            if (HasLivePair && GetWindow(_clock, GW_HWNDNEXT) != _host)
            {
                SetOrder(_host, _clock);
            }

            if (!HasLivePair || IsTopmost(_clock) != enabled || IsTopmost(_host) != enabled)
            {
                RecoverPlacement();
            }
        }
        catch (Win32Exception)
        {
            RecoverPlacement();
        }
        finally
        {
            _changingOrder = false;
        }
    }

    internal void Synchronize()
    {
        if (_synchronizing || _host == 0)
        {
            return;
        }

        if (!HasLivePair)
        {
            RecoverPlacement();
            return;
        }

        _synchronizing = true;
        try
        {
            Rect bounds = WindowPlacement.GetBounds(_clock);
            if (WindowPlacement.GetBounds(_host) != bounds)
            {
                WindowPlacement.SetBounds(_host, bounds);
            }

            SetVisible(IsWindowVisible(_clock));
        }
        catch (Win32Exception)
        {
            RecoverPlacement();
        }
        finally
        {
            _synchronizing = false;
        }
    }

    private void SetVisible(bool visible)
    {
        if (_host == 0 || !IsWindow(_host) || _visible == visible)
        {
            return;
        }

        _visible = visible;
        if (!visible)
        {
            EndDrag(false);
        }

        ShowWindow(_host, visible ? SW_SHOWNOACTIVATE : SW_HIDE);
    }

    internal void ProcessClockMessage(nint hwnd, int message, nint wParam, ref bool handled)
    {
        if (_host == 0)
        {
            return;
        }

        switch (message)
        {
            case WM_SHOWWINDOW:
                SetVisible(wParam != 0);
                break;
            case WM_WINDOWPOSCHANGED:
                if (!_moving && !_changingOrder)
                {
                    Synchronize();
                }
                break;
            case WM_DPICHANGED:
                // Let WPF update its render transform before enforcing the DIP size.
                QueueDpiUpdate();
                break;
            case WM_DESTROY:
                EndDrag(false);
                SetVisible(false);
                break;
            default:
                handled |= ProcessMouse(hwnd, message, wParam);
                break;
        }
    }

    private nint HostProc(nint hwnd, uint message, nint wParam, nint lParam,
        nuint subclassId, nuint referenceData)
    {
        switch (message)
        {
            case WM_NCHITTEST:
                return HTCLIENT;
            case WM_ERASEBKGND:
                return 1;
            case WM_PAINT:
                ValidateRect(hwnd, 0);
                return 0;
            case WM_CLOSE:
                if (_enabled && HasLivePair)
                {
                    _window.Dispatcher.InvokeAsync(() =>
                    {
                        if (_enabled && !_window.IsSettingsOpen && HasLivePair)
                        {
                            _window.Close();
                        }
                    });
                }
                return 0;
            case WM_DESTROY:
                EndDrag(false);
                break;
            case WM_DPICHANGED:
                // The visual HWND is authoritative for the pair's physical bounds.
                return 0;
        }

        if (ProcessMouse(hwnd, (int)message, wParam))
        {
            return 0;
        }

        return DefSubclassProc(hwnd, message, wParam, lParam);
    }

    private bool ProcessMouse(nint hwnd, int message, nint wParam)
    {
        if (_host == 0)
        {
            return false;
        }

        if (message == WM_CAPTURECHANGED || message == WM_CANCELMODE)
        {
            if (_capture == hwnd)
            {
                EndDrag(true);
            }

            return false;
        }

        if (!_enabled || _window.IsSettingsOpen || message < WM_MOUSEMOVE || message > WM_RBUTTONDBLCLK)
        {
            return false;
        }

        if (!HasLivePair)
        {
            RecoverPlacement();
            return false;
        }

        try
        {
            return HandleMouse(hwnd, message, wParam);
        }
        catch (Win32Exception)
        {
            RecoverPlacement();
            return true;
        }
    }

    private bool HandleMouse(nint hwnd, int message, nint wParam)
    {
        switch (message)
        {
            case WM_LBUTTONDOWN:
            case WM_LBUTTONDBLCLK:
                if (!IsDragging && TryGetPointer(out Point start))
                {
                    Rect bounds = WindowPlacement.GetBounds(_clock);
                    _relativeGrab = new Point(Math.Clamp((start.X - bounds.Left) / bounds.Width, 0, 1),
                        Math.Clamp((start.Y - bounds.Top) / bounds.Height, 0, 1));
                    SetCapture(hwnd);
                    if (GetCapture() == hwnd)
                    {
                        _capture = hwnd;
                    }
                }
                return true;
            case WM_MOUSEMOVE when _capture == hwnd:
                if ((wParam & MK_LBUTTON) == 0 || GetCapture() != hwnd)
                {
                    EndDrag(true);
                }
                else
                {
                    MoveToPointer();
                }
                return true;
            case WM_LBUTTONUP when _capture == hwnd:
                if (GetCapture() == hwnd && TryGetPointer(out Point release))
                {
                    _releasedPointer = release;
                    EndDrag(false);
                    QueueDpiUpdate();
                }
                else
                {
                    EndDrag(true);
                }
                return true;
            case WM_RBUTTONDOWN:
            case WM_RBUTTONDBLCLK:
                return true;
            case WM_RBUTTONUP:
                if (!IsDragging && GetCursorPos(out NativePoint click))
                {
                    _window.OpenClockMenu(new Point(click.X, click.Y));
                }
                return true;
            default:
                return false;
        }
    }

    private bool TryGetPointer(out Point pointer)
    {
        if (_window.PointerProvider is { } provider)
        {
            pointer = provider();
            return double.IsFinite(pointer.X) && double.IsFinite(pointer.Y);
        }

        bool success = GetCursorPos(out NativePoint native);
        pointer = new Point(native.X, native.Y);
        return success;
    }

    private void MoveToPointer()
    {
        if (_moving || !IsDragging)
        {
            return;
        }

        Point pointer;
        if (_releasedPointer is Point release)
        {
            pointer = release;
        }
        else if (!HasLivePair || GetCapture() != _capture || !TryGetPointer(out pointer))
        {
            RecoverPlacement();
            return;
        }

        _moving = true;
        try
        {
            Rect current = WindowPlacement.GetBounds(_clock);
            Rect candidate = AtPointer(pointer, current.Size, _relativeGrab);
            Rect work = GetValidWorkArea(candidate);
            Size size = FitClockSize(_window.RequestedClockSize, work, WindowPlacement.GetScale(_clock));
            Rect desired = AtPointer(pointer, size, _relativeGrab);
            if (current != desired)
            {
                WindowPlacement.SetBounds(_clock, desired);
            }

            // WM_DPICHANGED may have replaced the requested bounds synchronously.
            // Mirror the actual rectangle now and refit after WPF updates its transform.
            Synchronize();
        }
        catch (Win32Exception)
        {
            RecoverPlacement();
        }
        finally
        {
            _moving = false;
        }
    }

    internal static Rect AtPointer(Point pointer, Size physicalSize, Point relativeGrab) =>
        new(Math.Round(pointer.X - relativeGrab.X * physicalSize.Width),
            Math.Round(pointer.Y - relativeGrab.Y * physicalSize.Height), physicalSize.Width, physicalSize.Height);

    private void QueueDpiUpdate()
    {
        if (_host != 0)
        {
            _dpiGeneration++;
            _window.QueueDisplayUpdate();
        }
    }

    internal bool UpdateDrag()
    {
        if (!IsDragging || !HasLivePair)
        {
            return false;
        }

        long generation = _dpiGeneration;
        MoveToPointer();
        if (_releasedPointer.HasValue && generation == _dpiGeneration)
        {
            ApplyRequestedSize();
            if (_releasedPointer.HasValue && generation == _dpiGeneration && TryGetSynchronizedBounds(out Rect bounds) &&
                GetValidWorkArea(bounds).Contains(bounds))
            {
                _releasedPointer = null;
                _window.CommitClockPlacement();
            }
        }

        return true;
    }

    private void EndDrag(bool clamp)
    {
        nint captured = _capture;
        _capture = 0;
        if (captured == 0)
        {
            return;
        }

        // ReleaseCapture synchronously sends WM_CAPTURECHANGED.
        if (GetCapture() == captured)
        {
            ReleaseCapture();
        }

        if (clamp && _host != 0)
        {
            ApplyRequestedSize();
        }
    }

    public void Dispose()
    {
        if (_host == 0)
        {
            return;
        }

        _enabled = false;
        _releasedPointer = null;
        EndDrag(false);
        nint host = _host;
        _host = 0;
        if (IsWindow(_clock) && GetWindow(_clock, GW_OWNER) == host)
        {
            SetOwner(_clock, 0);
        }

        if (IsWindow(host))
        {
            RemoveWindowSubclass(host, _subclass, SubclassId);
            DestroyWindow(host);
        }
        GC.KeepAlive(_subclass);
    }

    private static void SetOwner(nint hwnd, nint owner)
    {
        nint previous = IntPtr.Size == 8
            ? SetWindowLongPtrW(hwnd, GWLP_HWNDPARENT, owner)
            : SetWindowLongW(hwnd, GWLP_HWNDPARENT, (int)owner);
        if (previous == 0 && Marshal.GetLastPInvokeError() is int error and not 0)
        {
            throw new Win32Exception(error);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint SubclassProc(nint hwnd, uint message, nint wParam, nint lParam,
        nuint subclassId, nuint referenceData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern nint CreateWindowExW(uint extendedStyle, string className, string title,
        uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [DllImport("comctl32.dll", ExactSpelling = true)]
    private static extern bool SetWindowSubclass(nint hwnd, SubclassProc callback, nuint id, nuint data);

    [DllImport("comctl32.dll", ExactSpelling = true)]
    private static extern bool RemoveWindowSubclass(nint hwnd, SubclassProc callback, nuint id);

    [DllImport("comctl32.dll", ExactSpelling = true)]
    private static extern nint DefSubclassProc(nint hwnd, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern nint SetWindowLongPtrW(nint hwnd, int index, nint value);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern int SetWindowLongW(nint hwnd, int index, int value);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern int GetWindowLongW(nint hwnd, int index);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool SetWindowPos(nint hwnd, nint insertAfter, int x, int y,
        int width, int height, uint flags);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetWindow(nint hwnd, uint command);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool IsWindow(nint hwnd);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool ShowWindow(nint hwnd, int command);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool EnableWindow(nint hwnd, bool enabled);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool DestroyWindow(nint hwnd);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool ValidateRect(nint hwnd, nint rect);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool GetCursorPos(out NativePoint point);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint SetCapture(nint hwnd);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetCapture();

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool ReleaseCapture();
}
