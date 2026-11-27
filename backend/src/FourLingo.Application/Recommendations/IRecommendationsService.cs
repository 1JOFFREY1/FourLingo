namespace FourLingo.Application.Recommendations;

/// <summary>
/// Read-only recommendations of <c>docs/API_PERSONALIZATION.md</c> §5. The
/// answer is computed from the progress read side and nothing is stored, so it
/// cannot disagree with <c>/progress/topics</c>. The caller validates
/// <paramref name="limit"/>; the range is an API concern.
/// </summary>
public interface IRecommendationsService
{
    Task<RecommendationsResponse> GetAsync(
        Guid userId,
        int limit,
        CancellationToken cancellationToken = default);
}
