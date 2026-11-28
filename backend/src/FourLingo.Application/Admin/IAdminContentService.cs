namespace FourLingo.Application.Admin;

/// <summary>
/// Admin content management of <c>docs/API_ADMIN.md</c> §3–§4. Only courses and
/// modules are writable in #80b; lessons, exercises and tags arrive in #80c.
/// </summary>
public interface IAdminContentService
{
    Task<AdminResult<IReadOnlyList<CourseAdminSummary>>> GetCoursesAsync(
        CancellationToken cancellationToken = default);

    Task<AdminResult<CourseAdminDetail>> GetCourseAsync(
        Guid courseId,
        CancellationToken cancellationToken = default);

    Task<AdminResult<CourseAdminSummary>> CreateCourseAsync(
        CreateCourseRequest request,
        CancellationToken cancellationToken = default);

    Task<AdminResult<CourseAdminSummary>> UpdateCourseAsync(
        Guid courseId,
        UpdateCourseRequest request,
        CancellationToken cancellationToken = default);

    Task<AdminResult> DeleteCourseAsync(
        Guid courseId,
        CancellationToken cancellationToken = default);

    Task<AdminResult<CourseAdminSummary>> SetPublicationAsync(
        Guid courseId,
        bool isPublished,
        CancellationToken cancellationToken = default);

    Task<AdminResult<ModuleAdminSummary>> CreateModuleAsync(
        Guid courseId,
        CreateModuleRequest request,
        CancellationToken cancellationToken = default);

    Task<AdminResult<ModuleAdminSummary>> UpdateModuleAsync(
        Guid moduleId,
        UpdateModuleRequest request,
        CancellationToken cancellationToken = default);

    Task<AdminResult> DeleteModuleAsync(
        Guid moduleId,
        CancellationToken cancellationToken = default);
}
