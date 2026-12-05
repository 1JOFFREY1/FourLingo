namespace FourLingo.Application.Progress;

/// <summary>
/// Resolves the user's local day window (§5.2). The profile stores an IANA id
/// such as <c>Europe/Moscow</c>, which Windows cannot resolve directly, so both
/// the direct lookup and the IANA-to-Windows conversion are tried. A missing or
/// unknown zone falls back to UTC: an unset profile must still accrue XP.
/// </summary>
public static class UserDayClock
{
    /// <summary>Local date of <paramref name="utcInstant"/> in the user's zone.</summary>
    public static DateOnly LocalDate(DateTimeOffset utcInstant, string? timeZoneId) =>
        LocalDate(utcInstant, Resolve(timeZoneId));

    /// <summary>
    /// Local date of <paramref name="utcInstant"/> in an already resolved zone.
    /// Callers that fold many rows of one user resolve the zone once instead of
    /// looking it up per timestamp.
    /// </summary>
    public static DateOnly LocalDate(DateTimeOffset utcInstant, TimeZoneInfo zone)
    {
        var local = TimeZoneInfo.ConvertTime(utcInstant, zone);

        return DateOnly.FromDateTime(local.DateTime);
    }

    /// <summary>
    /// Half-open UTC range <c>[start, end)</c> of the local calendar day
    /// <paramref name="localDate"/>. The sum "XP for today" uses it against the
    /// stored UTC timestamps.
    /// </summary>
    public static (DateTimeOffset StartUtc, DateTimeOffset EndUtc) LocalDayWindow(
        DateOnly localDate,
        string? timeZoneId)
    {
        var zone = Resolve(timeZoneId);

        return (
            LocalMidnightUtc(localDate, zone),
            LocalMidnightUtc(localDate.AddDays(1), zone));
    }

    /// <summary>Resolves a zone id; anything unusable means UTC.</summary>
    public static TimeZoneInfo Resolve(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return TimeZoneInfo.Utc;
        }

        // Direct lookup covers Windows ids ("Russian Standard Time") and the
        // IANA ids on platforms that understand them (Linux, .NET 6+ ICU).
        if (TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var zone))
        {
            return zone;
        }

        // Windows: translate "Europe/Moscow" to its Windows id first. The
        // validator accepts ids that only convert, so this path is reachable
        // whenever the profile holds an IANA value.
        if (TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out var windowsId) &&
            TimeZoneInfo.TryFindSystemTimeZoneById(windowsId, out var converted))
        {
            return converted;
        }

        return TimeZoneInfo.Utc;
    }

    /// <summary>
    /// The exact UTC instant of local midnight. Day-length changes (DST) are
    /// outside the MVP window rules, so the offset of the local midnight itself
    /// is used.
    /// </summary>
    private static DateTimeOffset LocalMidnightUtc(DateOnly date, TimeZoneInfo zone)
    {
        var localMidnight = DateTime.SpecifyKind(
            date.ToDateTime(TimeOnly.MinValue),
            DateTimeKind.Unspecified);
        var offset = zone.GetUtcOffset(localMidnight);

        return new DateTimeOffset(localMidnight, offset).ToUniversalTime();
    }
}
