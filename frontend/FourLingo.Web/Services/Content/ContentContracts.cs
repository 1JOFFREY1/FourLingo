using System.Text.Json.Serialization;

namespace FourLingo.Web.Services.Content;

// Поля и семантика прогресса — docs/API_CONTENT.md §3.1, §3.2. Клиент только отображает значения сервера.
public sealed record CourseSummary(
    Guid Id,
    string Title,
    string Description,
    int Level,
    int ModuleCount,
    int LessonCount,
    int CompletedLessonCount,
    int ProgressPercent);

public sealed record CourseDetail(
    Guid Id,
    string Title,
    string Description,
    int Level,
    int ProgressPercent,
    IReadOnlyList<CourseModule> Modules);

public sealed record CourseModule(
    Guid Id,
    string Title,
    string Description,
    int Order,
    int ProgressPercent,
    IReadOnlyList<LessonSummary> Lessons);

public sealed record LessonSummary(
    Guid Id,
    string Title,
    int Order,
    int ExerciseCount,
    bool Completed,
    int? BestScore,
    int AttemptCount);

// --- Урок и упражнения (docs/API_CONTENT.md §4) ---

public sealed record LessonDetail(
    Guid Id,
    Guid ModuleId,
    Guid CourseId,
    string Title,
    int Order,
    string Theory,
    int ExerciseCount,
    IReadOnlyList<Exercise> Exercises);

public sealed record Exercise(
    Guid Id,
    int Order,
    string Type,
    string Prompt,
    IReadOnlyList<string> Tags,
    IReadOnlyList<ExerciseOption> Options,
    IReadOnlyList<ExercisePair> Pairs);

public sealed record ExerciseOption(Guid Id, string Text);

public sealed record ExercisePair(string Left, string Right);

// --- Попытка и ответы (docs/API_CONTENT.md §5) ---

public sealed record StartAttemptResponse(
    Guid AttemptId,
    Guid LessonId,
    DateTime StartedAt,
    int ExerciseCount);

public sealed record SubmitAnswerResponse(
    Guid ExerciseId,
    bool IsCorrect,
    int AnsweredCount,
    int ExerciseCount);

public sealed record CompleteAttemptResponse(
    Guid AttemptId,
    Guid LessonId,
    DateTime CompletedAt,
    int CorrectCount,
    int ExerciseCount,
    int Score,
    bool Passed,
    IReadOnlyList<ExerciseResult> Exercises);

public sealed record ExerciseResult(Guid ExerciseId, bool IsCorrect, bool Answered);

public sealed record SubmitAnswerRequest
{
    public Guid ExerciseId { get; init; }
    public Answer Answer { get; init; } = new();
}

public sealed record Answer
{
    [JsonExtensionData]
    public Dictionary<string, object?> Data { get; init; } = new();
}
