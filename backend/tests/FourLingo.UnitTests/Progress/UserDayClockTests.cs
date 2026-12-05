using FourLingo.Application.Progress;

namespace FourLingo.UnitTests.Progress;

public sealed class UserDayClockTests
{
    private const string Moscow = "Europe/Moscow";

    [Fact]
    public void MissingZoneFallsBackToUtc()
    {
        var instant = new DateTimeOffset(2026, 11, 24, 22, 30, 0, TimeSpan.Zero);

        Assert.Equal(
            new DateOnly(2026, 11, 24),
            UserDayClock.LocalDate(instant, timeZoneId: null));
        Assert.Equal(TimeZoneInfo.Utc, UserDayClock.Resolve(timeZoneId: null));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Mars/Phobos")]
    [InlineData("not a zone at all")]
    public void UnusableZoneFallsBackToUtc(string timeZoneId)
    {
        var instant = new DateTimeOffset(2026, 11, 24, 22, 30, 0, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2026, 11, 24), UserDayClock.LocalDate(instant, timeZoneId));
        Assert.Equal(TimeZoneInfo.Utc, UserDayClock.Resolve(timeZoneId));
    }

    [Fact]
    public void UtcZoneKeepsTheUtcDate()
    {
        var instant = new DateTimeOffset(2026, 11, 24, 23, 59, 0, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2026, 11, 24), UserDayClock.LocalDate(instant, "UTC"));
    }

    [Fact]
    public void MoscowZoneShiftsTheDateForwardNearMidnightUtc()
    {
        // 22:30 UTC is already 01:30 of the next day in Moscow (UTC+3).
        var instant = new DateTimeOffset(2026, 11, 24, 22, 30, 0, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2026, 11, 25), UserDayClock.LocalDate(instant, Moscow));
    }

    [Fact]
    public void MoscowZoneKeepsTheSameDateBeforeNinePmUtc()
    {
        var instant = new DateTimeOffset(2026, 11, 24, 20, 59, 0, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2026, 11, 24), UserDayClock.LocalDate(instant, Moscow));
    }

    [Fact]
    public void MoscowDayWindowIsThreeHoursBehindLocalMidnight()
    {
        var (startUtc, endUtc) = UserDayClock.LocalDayWindow(
            new DateOnly(2026, 11, 25),
            Moscow);

        Assert.Equal(new DateTimeOffset(2026, 11, 24, 21, 0, 0, TimeSpan.Zero), startUtc);
        Assert.Equal(new DateTimeOffset(2026, 11, 25, 21, 0, 0, TimeSpan.Zero), endUtc);
        Assert.Equal(TimeSpan.FromHours(24), endUtc - startUtc);
    }

    [Fact]
    public void UtcDayWindowIsTheCalendarDay()
    {
        var (startUtc, endUtc) = UserDayClock.LocalDayWindow(
            new DateOnly(2026, 11, 24),
            timeZoneId: null);

        Assert.Equal(new DateTimeOffset(2026, 11, 24, 0, 0, 0, TimeSpan.Zero), startUtc);
        Assert.Equal(new DateTimeOffset(2026, 11, 25, 0, 0, 0, TimeSpan.Zero), endUtc);
    }

    [Fact]
    public void ResolveAcceptsIanaZoneOnEveryPlatform()
    {
        // The Windows conversion path and the direct lookup must both lead to a
        // zone whose offset is UTC+3 — that is the bug this helper exists for.
        var zone = UserDayClock.Resolve(Moscow);

        Assert.Equal(TimeSpan.FromHours(3), zone.BaseUtcOffset);
    }
}
