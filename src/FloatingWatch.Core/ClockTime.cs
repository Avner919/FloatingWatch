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

    public string ReadLocalTime() =>
        _timeProvider.GetLocalNow().ToString("HH:mm", CultureInfo.InvariantCulture);
}
