namespace FourLingo.Application.Progress;

/// <summary>
/// Outcome of one accrual. It is a result, not an exception: an already accrued
/// attempt (unique index hit) is reported as <c>XpAwarded = 0</c> and must not
/// fail the completion request.
/// </summary>
public sealed record ProgressAccrualResult(
    int XpAwarded,
    IReadOnlyList<string> NewAchievementCodes);
