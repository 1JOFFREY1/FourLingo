namespace FourLingo.Application.Progress;

/// <summary>
/// Advances the streak aggregate for the local day of the completed attempt.
/// The database part is separated from <see cref="StreakCalculator"/> so the
/// transition rules stay testable without a store.
/// </summary>
public interface IStreakService
{
    /// <summary>
    /// Recomputes today's XP in the profile time zone, applies the daily goal
    /// and persists the streak. Repeated calls for the same local day are
    /// no-ops, so a second completion never advances the counter twice.
    /// </summary>
    Task<StreakOutcome> ApplyDailyGoalAsync(
        Guid userId,
        DateTimeOffset completedAtUtc,
        string? timeZoneId,
        CancellationToken cancellationToken = default);
}
