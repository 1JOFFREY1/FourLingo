namespace FourLingo.Application.Content;

public sealed record StartAttemptResponse(
    Guid AttemptId,
    Guid LessonId,
    DateTimeOffset StartedAt,
    int ExerciseCount,
    IReadOnlyList<Guid> ExerciseIds);

public sealed record SubmitAnswerRequest(Guid ExerciseId, AnswerPayload? Answer);

/// <summary>
/// Learner answer payload. The concrete shape depends on the exercise type:
/// <c>optionId</c> for <c>choice</c>, <c>text</c> for text answers and
/// <c>pairs</c> for <c>matching</c>.
/// </summary>
public sealed record AnswerPayload(
    Guid? OptionId,
    string? Text,
    IReadOnlyList<AnswerPair>? Pairs);

public sealed record AnswerPair(string Left, string Right);

/// <summary>
/// Answer payload after structural validation. Exactly one of the three
/// representations is populated.
/// </summary>
public sealed record NormalizedAnswer(
    Guid? OptionId,
    string? Text,
    IReadOnlyList<AnswerPair> Pairs)
{
    public static NormalizedAnswer FromOption(Guid optionId) => new(optionId, null, []);

    public static NormalizedAnswer FromText(string text) => new(null, text, []);

    public static NormalizedAnswer FromPairs(IReadOnlyList<AnswerPair> pairs) =>
        new(null, null, pairs);
}

public sealed record SubmitAnswerResponse(
    Guid ExerciseId,
    bool IsCorrect,
    int AnsweredCount,
    int ExerciseCount);

public sealed record CompleteAttemptResponse(
    Guid AttemptId,
    Guid LessonId,
    DateTimeOffset CompletedAt,
    int CorrectCount,
    int ExerciseCount,
    int Score,
    bool Passed,
    IReadOnlyList<ExerciseResultResponse> Exercises);

public sealed record ExerciseResultResponse(Guid ExerciseId, bool IsCorrect, bool Answered);
