namespace FourLingo.Web.Services.Personalization;

// Контракт: docs/API_PERSONALIZATION.md §4–5.

public sealed record RecommendationsResponse(
    IReadOnlyList<RecommendationItem> Items,
    string? Message);

public sealed record RecommendationItem(
    string TagCode,
    string TagName,
    int AccuracyPercent,
    int AnsweredCount,
    string Reason,
    Guid? SuggestedLessonId,
    Guid? SuggestedExerciseId);

public sealed record SrsDueResponse(
    int DueCount,
    IReadOnlyList<SrsCard> Items);

public sealed record SrsCard(
    Guid Id,
    string TagCode,
    string TagName,
    string Prompt,
    string Answer,
    double Ease,
    int IntervalDays,
    int Repetitions,
    DateTimeOffset NextReviewAtUtc,
    DateTimeOffset? LastReviewedAtUtc);

/// <summary>Оценка SM-2: again, hard, good, easy.</summary>
public sealed record SrsReviewRequest(string Grade);
