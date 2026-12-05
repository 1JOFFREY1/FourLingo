namespace FourLingo.Application.Progress;

/// <summary>Streak aggregate after applying one local day of the daily goal.</summary>
public readonly record struct StreakOutcome(
    int CurrentStreak,
    int BestStreak,
    int FreezeCount,
    DateOnly? LastGoalLocalDate);

/// <summary>
/// Pure streak transition rules of <c>docs/API_PROGRESS.md</c> §5. The unit of a
/// streak is a local day whose daily goal was met, so the caller passes the
/// local date, not a UTC timestamp.
/// </summary>
public static class StreakCalculator
{
    /// <summary>
    /// Advances the aggregate for <paramref name="today"/>.
    /// </summary>
    /// <param name="lastGoalLocalDate">Local date of the last counted day.</param>
    /// <param name="today">Local date of the completed attempt.</param>
    /// <param name="currentStreak">Current streak before the event.</param>
    /// <param name="bestStreak">Best streak before the event.</param>
    /// <param name="freezeCount">Available freezes. The MVP only spends them.</param>
    /// <param name="goalMetToday">Whether today's XP reached the daily goal.</param>
    public static StreakOutcome Transition(
        DateOnly? lastGoalLocalDate,
        DateOnly today,
        int currentStreak,
        int bestStreak,
        int freezeCount,
        bool goalMetToday)
    {
        var safeCurrent = Math.Max(currentStreak, 0);
        var safeBest = Math.Max(bestStreak, 0);
        var safeFreeze = Math.Max(freezeCount, 0);

        // §5.1: XP alone does not move the streak, only a met daily goal does.
        if (!goalMetToday)
        {
            return new StreakOutcome(
                safeCurrent,
                safeBest,
                safeFreeze,
                lastGoalLocalDate);
        }

        // The local day was already counted: a second completion in the same
        // local day must not advance the counter again.
        if (lastGoalLocalDate == today)
        {
            return new StreakOutcome(
                safeCurrent,
                Math.Max(safeBest, safeCurrent),
                safeFreeze,
                today);
        }

        // No counted day yet (new user, or the very first met goal).
        if (lastGoalLocalDate is null)
        {
            return Counted(1, safeBest, safeFreeze, today);
        }

        var gap = today.DayNumber - lastGoalLocalDate.Value.DayNumber;

        // A negative gap can only come from a clock-shifted write; rewinding a
        // counted day would break the aggregate, so the state is left alone.
        if (gap < 0)
        {
            return new StreakOutcome(
                safeCurrent,
                Math.Max(safeBest, safeCurrent),
                safeFreeze,
                lastGoalLocalDate);
        }

        // Consecutive day: the streak grows.
        if (gap == 1)
        {
            return Counted(safeCurrent + 1, safeBest, safeFreeze, today);
        }

        // A gap of more than one day: one freeze keeps the streak alive but it
        // does not grow (§5.3); without a freeze the streak restarts at today.
        if (safeFreeze > 0)
        {
            // A preserved zero-length streak would still be a contradiction, so
            // the frozen day starts at least at 1.
            return Counted(Math.Max(safeCurrent, 1), safeBest, safeFreeze - 1, today);
        }

        return Counted(1, safeBest, safeFreeze, today);
    }

    private static StreakOutcome Counted(
        int currentStreak,
        int bestStreak,
        int freezeCount,
        DateOnly today) =>
        new(currentStreak, Math.Max(bestStreak, currentStreak), freezeCount, today);

    /// <summary>
    /// Read-time decay of a lapsed streak (§5.3): when the last counted day is
    /// older than yesterday and no freeze is left, the series is over. The rule
    /// lives here, not in the query, so the read path and any future writer
    /// agree on when a streak is dead.
    /// </summary>
    public static StreakOutcome DecayIfLapsed(
        DateOnly? lastGoalLocalDate,
        DateOnly today,
        int currentStreak,
        int bestStreak,
        int freezeCount)
    {
        var safeCurrent = Math.Max(currentStreak, 0);
        var safeBest = Math.Max(bestStreak, 0);
        var safeFreeze = Math.Max(freezeCount, 0);

        if (lastGoalLocalDate is null || safeFreeze > 0 || safeCurrent == 0)
        {
            return new StreakOutcome(
                safeCurrent,
                Math.Max(safeBest, safeCurrent),
                safeFreeze,
                lastGoalLocalDate);
        }

        // Today or yesterday means the series can still be continued or is
        // already counted; only an older last day without a freeze is dead.
        var gap = today.DayNumber - lastGoalLocalDate.Value.DayNumber;
        if (gap <= 1)
        {
            return new StreakOutcome(
                safeCurrent,
                Math.Max(safeBest, safeCurrent),
                safeFreeze,
                lastGoalLocalDate);
        }

        // The counter resets, the personal best survives: the best streak is a
        // historical figure (§9.4 returns it as-is).
        return new StreakOutcome(0, safeBest, safeFreeze, lastGoalLocalDate);
    }
}
