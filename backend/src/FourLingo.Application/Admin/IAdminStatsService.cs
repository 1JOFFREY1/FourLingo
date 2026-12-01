namespace FourLingo.Application.Admin;

/// <summary>
/// Read-only statistics of <c>docs/API_ADMIN.md</c> §9. Nothing is cached and
/// nothing is stored: every answer is computed from the attempts on request.
/// </summary>
public interface IAdminStatsService
{
    Task<AdminResult<StatsOverview>> GetOverviewAsync(
        CancellationToken cancellationToken = default);

    Task<AdminResult<LessonStatsResponse>> GetLessonStatsAsync(
        int limit,
        CancellationToken cancellationToken = default);

    Task<AdminResult<TopicErrorStatsResponse>> GetTopicErrorsAsync(
        int limit,
        CancellationToken cancellationToken = default);
}
