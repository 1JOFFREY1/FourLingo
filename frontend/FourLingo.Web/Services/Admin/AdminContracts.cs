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
