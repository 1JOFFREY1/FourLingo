namespace FourLingo.Domain.Progress;

/// <summary>
/// Streak aggregate of a user. The primary key is the user id: one row per
/// user, no separate surrogate key.
/// </summary>
public sealed class Streak
{
    public Guid UserId { get; set; }

    public int CurrentStreak { get; set; }

    public int BestStreak { get; set; }

    public int FreezeCount { get; set; }

    /// <summary>
    /// Local date of the last day whose daily goal was met. The date is local
    /// to the profile time zone, not UTC, so it is stored as a plain date.
    /// </summary>
    public DateOnly? LastGoalLocalDate { get; set; }
}
