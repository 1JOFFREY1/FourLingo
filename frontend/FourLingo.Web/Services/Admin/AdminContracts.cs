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
/// Ответ GET /api/v1/admin/courses/{id}: полное дерево курса (§3.2). Это единственная
/// точка чтения модулей, уроков и упражнений: после любой записи экран перечитывает дерево.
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

/// <summary>Модуль в дереве курса (§3.2): в отличие от ответа записи содержит уроки.</summary>
public sealed record ModuleAdminDetail(
    Guid Id,
    Guid CourseId,
    string Title,
    string Description,
    int Order,
    int LessonCount,
    IReadOnlyList<LessonAdminDetail> Lessons);

/// <summary>Урок в дереве курса (§3.2): единственная точка чтения упражнений.</summary>
public sealed record LessonAdminDetail(
    Guid Id,
    Guid ModuleId,
    string Title,
    int Order,
    string Theory,
    int ExerciseCount,
    IReadOnlyList<ExerciseAdmin> Exercises);

/// <summary>Упражнение в дереве курса и ответ POST/PUT упражнения (§6.1–§6.2).</summary>
public sealed record ExerciseAdmin(
    Guid Id,
    Guid LessonId,
    int Order,
    string Type,
    string Prompt,
    string? AnswerKeyJson,
    IReadOnlyList<string> TagCodes,
    IReadOnlyList<ExerciseOptionAdmin> Options);

/// <summary>Вариант ответа упражнения типа <c>choice</c>.</summary>
public sealed record ExerciseOptionAdmin(
    Guid Id,
    int Order,
    string Text,
    bool IsCorrect);

/// <summary>Модуль в ответе POST/PUT модуля (§4.1–§4.2): без вложенного дерева.</summary>
public sealed record ModuleAdminSummary(
    Guid Id,
    Guid CourseId,
    string Title,
    string Description,
    int Order,
    int LessonCount);

/// <summary>Тело POST/PUT модуля (§4.1–§4.2). <c>courseId</c> берётся из маршрута.</summary>
public sealed record ModuleAdminRequest(string? Title, string? Description, int Order);

/// <summary>Урок в ответе POST/PUT урока (§5.1–§5.2): без упражнений.</summary>
public sealed record LessonAdminSummary(
    Guid Id,
    Guid ModuleId,
    string Title,
    int Order,
    string Theory,
    int ExerciseCount);

/// <summary>Тело POST/PUT урока (§5.1–§5.2). <c>moduleId</c> берётся из маршрута.</summary>
public sealed record LessonAdminRequest(string? Title, int Order, string? Theory);

/// <summary>
/// Тело POST/PUT упражнения (§6.1–§6.2). <c>answerKeyJson</c> — JSON-строка:
/// массив принятых ответов или объект пар для <c>matching</c>; для <c>choice</c> — <c>null</c>.
/// </summary>
public sealed record ExerciseAdminRequest(
    int Order,
    string? Type,
    string? Prompt,
    string? AnswerKeyJson,
    IReadOnlyList<string>? TagCodes,
    IReadOnlyList<ExerciseOptionRequest>? Options);

/// <summary>Вариант ответа в теле упражнения <c>choice</c>. <c>id</c> генерирует сервер.</summary>
public sealed record ExerciseOptionRequest(int Order, string? Text, bool IsCorrect);

/// <summary>Элемент GET /admin/tags (§7.1). Используется для выбора тем упражнения.</summary>
public sealed record TopicTagAdmin(Guid Id, string Code, string Name, int ExerciseCount);

// §8. Пользователи и роли

/// <summary>Пользователь в админ-API: GET /admin/users, GET /admin/users/{id}, PATCH /admin/users/{id}/role (§8.1–§8.3).</summary>
public sealed record AdminUser(
    Guid Id,
    string Email,
    string? DisplayName,
    int Level,
    string Role,
    DateTimeOffset CreatedAtUtc,
    string? TimeZoneId);

/// <summary>Пагинированный ответ GET /api/v1/admin/users (§8.1).</summary>
public sealed record AdminUsersPage(
    IReadOnlyList<AdminUser> Items,
    int Page,
    int PageSize,
    int TotalCount);

/// <summary>Тело PATCH /api/v1/admin/users/{userId}/role (§8.3).</summary>
public sealed record SetUserRoleRequest(string Role);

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
