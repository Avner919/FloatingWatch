using System;
using System.Windows;

namespace FloatingWatch;

internal static class WindowPlacement
{
    private const double InitialMargin = 24;

    internal static void PlaceInitial(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);

        // WPF exposes the primary monitor's work area in DPI-adjusted DIPs.
        // Window position and dimensions use the same units before HWND creation.
        Rect workArea = SystemParameters.WorkArea;
        window.Left = Math.Max(workArea.Left, workArea.Right - window.Width - InitialMargin);
        window.Top = Math.Max(workArea.Top, Math.Min(workArea.Top + InitialMargin,
            workArea.Bottom - window.Height));
    }
}
