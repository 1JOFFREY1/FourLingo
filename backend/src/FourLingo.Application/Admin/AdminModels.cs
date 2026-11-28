namespace FourLingo.Application.Admin;

/// <summary>
/// Admin-facing DTOs of <c>docs/API_ADMIN.md</c> §2–§4. They are deliberately
/// separate from the learner-facing records of <see cref="Content.ContentModels"/>:
/// <c>answerKeyJson</c> and <c>options[].isCorrect</c> exist only here.
/// </summary>
public sealed record CourseAdminSummary(
    Guid Id,
    string Title,
    string Description,
    int Level,
    bool IsPublished,
    int ModuleCount,
    int LessonCount);

public sealed record CreateCourseRequest(
    string? Title,
    string? Description,
    int Level);

public sealed record UpdateCourseRequest(
    string? Title,
    string? Description,
    int Level);

public sealed record SetPublicationRequest(bool? IsPublished);

public sealed record ModuleAdminSummary(
    Guid Id,
    Guid CourseId,
    string Title,
    string Description,
    int Order,
    int LessonCount);

public sealed record CreateModuleRequest(
    string? Title,
    string? Description,
    int Order);

public sealed record UpdateModuleRequest(
    string? Title,
    string? Description,
    int Order);

/// <summary>
/// Full course tree of <c>docs/API_ADMIN.md</c> §3.2. It is the single read
/// point for modules, lessons and exercises, so #80c adds write endpoints
/// without changing this response.
/// </summary>
public sealed record CourseAdminDetail(
    Guid Id,
    string Title,
    string Description,
    int Level,
    bool IsPublished,
    int ModuleCount,
    int LessonCount,
    IReadOnlyList<ModuleAdminDetail> Modules);

public sealed record ModuleAdminDetail(
    Guid Id,
    Guid CourseId,
    string Title,
    string Description,
    int Order,
    int LessonCount,
    IReadOnlyList<LessonAdminDetail> Lessons);

public sealed record LessonAdminDetail(
    Guid Id,
    Guid ModuleId,
    string Title,
    int Order,
    string Theory,
    int ExerciseCount,
    IReadOnlyList<ExerciseAdmin> Exercises);

public sealed record ExerciseAdmin(
    Guid Id,
    Guid LessonId,
    int Order,
    string Type,
    string Prompt,
    string? AnswerKeyJson,
    IReadOnlyList<string> TagCodes,
    IReadOnlyList<ExerciseOptionAdmin> Options);

public sealed record ExerciseOptionAdmin(
    Guid Id,
    int Order,
    string Text,
    bool IsCorrect);

/// <summary>Summary of a lesson returned by the lesson write endpoints (§5).</summary>
public sealed record LessonAdminSummary(
    Guid Id,
    Guid ModuleId,
    string Title,
    int Order,
    string Theory,
    int ExerciseCount);

public interface ILessonRequest
{
    string? Title { get; }

    int Order { get; }

    string? Theory { get; }
}

public sealed record CreateLessonRequest(
    string? Title,
    int Order,
    string? Theory) : ILessonRequest;

public sealed record UpdateLessonRequest(
    string? Title,
    int Order,
    string? Theory) : ILessonRequest;

public sealed record ExerciseOptionRequest(
    int Order,
    string? Text,
    bool IsCorrect);

public interface IExerciseRequest
{
    int Order { get; }

    string? Type { get; }

    string? Prompt { get; }

    string? AnswerKeyJson { get; }

    IReadOnlyList<string>? TagCodes { get; }

    IReadOnlyList<ExerciseOptionRequest>? Options { get; }
}

public sealed record CreateExerciseRequest(
    int Order,
    string? Type,
    string? Prompt,
    string? AnswerKeyJson,
    IReadOnlyList<string>? TagCodes,
    IReadOnlyList<ExerciseOptionRequest>? Options) : IExerciseRequest;

public sealed record UpdateExerciseRequest(
    int Order,
    string? Type,
    string? Prompt,
    string? AnswerKeyJson,
    IReadOnlyList<string>? TagCodes,
    IReadOnlyList<ExerciseOptionRequest>? Options) : IExerciseRequest;

public sealed record TopicTagAdmin(
    Guid Id,
    string Code,
    string Name,
    int ExerciseCount);

public interface ITagRequest
{
    string? Code { get; }

    string? Name { get; }
}

public sealed record CreateTagRequest(
    string? Code,
    string? Name) : ITagRequest;

public sealed record UpdateTagRequest(
    string? Code,
    string? Name) : ITagRequest;
