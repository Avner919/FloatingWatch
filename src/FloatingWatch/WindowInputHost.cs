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
    private readonly Size _logicalSize;
    private nint _host;
    private nint _capture;
    private Vector _pointerOffset;
    private bool _enabled = true;
    private bool _moving;
    private bool _dpiPending;
    private bool _visible;

    internal WindowInputHost(MainWindow window)
    {
        _window = window;
        _clock = new WindowInteropHelper(window).Handle;
        _logicalSize = new Size(window.Width, window.Height);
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

    internal void SetEnabled(bool enabled)
    {
        if (_host == 0)
        {
            return;
        }

        _enabled = enabled;
        if (!enabled)
        {
            EndDrag(true);
        }

        EnableWindow(_host, enabled);
    }

    internal void Synchronize()
    {
        if (_host == 0 || !IsWindow(_clock))
        {
            return;
        }

        Rect bounds = WindowPlacement.GetBounds(_clock);
        if (WindowPlacement.GetBounds(_host) != bounds)
        {
            WindowPlacement.SetBounds(_host, bounds);
        }

        SetVisible(IsWindowVisible(_clock));
    }

    private void SetVisible(bool visible)
    {
        if (_host == 0 || _visible == visible)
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
                Synchronize();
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
                if (_enabled && _host != 0)
                {
                    _window.Dispatcher.InvokeAsync(_window.Close);
                }
                return 0;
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

        if (!_enabled || _window.IsSettingsOpen)
        {
            return false;
        }

        switch (message)
        {
            case WM_LBUTTONDOWN:
            case WM_LBUTTONDBLCLK:
                if (_capture == 0 && GetCursorPos(out NativePoint start))
                {
                    Rect bounds = WindowPlacement.GetBounds(_clock);
                    _pointerOffset = new Vector(start.X - bounds.Left, start.Y - bounds.Top);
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
                try
                {
                    MoveToPointer();
                }
                finally
                {
                    EndDrag(true);
                }
                return true;
            case WM_RBUTTONDOWN:
            case WM_RBUTTONDBLCLK:
                return true;
            case WM_RBUTTONUP:
                if (_capture == 0 && GetCursorPos(out NativePoint click))
                {
                    _window.OpenClockMenu(new Point(click.X, click.Y));
                }
                return true;
            default:
                return false;
        }
    }

    private void MoveToPointer()
    {
        if (_moving || !GetCursorPos(out NativePoint pointer))
        {
            return;
        }

        _moving = true;
        try
        {
            double left = pointer.X - _pointerOffset.X;
            double top = pointer.Y - _pointerOffset.Y;
            Rect bounds = WindowPlacement.GetBounds(_clock);
            if (bounds.Left != left || bounds.Top != top)
            {
                WindowPlacement.SetBounds(_clock, new Rect(left, top, bounds.Width, bounds.Height));
            }

            // Crossing a monitor can synchronously change the DPI and suggested position.
            ApplyLogicalSize(left, top);
            Synchronize();
        }
        finally
        {
            _moving = false;
        }
    }

    private void ApplyLogicalSize(double left, double top)
    {
        double scale = WindowPlacement.GetScale(_clock);
        var desired = new Rect(left, top, Math.Round(_logicalSize.Width * scale),
            Math.Round(_logicalSize.Height * scale));
        if (WindowPlacement.GetBounds(_clock) != desired)
        {
            WindowPlacement.SetBounds(_clock, desired);
        }
    }

    private void QueueDpiUpdate()
    {
        if (_dpiPending)
        {
            return;
        }

        _dpiPending = true;
        _window.Dispatcher.InvokeAsync(() =>
        {
            _dpiPending = false;
            if (_host == 0 || !IsWindow(_clock))
            {
                return;
            }

            if (_capture != 0)
            {
                MoveToPointer();
            }
            else
            {
                Rect bounds = WindowPlacement.GetBounds(_clock);
                ApplyLogicalSize(bounds.Left, bounds.Top);
                ClampClock();
            }
        }, DispatcherPriority.Loaded);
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

        if (clamp && _host != 0 && IsWindow(_clock))
        {
            ClampClock();
        }
    }

    private void ClampClock()
    {
        Rect clock = WindowPlacement.GetBounds(_clock);
        Rect work = WindowPlacement.GetWorkArea(clock);
        Rect adjusted = WindowPlacement.ClampToWorkArea(clock, work);
        if (adjusted != clock)
        {
            WindowPlacement.SetBounds(_clock, adjusted);
        }

        Synchronize();
    }

    public void Dispose()
    {
        if (_host == 0)
        {
            return;
        }

        _enabled = false;
        EndDrag(false);
        nint host = _host;
        _host = 0;
        if (IsWindow(_clock) && GetWindow(_clock, 4) == host)
        {
            SetOwner(_clock, 0);
        }

        RemoveWindowSubclass(host, _subclass, SubclassId);
        DestroyWindow(host);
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
