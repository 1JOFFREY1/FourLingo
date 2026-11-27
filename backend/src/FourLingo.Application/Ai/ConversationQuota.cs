namespace FourLingo.Application.Ai;

/// <summary>
/// Daily message quota of <c>docs/API_PERSONALIZATION.md</c> §6.6: 50 user
/// messages per local day, shared by all sessions. Assistant replies and opening
/// lines never count.
/// </summary>
public static class ConversationQuota
{
    public const int MessagesPerDay = 50;

    /// <summary>
    /// Seconds until the next local midnight, rounded up and never below 1.
    /// The caller resolves the midnight with <c>UserDayClock</c>; the API only
    /// forwards this value to <c>Retry-After</c> and the response body.
    /// </summary>
    public static int RetryAfterSeconds(
        DateTimeOffset now,
        DateTimeOffset nextLocalMidnightUtc) =>
        Math.Max(1, (int)Math.Ceiling((nextLocalMidnightUtc - now).TotalSeconds));
}
