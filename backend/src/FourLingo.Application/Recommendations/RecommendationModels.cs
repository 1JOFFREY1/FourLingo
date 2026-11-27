using System.Text.Json.Serialization;

namespace FourLingo.Application.Recommendations;

/// <summary>
/// One weak topic with the ready Russian reason and the suggested content
/// (§5.2). Both links are nullable: a weak topic stays in the list even when no
/// suitable published lesson is left (§8 п. 7).
/// </summary>
public sealed record RecommendationItem(
    string TagCode,
    string TagName,
    int AccuracyPercent,
    int AnsweredCount,
    string Reason,
    Guid? SuggestedLessonId,
    Guid? SuggestedExerciseId);

/// <summary>
/// <c>GET /api/v1/recommendations</c> response (§5.2). <see cref="Message"/> is
/// present only in the empty state, so it is omitted from the JSON instead of
/// being serialized as <c>null</c>; the project has no global ignore-null
/// setting and other contracts rely on explicit nulls (for example
/// <c>earnedAt</c>), so the condition is applied to this property alone.
/// </summary>
public sealed record RecommendationsResponse(
    IReadOnlyList<RecommendationItem> Items,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Message);
