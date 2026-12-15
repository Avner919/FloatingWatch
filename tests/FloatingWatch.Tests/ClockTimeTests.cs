using System;
using FloatingWatch.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FloatingWatch.Tests;

[TestClass]
public sealed class ClockTimeTests
{
    [TestMethod]
    [DataRow(21, 0, "00:00")]
    [DataRow(9, 0, "12:00")]
    [DataRow(18, 5, "21:05")]
    public void ReadsLocalTimeIn24HourFormatWithoutSeconds(int utcHour, int minute, string expected)
    {
        var provider = new MutableTimeProvider(
            new DateTimeOffset(2026, 12, 15, utcHour, minute, 47, TimeSpan.Zero),
            TimeZoneInfo.CreateCustomTimeZone("TestUTC+03", TimeSpan.FromHours(3), "UTC+03", "UTC+03"));
        var clock = new ClockTime(provider);

        Assert.AreEqual(expected, clock.ReadLocalTime());
    }

    [TestMethod]
    [DataRow(18, 5, "21:05", "09:05")]
    [DataRow(21, 0, "00:00", "12:00")]
    [DataRow(9, 0, "12:00", "12:00")]
    public void ReadsLocalTimeIn12HourFormatWithoutDesignator(
        int utcHour, int minute, string expected24Hour, string expected12Hour)
    {
        var provider = new MutableTimeProvider(
            new DateTimeOffset(2026, 12, 15, utcHour, minute, 47, TimeSpan.Zero),
            TimeZoneInfo.CreateCustomTimeZone("TestUTC+03", TimeSpan.FromHours(3), "UTC+03", "UTC+03"));
        var clock = new ClockTime(provider);

        Assert.AreEqual(expected24Hour, clock.ReadLocalTime());
        Assert.AreEqual(expected12Hour, clock.ReadLocalTime(use12Hour: true));
        Assert.AreEqual(expected24Hour, clock.ReadLocalTime(use12Hour: false));
    }

    [TestMethod]
    [DataRow(11, "11:59", "12:00")]
    [DataRow(23, "23:59", "00:00")]
    public void ReadsNewMinuteAcrossBoundary(int hour, string before, string after)
    {
        var provider = new MutableTimeProvider(
            new DateTimeOffset(2026, 12, 15, hour, 59, 59, TimeSpan.Zero),
            TimeZoneInfo.Utc);
        var clock = new ClockTime(provider);

        Assert.AreEqual(before, clock.ReadLocalTime());
        provider.UtcNow = provider.UtcNow.AddSeconds(1);
        Assert.AreEqual(after, clock.ReadLocalTime());
    }

    [TestMethod]
    public void ReadsCurrentTimeAfterProviderJump()
    {
        var provider = new MutableTimeProvider(
            new DateTimeOffset(2026, 12, 15, 20, 48, 12, TimeSpan.Zero),
            TimeZoneInfo.Utc);
        var clock = new ClockTime(provider);

        Assert.AreEqual("20:48", clock.ReadLocalTime());
        provider.UtcNow = provider.UtcNow.AddMinutes(17);
        Assert.AreEqual("21:05", clock.ReadLocalTime());
    }
}
