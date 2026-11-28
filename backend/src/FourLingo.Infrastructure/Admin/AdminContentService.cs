using FourLingo.Application.Admin;
using FourLingo.Application.Content;
using FourLingo.Domain.Content;
using FourLingo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Admin;

/// <summary>
/// Admin CRUD of <c>docs/API_ADMIN.md</c> §3–§4. The service returns admin
/// DTOs and never touches the learner-facing catalog. Publication changes only
/// <see cref="Course.IsPublished"/>; there is no flag on modules or lessons.
/// </summary>
public sealed class AdminContentService(AppDbContext dbContext) : IAdminContentService
{
    public async Task<AdminResult<IReadOnlyList<CourseAdminSummary>>> GetCoursesAsync(
        CancellationToken cancellationToken = default)
    {
        var courses = await dbContext.Courses
            .AsNoTracking()
            .Select(course => new
            {
                course.Id,
                course.Title,
                course.Description,
                course.Level,
                course.IsPublished,
                ModuleCount = course.Modules.Count(),
                LessonCount = course.Modules
                    .SelectMany(module => module.Lessons)
                    .Count()
            })
            .ToListAsync(cancellationToken);

        // §3.1: level ascending, then title (Ordinal), then id. Sorting in
        // memory keeps the Ordinal comparison independent of SQLite collation.
        IReadOnlyList<CourseAdminSummary> response = courses
            .OrderBy(course => course.Level)
            .ThenBy(course => course.Title, StringComparer.Ordinal)
            .ThenBy(course => course.Id)
            .Select(course => new CourseAdminSummary(
                course.Id,
                course.Title,
                course.Description,
                course.Level,
                course.IsPublished,
                course.ModuleCount,
                course.LessonCount))
            .ToList();

        return AdminResult<IReadOnlyList<CourseAdminSummary>>.Success(response);
    }

    public async Task<AdminResult<CourseAdminDetail>> GetCourseAsync(
        Guid courseId,
        CancellationToken cancellationToken = default)
    {
        // One projection loads the whole tree, so the response does not issue a
        // query per module, lesson, exercise or option.
        var course = await dbContext.Courses
            .AsNoTracking()
            .Where(item => item.Id == courseId)
            .Select(item => new
            {
                item.Id,
                item.Title,
                item.Description,
                item.Level,
                item.IsPublished,
                Modules = item.Modules
                    .Select(module => new
                    {
                        module.Id,
                        module.CourseId,
                        module.Title,
                        module.Description,
                        module.Order,
                        Lessons = module.Lessons
                            .Select(lesson => new
                            {
                                lesson.Id,
                                lesson.ModuleId,
                                lesson.Title,
                                lesson.Order,
                                lesson.Theory,
                                Exercises = lesson.Exercises
                                    .Select(exercise => new
                                    {
                                        exercise.Id,
                                        exercise.LessonId,
                                        exercise.Order,
                                        exercise.Type,
                                        exercise.Prompt,
                                        exercise.AnswerKeyJson,
                                        TagCodes = exercise.Tags
                                            .Select(tag => tag.TopicTag.Code)
                                            .ToList(),
                                        Options = exercise.Options
                                            .Select(option => new
                                            {
                                                option.Id,
                                                option.Order,
                                                option.Text,
                                                option.IsCorrect
                                            })
                                            .ToList()
                                    })
                                    .ToList()
                            })
                            .ToList()
                    })
                    .ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (course is null)
        {
            return AdminResult<CourseAdminDetail>.Failure(
                ContentErrorCodes.CourseNotFound);
        }

        var modules = course.Modules
            .OrderBy(module => module.Order)
            .ThenBy(module => module.Id)
            .Select(module =>
            {
                var lessons = module.Lessons
                    .OrderBy(lesson => lesson.Order)
                    .ThenBy(lesson => lesson.Id)
                    .Select(lesson =>
                    {
                        var exercises = lesson.Exercises
                            .OrderBy(exercise => exercise.Order)
                            .ThenBy(exercise => exercise.Id)
                            .Select(exercise => new ExerciseAdmin(
                                exercise.Id,
                                exercise.LessonId,
                                exercise.Order,
                                ToWire(exercise.Type),
                                exercise.Prompt,
                                exercise.AnswerKeyJson,
                                exercise.TagCodes
                                    .OrderBy(code => code, StringComparer.Ordinal)
                                    .ToList(),
                                exercise.Options
                                    .OrderBy(option => option.Order)
                                    .ThenBy(option => option.Id)
                                    .Select(option => new ExerciseOptionAdmin(
                                        option.Id,
                                        option.Order,
                                        option.Text,
                                        option.IsCorrect))
                                    .ToList()))
                            .ToList();

                        return new LessonAdminDetail(
                            lesson.Id,
                            lesson.ModuleId,
                            lesson.Title,
                            lesson.Order,
                            lesson.Theory,
                            exercises.Count,
                            exercises);
                    })
                    .ToList();

                return new ModuleAdminDetail(
                    module.Id,
                    module.CourseId,
                    module.Title,
                    module.Description,
                    module.Order,
                    lessons.Count,
                    lessons);
            })
            .ToList();

        var lessonCount = modules.Sum(module => module.Lessons.Count);

        return AdminResult<CourseAdminDetail>.Success(
            new CourseAdminDetail(
                course.Id,
                course.Title,
                course.Description,
                course.Level,
                course.IsPublished,
                modules.Count,
                lessonCount,
                modules));
    }

    public async Task<AdminResult<CourseAdminSummary>> CreateCourseAsync(
        CreateCourseRequest request,
        CancellationToken cancellationToken = default)
    {
        var course = new Course
        {
            Id = Guid.NewGuid(),
            Title = Normalize(request.Title),
            Description = Normalize(request.Description),
            Level = request.Level,

            // §3.3: a new course is always a draft; publication is a separate
            // idempotent PATCH.
            IsPublished = false
        };

        dbContext.Courses.Add(course);
        await dbContext.SaveChangesAsync(cancellationToken);

        return AdminResult<CourseAdminSummary>.Success(ToSummary(course, 0, 0));
    }

    public async Task<AdminResult<CourseAdminSummary>> UpdateCourseAsync(
        Guid courseId,
        UpdateCourseRequest request,
        CancellationToken cancellationToken = default)
    {
        var course = await dbContext.Courses
            .SingleOrDefaultAsync(item => item.Id == courseId, cancellationToken);

        if (course is null)
        {
            return AdminResult<CourseAdminSummary>.Failure(
                ContentErrorCodes.CourseNotFound);
        }

        // §3.4: full replacement of the editable fields; IsPublished is owned by
        // the publication endpoint and is left untouched.
        course.Title = Normalize(request.Title);
        course.Description = Normalize(request.Description);
        course.Level = request.Level;

        await dbContext.SaveChangesAsync(cancellationToken);

        var counts = await LoadCountsAsync(courseId, cancellationToken);
        return AdminResult<CourseAdminSummary>.Success(
            ToSummary(course, counts.ModuleCount, counts.LessonCount));
    }

    public async Task<AdminResult> DeleteCourseAsync(
        Guid courseId,
        CancellationToken cancellationToken = default)
    {
        var course = await dbContext.Courses
            .SingleOrDefaultAsync(item => item.Id == courseId, cancellationToken);

        if (course is null)
        {
            return AdminResult.Failure(ContentErrorCodes.CourseNotFound);
        }

        // §3.5/§13 п. 7: attempts keep history, so the FK is Restrict. The safe
        // path is unpublishing, not deleting.
        var hasAttempts = await dbContext.LessonAttempts
            .AnyAsync(
                attempt => attempt.Lesson.Module.CourseId == courseId,
                cancellationToken);

        if (hasAttempts)
        {
            return AdminResult.Failure(AdminErrorCodes.ContentInUse);
        }

        dbContext.Courses.Remove(course);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A concurrent attempt can appear between the check and the delete;
            // the FK Restrict is the last line of defence (§11).
            return AdminResult.Failure(AdminErrorCodes.ContentInUse);
        }

        return AdminResult.Success();
    }

    public async Task<AdminResult<CourseAdminSummary>> SetPublicationAsync(
        Guid courseId,
        bool isPublished,
        CancellationToken cancellationToken = default)
    {
        var course = await dbContext.Courses
            .SingleOrDefaultAsync(item => item.Id == courseId, cancellationToken);

        if (course is null)
        {
            return AdminResult<CourseAdminSummary>.Failure(
                ContentErrorCodes.CourseNotFound);
        }

        // §3.6: idempotent; only the course flag changes. An empty course may be
        // published on purpose (§13 п. 19).
        course.IsPublished = isPublished;
        await dbContext.SaveChangesAsync(cancellationToken);

        var counts = await LoadCountsAsync(courseId, cancellationToken);
        return AdminResult<CourseAdminSummary>.Success(
            ToSummary(course, counts.ModuleCount, counts.LessonCount));
    }

    public async Task<AdminResult<ModuleAdminSummary>> CreateModuleAsync(
        Guid courseId,
        CreateModuleRequest request,
        CancellationToken cancellationToken = default)
    {
        var courseExists = await dbContext.Courses
            .AnyAsync(course => course.Id == courseId, cancellationToken);

        if (!courseExists)
        {
            return AdminResult<ModuleAdminSummary>.Failure(
                ContentErrorCodes.CourseNotFound);
        }

        var orderTaken = await dbContext.Modules
            .AnyAsync(
                module => module.CourseId == courseId && module.Order == request.Order,
                cancellationToken);

        if (orderTaken)
        {
            return AdminResult<ModuleAdminSummary>.Failure(
                AdminErrorCodes.OrderConflict);
        }

        var module = new Module
        {
            Id = Guid.NewGuid(),
            CourseId = courseId,
            Title = Normalize(request.Title),
            Description = Normalize(request.Description),
            Order = request.Order
        };

        dbContext.Modules.Add(module);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The unique index (CourseId, Order) may win a race with the check
            // above; §11 maps it to order_conflict, not 500.
            return AdminResult<ModuleAdminSummary>.Failure(
                AdminErrorCodes.OrderConflict);
        }

        return AdminResult<ModuleAdminSummary>.Success(
            ToSummary(module, lessonCount: 0));
    }

    public async Task<AdminResult<ModuleAdminSummary>> UpdateModuleAsync(
        Guid moduleId,
        UpdateModuleRequest request,
        CancellationToken cancellationToken = default)
    {
        var module = await dbContext.Modules
            .SingleOrDefaultAsync(item => item.Id == moduleId, cancellationToken);

        if (module is null)
        {
            return AdminResult<ModuleAdminSummary>.Failure(
                AdminErrorCodes.ModuleNotFound);
        }

        var orderTaken = await dbContext.Modules
            .AnyAsync(
                item => item.CourseId == module.CourseId &&
                        item.Order == request.Order &&
                        item.Id != moduleId,
                cancellationToken);

        if (orderTaken)
        {
            return AdminResult<ModuleAdminSummary>.Failure(
                AdminErrorCodes.OrderConflict);
        }

        // §4.2: full replacement; CourseId stays as it is, so a module cannot be
        // moved between courses through the body.
        module.Title = Normalize(request.Title);
        module.Description = Normalize(request.Description);
        module.Order = request.Order;

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return AdminResult<ModuleAdminSummary>.Failure(
                AdminErrorCodes.OrderConflict);
        }

        var lessonCount = await dbContext.Lessons
            .CountAsync(lesson => lesson.ModuleId == moduleId, cancellationToken);

        return AdminResult<ModuleAdminSummary>.Success(
            ToSummary(module, lessonCount));
    }

    public async Task<AdminResult> DeleteModuleAsync(
        Guid moduleId,
        CancellationToken cancellationToken = default)
    {
        var module = await dbContext.Modules
            .SingleOrDefaultAsync(item => item.Id == moduleId, cancellationToken);

        if (module is null)
        {
            return AdminResult.Failure(AdminErrorCodes.ModuleNotFound);
        }

        var hasAttempts = await dbContext.LessonAttempts
            .AnyAsync(
                attempt => attempt.Lesson.ModuleId == moduleId,
                cancellationToken);

        if (hasAttempts)
        {
            return AdminResult.Failure(AdminErrorCodes.ContentInUse);
        }

        dbContext.Modules.Remove(module);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return AdminResult.Failure(AdminErrorCodes.ContentInUse);
        }

        return AdminResult.Success();
    }

    private async Task<(int ModuleCount, int LessonCount)> LoadCountsAsync(
        Guid courseId,
        CancellationToken cancellationToken)
    {
        var counts = await dbContext.Courses
            .AsNoTracking()
            .Where(course => course.Id == courseId)
            .Select(course => new
            {
                ModuleCount = course.Modules.Count(),
                LessonCount = course.Modules
                    .SelectMany(module => module.Lessons)
                    .Count()
            })
            .SingleAsync(cancellationToken);

        return (counts.ModuleCount, counts.LessonCount);
    }

    private static CourseAdminSummary ToSummary(
        Course course,
        int moduleCount,
        int lessonCount) =>
        new(
            course.Id,
            course.Title,
            course.Description,
            course.Level,
            course.IsPublished,
            moduleCount,
            lessonCount);

    private static ModuleAdminSummary ToSummary(Module module, int lessonCount) =>
        new(
            module.Id,
            module.CourseId,
            module.Title,
            module.Description,
            module.Order,
            lessonCount);

    private static string Normalize(string? value) => value?.Trim() ?? string.Empty;

    private static string ToWire(ExerciseType type) => type switch
    {
        ExerciseType.Choice => "choice",
        ExerciseType.Translation => "translation",
        ExerciseType.Matching => "matching",
        ExerciseType.FillBlank => "fill_blank",
        ExerciseType.AudioStub => "audio_stub",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };
}
