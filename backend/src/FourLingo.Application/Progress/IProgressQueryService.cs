namespace FourLingo.Application.Progress;

/// <summary>
/// Read side of <c>docs/API_PROGRESS.md</c> §9. Every method answers for the
/// user id taken from the token: the caller never passes a target user, so
/// another learner's progress is not addressable at all.
/// </summary>
public interface IProgressQueryService
{
    Task<ProgressOverview> GetOverviewAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ProgressSummary> GetSummaryAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<AchievementCatalogResponse> GetAchievementsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<TopicsResponse> GetTopicsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores the goal for the next local day (§6). The caller validates the
    /// range, so an invalid value never reaches the store.
    /// </summary>
    Task<DailyGoalInfo> SetDailyGoalAsync(
        Guid userId,
        int targetXp,
        CancellationToken cancellationToken = default);
}
