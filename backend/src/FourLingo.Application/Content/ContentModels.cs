namespace FourLingo.Application.Content;

public sealed record CourseSummaryResponse(
    Guid Id,
    string Title,
    string Description,
    int Level,
    int ModuleCount,
    int LessonCount,
    int CompletedLessonCount,
    int ProgressPercent);

public sealed record CourseDetailResponse(
    Guid Id,
    string Title,
    string Description,
    int Level,
    int ProgressPercent,
    IReadOnlyList<ModuleResponse> Modules);

public sealed record ModuleResponse(
    Guid Id,
    string Title,
    string Description,
    int Order,
    int ProgressPercent,
    IReadOnlyList<LessonSummaryResponse> Lessons);

public sealed record LessonSummaryResponse(
    Guid Id,
    string Title,
    int Order,
    int ExerciseCount,
    bool Completed,
    int? BestScore,
    int AttemptCount);

public sealed record LessonDetailResponse(
    Guid Id,
    Guid ModuleId,
    Guid CourseId,
    string Title,
    int Order,
    string Theory,
    int ExerciseCount,
    IReadOnlyList<ExerciseResponse> Exercises);

public sealed record ExerciseResponse(
    Guid Id,
    int Order,
    string Type,
    string Prompt,
    IReadOnlyList<string> Tags,
    IReadOnlyList<ExerciseOptionResponse> Options,
    IReadOnlyList<MatchingPairResponse> Pairs);

public sealed record ExerciseOptionResponse(Guid Id, string Text);

public sealed record MatchingPairResponse(string Left, string Right);
