namespace FloatingWatch.Core;

public sealed record SettingsPlacement(
    string? MonitorId,
    string? HorizontalEdge,
    string? VerticalEdge,
    double? HorizontalOffsetDip,
    double? VerticalOffsetDip,
    int? AnchorX,
    int? AnchorY);

public sealed record WatchSettings(
    string Theme,
    int DigitOpacity,
    string TimeFormat,
    bool AlwaysOnTop,
    SettingsPlacement Placement,
    double WidthDip = WatchSettings.DefaultWidthDip,
    double HeightDip = WatchSettings.DefaultHeightDip)
{
    public const double DefaultWidthDip = 180;
    public const double DefaultHeightDip = 76;

    public static WatchSettings Default { get; } = new(
        "Light", 100, "24-hour", true,
        new SettingsPlacement(null, null, null, null, null, null, null));
}

public enum SettingsReadStatus
{
    Missing,
    Valid,
    RepairRequired,
    Unavailable
}

public sealed record SettingsLoadResult(SettingsReadStatus Status, WatchSettings Settings);

public interface ISettingsStore
{
    SettingsLoadResult Load();
    Task SaveAsync(WatchSettings settings);
}
