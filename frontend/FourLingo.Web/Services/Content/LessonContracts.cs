using FourLingo.UI.Models;

namespace FourLingo.Web.Services.Content;

// Контракт: docs/API_CONTENT.md §4–5. Правильных ответов в этих DTO нет — проверяет сервер.

public sealed record LessonDetail(
    Guid Id,
    Guid ModuleId,
    Guid CourseId,
    string Title,
    int Order,
    string? Theory,
    int ExerciseCount,
    IReadOnlyList<LessonExercise> Exercises);

public sealed record LessonExercise(
    Guid Id,
    int Order,
    ExerciseType Type,
    string Prompt,
    IReadOnlyList<string>? Tags,
    IReadOnlyList<ExerciseOption>? Options,
    IReadOnlyList<MatchingPair>? Pairs)
{
    public ExerciseDto ToUiModel() => new()
    {
        Id = Id,
        Type = Type,
        Prompt = Prompt,
        Options = [.. (Options ?? []).Select(option => new ExerciseOptionDto { Id = option.Id, Text = option.Text })],
        Pairs = [.. (Pairs ?? []).Select(pair => new MatchingPair { Left = pair.Left, Right = pair.Right })],
        Tags = [.. Tags ?? []],
    };
}

public sealed record ExerciseOption(Guid Id, string Text);

public sealed record StartAttemptResponse(
    Guid AttemptId,
    Guid LessonId,
    DateTimeOffset StartedAt,
    int ExerciseCount,
    IReadOnlyList<Guid>? ExerciseIds);

/// <summary>Заполняется ровно одно поле — то, которое соответствует типу упражнения.</summary>
public sealed record AnswerPayload(Guid? OptionId = null, string? Text = null, IReadOnlyList<AnswerPair>? Pairs = null);

public sealed record AnswerPair(string Left, string Right);

public sealed record SubmitAnswerRequest(Guid ExerciseId, AnswerPayload Answer);

public sealed record SubmitAnswerResponse(
    Guid ExerciseId,
    bool IsCorrect,
    int AnsweredCount,
    int ExerciseCount);

public sealed record AttemptResult(
    Guid AttemptId,
    Guid LessonId,
    DateTimeOffset CompletedAt,
    int CorrectCount,
    int ExerciseCount,
    int Score,
    bool Passed,
    IReadOnlyList<ExerciseResult> Exercises);

public sealed record ExerciseResult(Guid ExerciseId, bool IsCorrect, bool Answered);

/// <summary>Строка разбора на экране результата: текст упражнения из урока плюс вердикт сервера.</summary>
public sealed record LessonResultRow(string Title, bool IsCorrect, bool Answered);

/// <summary>Правило урока, которое сервер держит в конфигурации (`Content:PassingScore`) и не отдаёт ни в одном ответе.</summary>
public static class LessonRules
{
    public const int PassingScorePercent = 60;
}
