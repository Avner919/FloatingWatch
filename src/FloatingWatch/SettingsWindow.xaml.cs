using System;
using System.Windows;

namespace FloatingWatch;

public partial class SettingsWindow : Window
{
    public SettingsWindow() : this(null)
    {
    }

    internal SettingsWindow(MainWindow? clock)
    {
        InitializeComponent();
        if (clock is not null)
        {
            void UpdateWarning(object? sender, EventArgs args) =>
                SaveWarning.Visibility = clock.HasSaveError ? Visibility.Visible : Visibility.Collapsed;

            UpdateWarning(clock, EventArgs.Empty);
            clock.SaveErrorChanged += UpdateWarning;
            Closed += (_, _) => clock.SaveErrorChanged -= UpdateWarning;
        }

        ThemeControl.SelectedIndex = clock?.UseDarkTheme == true ? 1 : 0;
        ThemeControl.SelectionChanged += (_, _) =>
        {
            if (ThemeControl.SelectedIndex is 0 or 1)
            {
                clock?.SetTheme(ThemeControl.SelectedIndex == 1);
            }
        };

        int initialPercent = clock?.DigitOpacityPercent ?? 100;
        OpacityControl.Value = initialPercent;
        OpacityValue.Text = $"{initialPercent}%";
        OpacityControl.ValueChanged += (_, args) =>
        {
            int percent = MainWindow.NormalizeDigitOpacity(args.NewValue);
            if (args.NewValue != percent)
            {
                OpacityControl.Value = percent;
                return;
            }

            OpacityValue.Text = $"{percent}%";
            clock?.SetDigitOpacity(percent);
        };

        SizeControl.SelectedIndex = clock?.ClockSizeIndex ?? 0;
        SizeControl.SelectionChanged += (_, _) =>
        {
            if (SizeControl.SelectedIndex is >= 0 and <= 2)
            {
                clock?.SetClockSize(SizeControl.SelectedIndex, this);
            }
        };

        TopmostControl.IsChecked = clock?.Topmost ?? true;
        TopmostControl.Checked += (_, _) => clock?.SetAlwaysOnTop(true);
        TopmostControl.Unchecked += (_, _) => clock?.SetAlwaysOnTop(false);

        TimeFormatControl.SelectedIndex = clock?.Use12Hour == true ? 1 : 0;
        TimeFormatControl.SelectionChanged += (_, _) =>
        {
            if (TimeFormatControl.SelectedIndex is 0 or 1)
            {
                clock?.SetTimeFormat(TimeFormatControl.SelectedIndex == 1);
            }
        };
    }

    internal static Rect PlaceSettings(Rect clock, Rect work, double scale)
    {
        if (!double.IsFinite(scale) || scale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(scale));
        }

        if (work.IsEmpty || work.Width <= 0 || work.Height <= 0 || clock.IsEmpty)
        {
            throw new ArgumentException("Placement requires non-empty screen bounds.");
        }

        double width = Math.Round(320 * scale);
        double height = Math.Round(260 * scale);
        double gap = Math.Ceiling(8 * scale);
        double right = Math.Clamp(clock.Right + gap, work.Left, work.Right);
        double left = Math.Clamp(clock.Left - gap, work.Left, work.Right);
        double below = Math.Clamp(clock.Bottom + gap, work.Top, work.Bottom);
        double above = Math.Clamp(clock.Top - gap, work.Top, work.Bottom);

        Rect[] spaces =
        [
            new Rect(right, work.Top, work.Right - right, work.Height),
            new Rect(work.Left, work.Top, left - work.Left, work.Height),
            new Rect(work.Left, below, work.Width, work.Bottom - below),
            new Rect(work.Left, work.Top, work.Width, above - work.Top)
        ];

        int selected = 0;
        double largestArea = 0;
        double minimumWidth = Math.Min(width, Math.Min(work.Width, Math.Ceiling(160 * scale)));
        double minimumHeight = Math.Min(Math.Ceiling(104 * scale), Math.Floor(work.Height / 4));
        bool usableRegionFound = false;
        for (int i = 0; i < spaces.Length; i++)
        {
            Rect space = spaces[i];
            if (space.Width >= width && space.Height >= height)
            {
                selected = i;
                break;
            }

            // Prefer a usable scroll viewport over a long, narrow strip.
            bool usable = space.Width >= minimumWidth && space.Height >= minimumHeight;
            double area = Math.Min(width, space.Width) * Math.Min(height, space.Height);
            if ((usable && !usableRegionFound) || (usable == usableRegionFound && area > largestArea))
            {
                usableRegionFound = usable;
                largestArea = area;
                selected = i;
            }
        }

        Rect available = spaces[selected];
        if (available.Width <= 0 || available.Height <= 0)
        {
            // No side has even one pixel beyond the gap. Keep Close accessible.
            available = work;
        }

        width = Math.Min(width, available.Width);
        height = Math.Min(height, available.Height);
        double x = selected switch
        {
            0 => available.Left,
            1 => available.Right - width,
            _ => clock.Left
        };
        double y = selected switch
        {
            2 => available.Top,
            3 => available.Bottom - height,
            _ => clock.Top
        };
        return WindowPlacement.ClampToWorkArea(new Rect(x, y, width, height), available);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
