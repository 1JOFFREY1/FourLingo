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
