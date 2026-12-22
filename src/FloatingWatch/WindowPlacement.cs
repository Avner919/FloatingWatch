using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using FloatingWatch.Core;

namespace FloatingWatch;

internal sealed record ClockMonitor(string Id, Rect WorkArea, double Scale, bool IsPrimary);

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

    internal const string AnchorOnly = "anchor-only";

    internal static ClockMonitor[] GetMonitors()
    {
        const uint EDD_GET_DEVICE_INTERFACE_NAME = 1;
        var monitors = new List<ClockMonitor>();
        bool ReadMonitor(nint handle, nint dc, nint rectangle, nint data)
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfoW(handle, ref info) || info.Work.Right <= info.Work.Left ||
                info.Work.Bottom <= info.Work.Top || GetDpiForMonitor(handle, 0, out uint dpi, out _) != 0 || dpi == 0)
            {
                return false;
            }

            string id = AnchorOnly;
            var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
            if (!string.IsNullOrWhiteSpace(info.Device) &&
                EnumDisplayDevicesW(info.Device, 0, ref device, EDD_GET_DEVICE_INTERFACE_NAME) &&
                !string.IsNullOrWhiteSpace(device.DeviceId))
            {
                id = device.DeviceId;
            }

            monitors.Add(new ClockMonitor(id, info.Work.ToRect(), dpi / 96.0, (info.Flags & 1) != 0));
            return true;
        }

        if (!EnumDisplayMonitors(0, 0, ReadMonitor, 0) || monitors.Count == 0)
        {
            throw new Win32Exception(1168);
        }

        return monitors.ToArray();
    }

    internal static SettingsPlacement CapturePlacement(Rect bounds, ClockMonitor monitor)
    {
        Rect work = monitor.WorkArea;
        double left = bounds.Left - work.Left;
        double right = work.Right - bounds.Right;
        double top = bounds.Top - work.Top;
        double bottom = work.Bottom - bounds.Bottom;
        bool useRight = right < left;
        bool useBottom = bottom < top;
        return new SettingsPlacement(monitor.Id, useRight ? "Right" : "Left", useBottom ? "Bottom" : "Top",
            Math.Max(0, Math.Min(left, right)) / monitor.Scale,
            Math.Max(0, Math.Min(top, bottom)) / monitor.Scale,
            (int)Math.Round(useRight ? bounds.Right : bounds.Left),
            (int)Math.Round(useBottom ? bounds.Bottom : bounds.Top));
    }

    internal static Rect RestorePlacement(SettingsPlacement placement, Size requestedDip, ClockMonitor monitor)
    {
        Rect work = monitor.WorkArea;
        Size size = WindowInputHost.FitClockSize(requestedDip, work, monitor.Scale);
        double Offset(double? value, double available)
        {
            double dip = value is double d && double.IsFinite(d) && d >= 0 ? d : InitialMargin;
            return Math.Min(available, Math.Round(dip * monitor.Scale));
        }

        double x = Offset(placement.HorizontalOffsetDip, work.Width - size.Width);
        double y = Offset(placement.VerticalOffsetDip, work.Height - size.Height);
        double left = placement.HorizontalEdge == "Left" ? work.Left + x : work.Right - size.Width - x;
        double top = placement.VerticalEdge == "Bottom" ? work.Bottom - size.Height - y : work.Top + y;
        return ClampToWorkArea(new Rect(new Point(Math.Round(left), Math.Round(top)), size), work);
    }

    internal static ClockMonitor SelectNearestWorkArea(Point anchor, IReadOnlyList<ClockMonitor> monitors)
    {
        if (monitors.Count == 0)
        {
            throw new Win32Exception(1168);
        }

        double Distance(ClockMonitor monitor)
        {
            Rect work = monitor.WorkArea;
            double dx = anchor.X - Math.Clamp(anchor.X, work.Left, work.Right);
            double dy = anchor.Y - Math.Clamp(anchor.Y, work.Top, work.Bottom);
            return dx * dx + dy * dy;
        }

        return monitors.OrderBy(Distance).ThenByDescending(m => m.IsPrimary)
            .ThenBy(m => m.Id, StringComparer.Ordinal).ThenBy(m => m.WorkArea.Left)
            .ThenBy(m => m.WorkArea.Top).First();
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
        return dpi == 0 ? throw new Win32Exception(1168) : dpi / 96.0;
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

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string? Device;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string? Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string? Description;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string? DeviceId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string? Key;
    }

    private delegate bool MonitorCallback(nint monitor, nint dc, nint rectangle, nint data);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorCallback callback, nint data);

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevicesW(string name, uint index, ref DisplayDevice device, uint flags);

    [DllImport("shcore.dll", ExactSpelling = true)]
    private static extern int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);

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
