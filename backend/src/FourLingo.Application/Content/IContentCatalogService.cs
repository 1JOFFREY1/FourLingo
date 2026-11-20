namespace FourLingo.Application.Content;

public interface IContentCatalogService
{
    Task<ContentResult<IReadOnlyList<CourseSummaryResponse>>> GetCoursesAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ContentResult<CourseDetailResponse>> GetCourseAsync(
        Guid userId,
        Guid courseId,
        CancellationToken cancellationToken = default);

    Task<ContentResult<LessonDetailResponse>> GetLessonAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default);
}
