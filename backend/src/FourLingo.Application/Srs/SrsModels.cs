namespace FourLingo.Application.Srs;

/// <summary>
/// A card as the client sees it (§4.4). The owner is not part of the DTO: it
/// always comes from the token, so another learner's queue is not addressable.
/// </summary>
public sealed record SrsCardDto(
    Guid Id,
    string TagCode,
    string TagName,
    string Prompt,
    string Answer,
    decimal Ease,
    int IntervalDays,
    int Repetitions,
    DateTimeOffset NextReviewAtUtc,
    DateTimeOffset? LastReviewedAtUtc);

/// <summary>
/// <c>GET /api/v1/srs/due</c> response (§4.4). <see cref="DueCount"/> is the
/// total number of due cards and ignores the requested limit.
/// </summary>
public sealed record SrsDueResponse(int DueCount, IReadOnlyList<SrsCardDto> Items);

/// <summary>Review request of §4.5. The grade is parsed by <see cref="SrsGradeParser"/>.</summary>
public sealed record SrsReviewRequest(string? Grade);

/// <summary>New schedule produced by <see cref="SrsCalculator"/>; persistence-free.</summary>
public sealed record SrsCalculation(int Repetitions, int IntervalDays, decimal Ease);

/// <summary>One answer option of the source exercise.</summary>
public sealed record SrsOptionContent(string Text, bool IsCorrect);

/// <summary>Topic tag of the source exercise.</summary>
public sealed record SrsTagContent(string Code, string Name);

/// <summary>
/// Everything card creation needs from an answered exercise (§4.1). The
/// content layer maps its entities to this shape so the factory stays free of
/// infrastructure types.
/// </summary>
public sealed record SrsExerciseContent(
    Guid ExerciseId,
    string Prompt,
    bool IsCorrect,
    string? AnswerKeyJson,
    IReadOnlyList<SrsOptionContent> Options,
    IReadOnlyList<SrsTagContent> Tags);

/// <summary>Initial state of a card before it is stored (§4.1).</summary>
public sealed record SrsCardSeed(
    Guid SourceExerciseId,
    string TagCode,
    string TagName,
    string Prompt,
    string Answer,
    int IntervalDays,
    int Repetitions,
    decimal Ease,
    DateTimeOffset NextReviewAtUtc);