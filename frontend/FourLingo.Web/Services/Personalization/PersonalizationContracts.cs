namespace FourLingo.Web.Services.Personalization;

public sealed record RecommendationsResponse(IReadOnlyList<RecommendationItem> Recommendations);

public sealed record RecommendationItem(
    string TopicCode,
    string TopicName,
    int AccuracyPercent,
    int AnsweredCount,
    string Reason,
    IReadOnlyList<RecommendationLink> Links);

public sealed record RecommendationLink(string Title, string Url);

public sealed record SrsDueResponse(IReadOnlyList<SrsCard> Cards);

public sealed record SrsCard(
    Guid CardId,
    string Prompt,
    string Answer,
    string? Example);

/// <summary>Оценка SM-2: again, hard, good, easy.</summary>
public sealed record SrsReviewRequest(string Rating);

public sealed record SrsReviewResponse(
    Guid CardId,
    string Rating,
    int Repetitions,
    double Ease,
    int IntervalDays,
    DateTimeOffset NextReviewAt);
