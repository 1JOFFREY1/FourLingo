namespace FourLingo.Web.Services.Admin;

// Контракт админки — docs/API_ADMIN.md. Все эндпоинты требуют роль Admin: гость получает 401,
// студент — 403 forbidden (§1). Поля приходят с сервера в camelCase.

/// <summary>Элемент списка курсов и ответ записи курса: GET/POST/PUT/PATCH /api/v1/admin/courses (§3).</summary>
public sealed record CourseAdminSummary(
    Guid Id,
    string Title,
    string Description,
    int Level,
    bool IsPublished,
    int ModuleCount,
    int LessonCount);

/// <summary>
/// Тело POST/PUT курса (§3.3, §3.4). <c>isPublished</c> здесь нет: публикация идёт только
/// через PATCH /courses/{id}/publication, чтобы операция оставалась идемпотентной.
/// </summary>
public sealed record CourseAdminRequest(string? Title, string? Description, int Level);

/// <summary>Тело PATCH /courses/{id}/publication (§3.6).</summary>
public sealed record SetCoursePublicationRequest(bool IsPublished);

/// <summary>
/// Ответ GET /api/v1/admin/courses/{id}: полное дерево курса (§3.2). Экран модулей
/// использует только <see cref="Modules"/>; вложенные уроки и упражнения приходят
/// в этом же ответе, но это единственная точка чтения для них.
/// </summary>
public sealed record CourseAdminDetail(
    Guid Id,
    string Title,
    string Description,
    int Level,
    bool IsPublished,
    int ModuleCount,
    int LessonCount,
    IReadOnlyList<ModuleAdminSummary> Modules);

/// <summary>Модуль в дереве курса, ответ POST/PUT модуля (§4.1–§4.2).</summary>
public sealed record ModuleAdminSummary(
    Guid Id,
    Guid CourseId,
    string Title,
    string Description,
    int Order,
    int LessonCount);

/// <summary>Тело POST/PUT модуля (§4.1–§4.2). <c>courseId</c> берётся из маршрута.</summary>
public sealed record ModuleAdminRequest(string? Title, string? Description, int Order);

// §9. Статистика

/// <summary>Обзор активности и прохождений: GET /api/v1/admin/stats/overview (§9.1).</summary>
public sealed record StatsOverview(
    int TotalUsers,
    int ActiveToday,
    int ActiveLast7Days,
    int ActiveLast30Days,
    int CompletedLessonsToday,
    int CompletedLessonsLast7Days,
    int CompletedLessonsLast30Days);

/// <summary>Статистика по уроку: элемент GET /api/v1/admin/stats/lessons (§9.2).</summary>
public sealed record LessonStatsItem(
    Guid LessonId,
    Guid CourseId,
    Guid ModuleId,
    string Title,
    string CourseTitle,
    string ModuleTitle,
    bool CourseIsPublished,
    int StartedCount,
    int CompletedCount,
    int PassedCount,
    int? AverageScore,
    DateTimeOffset? LastCompletedAtUtc);

/// <summary>Ответ GET /api/v1/admin/stats/lessons (§9.2).</summary>
public sealed record LessonStatsResponse(IReadOnlyList<LessonStatsItem> Items);

/// <summary>Статистика ошибок по тегу: элемент GET /api/v1/admin/stats/errors (§9.3).</summary>
public sealed record TopicErrorStatsItem(
    string TagCode,
    string TagName,
    int AnsweredCount,
    int CorrectCount,
    int IncorrectCount,
    int AccuracyPercent,
    bool Weak);

/// <summary>Ответ GET /api/v1/admin/stats/errors (§9.3).</summary>
public sealed record TopicErrorStatsResponse(IReadOnlyList<TopicErrorStatsItem> Items);
