namespace FourLingo.Application.Placement;

/// <summary>
/// Placement test API of <c>docs/API_PERSONALIZATION.md</c> §3. The caller
/// takes the user id from the token, so another learner's level is not
/// addressable.
/// </summary>
public interface IPlacementService
{
    /// <summary>Static question bank for the question mode; no side effects.</summary>
    PlacementQuestionsResponse GetQuestions();

    /// <summary>
    /// Scores the answers, applies only an increase to the profile level, writes
    /// the attempt history, and resolves the first suitable start module (§3.3).
    /// </summary>
    Task<PlacementTestResponse> SubmitAsync(
        Guid userId,
        IReadOnlyList<PlacementAnswer> answers,
        CancellationToken cancellationToken = default);
}