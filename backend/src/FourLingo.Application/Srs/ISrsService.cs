namespace FourLingo.Application.Srs;

/// <summary>
/// SRS API of <c>docs/API_PERSONALIZATION.md</c> §4 and the server-side card
/// creation of §4.1. Every read takes the user id from the token, so another
/// learner's cards are not addressable.
/// </summary>
public interface ISrsService
{
    /// <summary>
    /// Due queue of §4.4: total <c>dueCount</c> plus at most <paramref name="limit"/>
    /// cards ordered by <c>nextReviewAtUtc</c>, then <c>id</c>.
    /// </summary>
    Task<SrsDueResponse> GetDueAsync(
        Guid userId,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Applies one review grade (§4.3) and returns the updated card. Returns
    /// <c>null</c> for a missing or foreign card, which the API maps to
    /// <c>404 srs_card_not_found</c>.
    /// </summary>
    Task<SrsCardDto?> ReviewAsync(
        Guid userId,
        Guid cardId,
        SrsGrade grade,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates the cards of a just completed attempt (§4.1). Called inside the
    /// completion transaction; the unique <c>(UserId, SourceExerciseId)</c> index
    /// makes repeats a no-op and never resets an existing schedule.
    /// </summary>
    Task CreateForCompletedAttemptAsync(
        Guid userId,
        Guid attemptId,
        IReadOnlyList<SrsExerciseContent> answeredExercises,
        DateTimeOffset completedAt,
        CancellationToken cancellationToken = default);
}