namespace FourLingo.Application.Progress;

/// <summary>
/// Daily goal rules of <c>docs/API_PROGRESS.md</c> §6 and §9.8. Kept as pure
/// functions so the "applies from the next day window" rule has exactly one
/// implementation, shared by the query service and the XP accrual.
/// </summary>
public static class DailyGoalRules
{
    public const int MinTargetXp = 10;

    public const int MaxTargetXp = 500;

    public const int DefaultTargetXp = 50;

    /// <summary>Whether <paramref name="targetXp"/> is an allowed goal (§9.8).</summary>
    public static bool IsValidTarget(int targetXp) =>
        targetXp is >= MinTargetXp and <= MaxTargetXp;

    /// <summary>
    /// Whether the pending goal must be promoted to the current one. Used by the
    /// single lazy-apply point (<see cref="PendingDailyGoal.Apply"/>) and by the
    /// accrual path, so the promotion cannot happen twice with different results.
    /// </summary>
    public static bool ShouldApply(
        int? pendingTargetXp,
        DateOnly? pendingFromLocalDate,
        DateOnly today) =>
        pendingTargetXp is not null &&
        pendingFromLocalDate is not null &&
        today >= pendingFromLocalDate.Value;

    /// <summary>The local day from which a goal set today takes effect: the next one.</summary>
    public static DateOnly NextLocalDate(DateOnly today) => today.AddDays(1);
}

/// <summary>
/// A pending daily goal after a lazy try. <c>Applied</c> is <c>false</c> when the
/// goal has not reached its local day yet, so the caller writes nothing.
/// </summary>
public readonly record struct PendingDailyGoalResult(
    int EffectiveTargetXp,
    bool Applied,
    int? PendingTargetXp,
    DateOnly? PendingFromLocalDate);

/// <summary>
/// Single lazy-apply point of the pending daily goal (§6). Both the query
/// service and the XP accrual call it, so the promotion is one function, not a
/// copy of a condition in each caller.
/// </summary>
public static class PendingDailyGoal
{
    public static PendingDailyGoalResult Apply(
        int currentTargetXp,
        int? pendingTargetXp,
        DateOnly? pendingFromLocalDate,
        DateOnly today)
    {
        if (!DailyGoalRules.ShouldApply(pendingTargetXp, pendingFromLocalDate, today))
        {
            return new PendingDailyGoalResult(
                currentTargetXp,
                Applied: false,
                pendingTargetXp,
                pendingFromLocalDate);
        }

        // A corrupt pending value (outside 10..500) cannot become the target:
        // the stored goal stays and the pending fields are simply cleared.
        var effective = DailyGoalRules.IsValidTarget(pendingTargetXp!.Value)
            ? pendingTargetXp.Value
            : currentTargetXp;

        return new PendingDailyGoalResult(
            effective,
            Applied: true,
            PendingTargetXp: null,
            PendingFromLocalDate: null);
    }
}
