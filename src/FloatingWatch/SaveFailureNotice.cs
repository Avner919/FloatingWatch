using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace FloatingWatch;

internal sealed class SaveFailureNotice : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private readonly DispatcherTimer _timer;
    private readonly Rect _bounds;
    private bool _closed;

    internal SaveFailureNotice(Window owner, nint clockHandle)
    {
        Rect clock = WindowPlacement.GetBounds(clockHandle);
        Rect work = WindowPlacement.GetWorkArea(clock);
        double scale = WindowPlacement.GetScale(clockHandle);
        double width = Math.Min(work.Width, Math.Ceiling(210 * scale));
        double height = Math.Min(work.Height, Math.Ceiling(38 * scale));
        double gap = Math.Ceiling(8 * scale);
        double y = clock.Bottom + gap;
        if (y + height > work.Bottom)
        {
            y = clock.Top - gap - height;
        }

        _bounds = WindowPlacement.ClampToWorkArea(new Rect(clock.Left, y, width, height), work);
        Owner = owner;
        ShowActivated = false;
        ShowInTaskbar = false;
        Focusable = false;
        IsHitTestVisible = false;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Width = width / scale;
        Height = height / scale;
        Left = _bounds.Left / scale;
        Top = _bounds.Top / scale;
        Content = new Border
        {
            Background = SystemColors.InfoBrush,
            BorderBrush = SystemColors.InfoTextBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Child = new TextBlock
            {
                Text = "Settings couldn’t be saved.",
                Foreground = SystemColors.InfoTextBrush,
                FontSize = 13,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            }
        };
        _timer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher)
        {
            Interval = TimeSpan.FromSeconds(5)
        };
        _timer.Tick += OnTimeout;
        Loaded += OnLoaded;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        nint hwnd = new WindowInteropHelper(this).Handle;
        int style = GetWindowLongW(hwnd, GWL_EXSTYLE);
        if (SetWindowLongW(hwnd, GWL_EXSTYLE,
            style | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE) == 0 &&
            Marshal.GetLastPInvokeError() is int error and not 0)
        {
            throw new Win32Exception(error);
        }

        WindowPlacement.SetBounds(hwnd, _bounds);
        _timer.Start();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            WindowPlacement.SetBounds(new WindowInteropHelper(this).Handle, _bounds);
        }
        catch (Win32Exception)
        {
            Dismiss();
        }
    }

    private void OnTimeout(object? sender, EventArgs e) => Dismiss();

    internal void Dismiss()
    {
        if (!_closed)
        {
            Close();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        _timer.Stop();
        _timer.Tick -= OnTimeout;
        Loaded -= OnLoaded;
        base.OnClosed(e);
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int GetWindowLongW(nint hwnd, int index);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern int SetWindowLongW(nint hwnd, int index, int value);
}
