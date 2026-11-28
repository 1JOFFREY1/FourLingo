namespace FourLingo.Application.Admin;

/// <summary>
/// Admin content management of <c>docs/API_ADMIN.md</c> §3–§7. Courses and
/// modules arrive from #80b; lessons, exercises and tags from #80c.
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

    Task<AdminResult<LessonAdminSummary>> CreateLessonAsync(
        Guid moduleId,
        CreateLessonRequest request,
        CancellationToken cancellationToken = default);

    Task<AdminResult<LessonAdminSummary>> UpdateLessonAsync(
        Guid lessonId,
        UpdateLessonRequest request,
        CancellationToken cancellationToken = default);

    Task<AdminResult> DeleteLessonAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default);

    Task<AdminResult<ExerciseAdmin>> CreateExerciseAsync(
        Guid lessonId,
        CreateExerciseRequest request,
        CancellationToken cancellationToken = default);

    Task<AdminResult<ExerciseAdmin>> UpdateExerciseAsync(
        Guid exerciseId,
        UpdateExerciseRequest request,
        CancellationToken cancellationToken = default);

    Task<AdminResult> DeleteExerciseAsync(
        Guid exerciseId,
        CancellationToken cancellationToken = default);

    Task<AdminResult<IReadOnlyList<TopicTagAdmin>>> GetTagsAsync(
        CancellationToken cancellationToken = default);

    Task<AdminResult<TopicTagAdmin>> GetTagAsync(
        Guid tagId,
        CancellationToken cancellationToken = default);

    Task<AdminResult<TopicTagAdmin>> CreateTagAsync(
        CreateTagRequest request,
        CancellationToken cancellationToken = default);

    Task<AdminResult<TopicTagAdmin>> UpdateTagAsync(
        Guid tagId,
        UpdateTagRequest request,
        CancellationToken cancellationToken = default);

    Task<AdminResult> DeleteTagAsync(
        Guid tagId,
        CancellationToken cancellationToken = default);
}
