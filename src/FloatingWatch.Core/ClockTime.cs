using System.Globalization;

namespace FloatingWatch.Core;

public sealed class ClockTime
{
    private readonly TimeProvider _timeProvider;

    public ClockTime(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        _timeProvider = timeProvider;
    }

    public string ReadLocalTime() => ReadLocalTime(use12Hour: false);

    public string ReadLocalTime(bool use12Hour) =>
        _timeProvider.GetLocalNow().ToString(use12Hour ? "hh:mm" : "HH:mm", CultureInfo.InvariantCulture);
}
