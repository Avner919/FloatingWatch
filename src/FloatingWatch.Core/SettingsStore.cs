using System.Text.Json;

namespace FloatingWatch.Core;

public sealed class SettingsStore : ISettingsStore
{
    private readonly string _settingsPath;
    private readonly Action? _beforeReplace;
    private readonly object _gate = new();
    private SettingsReadStatus _status = SettingsReadStatus.Unavailable;

    public SettingsStore(string settingsPath, Action? beforeReplace = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(settingsPath);
        _settingsPath = Path.GetFullPath(settingsPath);
        _beforeReplace = beforeReplace;
    }

    public SettingsLoadResult Load()
    {
        lock (_gate)
        {
            SettingsLoadResult result = ReadFile();
            _status = result.Status;
            return result;
        }
    }

    private SettingsLoadResult ReadFile()
    {
        try
        {
            using var stream = new FileStream(_settingsPath, FileMode.Open, FileAccess.Read,
                FileShare.Read | FileShare.Delete);
            using JsonDocument document = JsonDocument.Parse(stream);
            return Parse(document.RootElement);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new(SettingsReadStatus.Missing, WatchSettings.Default);
        }
        catch (JsonException)
        {
            return new(SettingsReadStatus.RepairRequired, WatchSettings.Default);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new(SettingsReadStatus.Unavailable, WatchSettings.Default);
        }
    }

    private static SettingsLoadResult Parse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return new(SettingsReadStatus.RepairRequired, WatchSettings.Default);
        }

        WatchSettings defaults = WatchSettings.Default;
        var fields = ReadFields(root);
        string? theme = ReadString(fields.GetValueOrDefault("theme"));
        string? format = ReadString(fields.GetValueOrDefault("timeFormat"));
        JsonElement topmost = fields.GetValueOrDefault("alwaysOnTop");
        JsonElement opacity = fields.GetValueOrDefault("digitOpacity");
        bool validTheme = theme is "Light" or "Dark";
        bool validFormat = format is "24-hour" or "12-hour";
        bool validTopmost = topmost.ValueKind is JsonValueKind.True or JsonValueKind.False;
        int percent = defaults.DigitOpacity;
        bool validOpacity = false;
        if (opacity.ValueKind == JsonValueKind.Number && opacity.TryGetDecimal(out decimal value) &&
            value is >= 20 and <= 100)
        {
            percent = (int)Math.Round(value / 5m, MidpointRounding.AwayFromZero) * 5;
            validOpacity = opacity.TryGetInt32(out int original) && original == percent;
        }

        var position = ReadFields(fields.GetValueOrDefault("placement"));
        string? monitor = ReadString(position.GetValueOrDefault("monitorId"));
        string? horizontal = ReadString(position.GetValueOrDefault("horizontalEdge"));
        string? vertical = ReadString(position.GetValueOrDefault("verticalEdge"));
        var placement = new SettingsPlacement(
            string.IsNullOrWhiteSpace(monitor) ? null : monitor,
            horizontal is "Left" or "Right" ? horizontal : null,
            vertical is "Top" or "Bottom" ? vertical : null,
            ReadOffset(position.GetValueOrDefault("horizontalOffsetDip")),
            ReadOffset(position.GetValueOrDefault("verticalOffsetDip")),
            ReadAnchor(position.GetValueOrDefault("anchorX")),
            ReadAnchor(position.GetValueOrDefault("anchorY")));

        bool validPlacement = placement is
        {
            MonitorId: not null, HorizontalEdge: not null, VerticalEdge: not null,
            HorizontalOffsetDip: not null, VerticalOffsetDip: not null,
            AnchorX: not null, AnchorY: not null
        };

        // The clock size is valid only as a complete pair of finite DIP values in
        // [1, 4096]. A missing or unusable half resets both dimensions together.
        double widthDip = defaults.WidthDip;
        double heightDip = defaults.HeightDip;
        bool validSize = ReadDip(fields.GetValueOrDefault("widthDip"), out widthDip) &
            ReadDip(fields.GetValueOrDefault("heightDip"), out heightDip);
        if (!validSize)
        {
            widthDip = defaults.WidthDip;
            heightDip = defaults.HeightDip;
        }

        var settings = new WatchSettings(
            validTheme ? theme! : defaults.Theme,
            percent,
            validFormat ? format! : defaults.TimeFormat,
            validTopmost ? topmost.GetBoolean() : defaults.AlwaysOnTop,
            placement,
            widthDip,
            heightDip);
        bool valid = validTheme && validOpacity && validFormat && validTopmost && validPlacement && validSize;
        return new(valid ? SettingsReadStatus.Valid : SettingsReadStatus.RepairRequired, settings);
    }

    private static Dictionary<string, JsonElement> ReadFields(JsonElement element)
    {
        var fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in element.EnumerateObject())
            {
                try
                {
                    fields[property.Name] = property.Value;
                }
                catch (InvalidOperationException)
                {
                    // An unpaired surrogate in a property name cannot identify a known field.
                }
            }
        }

        return fields;
    }

    private static string? ReadString(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        try
        {
            return element.GetString();
        }
        catch (InvalidOperationException)
        {
            // JsonDocument defers decoding escaped surrogate pairs until GetString.
            return null;
        }
    }

    private static double? ReadOffset(JsonElement element) =>
        element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out double value) &&
        double.IsFinite(value) && value >= 0 ? value : null;

    private static int? ReadAnchor(JsonElement element) =>
        element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out int value) ? value : null;

    private static bool ReadDip(JsonElement element, out double value)
    {
        value = 0;
        return element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out value) &&
            double.IsFinite(value) && value >= 1 && value <= 4096;
    }

    public Task SaveAsync(WatchSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Task.Run(() =>
        {
            lock (_gate)
            {
                if (_status == SettingsReadStatus.Unavailable)
                {
                    throw new IOException("Load the settings successfully before saving.");
                }

                try
                {
                    WriteFile(settings);
                }
                catch (UnauthorizedAccessException exception)
                {
                    throw new IOException("Access to the settings file was denied.", exception);
                }
            }
        });
    }

    private void WriteFile(WatchSettings settings)
    {
        string directory = Path.GetDirectoryName(_settingsPath)!;
        Directory.CreateDirectory(directory);
        string temporaryPath = Path.Combine(directory, $".{Guid.NewGuid():N}.tmp");
        bool ownsTemporaryFile = false;
        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                ownsTemporaryFile = true;
                SettingsPlacement placement = settings.Placement;
                JsonSerializer.Serialize(stream, new
                {
                    theme = settings.Theme,
                    digitOpacity = settings.DigitOpacity,
                    timeFormat = settings.TimeFormat,
                    alwaysOnTop = settings.AlwaysOnTop,
                    widthDip = settings.WidthDip,
                    heightDip = settings.HeightDip,
                    placement = new
                    {
                        monitorId = placement.MonitorId,
                        horizontalEdge = placement.HorizontalEdge,
                        verticalEdge = placement.VerticalEdge,
                        horizontalOffsetDip = placement.HorizontalOffsetDip,
                        verticalOffsetDip = placement.VerticalOffsetDip,
                        anchorX = placement.AnchorX,
                        anchorY = placement.AnchorY
                    }
                });
                stream.Flush(flushToDisk: true);
            }

            _beforeReplace?.Invoke();
            if (_status == SettingsReadStatus.Missing)
            {
                try
                {
                    File.Move(temporaryPath, _settingsPath, overwrite: false);
                }
                catch (IOException) when (File.Exists(_settingsPath))
                {
                    // Another writer created the file. The caller must reload and merge first.
                    _status = SettingsReadStatus.Unavailable;
                    throw;
                }
            }
            else
            {
                File.Replace(temporaryPath, _settingsPath, null);
            }

            ownsTemporaryFile = false;
            _status = SettingsReadStatus.Valid;
        }
        finally
        {
            if (ownsTemporaryFile)
            {
                File.Delete(temporaryPath);
            }
        }
    }
}
