using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;

namespace FloatingWatch;

internal static class WindowPlacement
{
    private const double InitialMargin = 24;
    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_NOOWNERZORDER = 0x0200;

    internal static void PlaceInitial(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);

        Rect workArea = SystemParameters.WorkArea;
        window.Left = Math.Max(workArea.Left, workArea.Right - window.Width - InitialMargin);
        window.Top = Math.Max(workArea.Top, Math.Min(workArea.Top + InitialMargin,
            workArea.Bottom - window.Height));
    }

    internal static Rect ClampToWorkArea(Rect clock, Rect work)
    {
        if (clock.IsEmpty || work.IsEmpty)
        {
            return clock;
        }

        double left = Math.Clamp(clock.Left, work.Left, Math.Max(work.Left, work.Right - clock.Width));
        double top = Math.Clamp(clock.Top, work.Top, Math.Max(work.Top, work.Bottom - clock.Height));
        return new Rect(left, top, clock.Width, clock.Height);
    }

    internal static Rect GetBounds(nint hwnd)
    {
        if (!GetWindowRect(hwnd, out NativeRect bounds))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        return bounds.ToRect();
    }

    internal static Rect GetWorkArea(Rect clock)
    {
        var bounds = new NativeRect
        {
            Left = (int)Math.Floor(clock.Left),
            Top = (int)Math.Floor(clock.Top),
            Right = (int)Math.Ceiling(clock.Right),
            Bottom = (int)Math.Ceiling(clock.Bottom)
        };
        nint monitor = MonitorFromRect(ref bounds, MONITOR_DEFAULTTONEAREST);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (monitor == 0 || !GetMonitorInfoW(monitor, ref info))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        return info.Work.ToRect();
    }

    internal static double GetScale(nint hwnd)
    {
        uint dpi = GetDpiForWindow(hwnd);
        return dpi == 0 ? 1.0 : dpi / 96.0;
    }

    internal static void SetBounds(nint hwnd, Rect bounds)
    {
        int left = (int)Math.Round(bounds.Left);
        int top = (int)Math.Round(bounds.Top);
        int width = Math.Max(1, (int)Math.Round(bounds.Right) - left);
        int height = Math.Max(1, (int)Math.Round(bounds.Bottom) - top);
        if (!SetWindowPos(hwnd, 0, left, top, width, height,
            SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public readonly Rect ToRect() => new(Left, Top, Right - Left, Bottom - Top);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool GetWindowRect(nint hwnd, out NativeRect bounds);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint MonitorFromRect(ref NativeRect bounds, uint flags);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetDpiForWindow(nint hwnd);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool SetWindowPos(nint hwnd, nint insertAfter, int x, int y,
        int width, int height, uint flags);
}
