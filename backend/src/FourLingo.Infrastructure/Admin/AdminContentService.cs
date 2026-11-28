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

    public async Task<AdminResult<LessonAdminSummary>> CreateLessonAsync(
        Guid moduleId,
        CreateLessonRequest request,
        CancellationToken cancellationToken = default)
    {
        var moduleExists = await dbContext.Modules
            .AnyAsync(module => module.Id == moduleId, cancellationToken);

        if (!moduleExists)
        {
            return AdminResult<LessonAdminSummary>.Failure(
                AdminErrorCodes.ModuleNotFound);
        }

        var orderTaken = await dbContext.Lessons
            .AnyAsync(
                lesson => lesson.ModuleId == moduleId && lesson.Order == request.Order,
                cancellationToken);

        if (orderTaken)
        {
            return AdminResult<LessonAdminSummary>.Failure(
                AdminErrorCodes.OrderConflict);
        }

        var lesson = new Lesson
        {
            Id = Guid.NewGuid(),
            ModuleId = moduleId,
            Title = Normalize(request.Title),
            Order = request.Order,
            Theory = Normalize(request.Theory)
        };

        dbContext.Lessons.Add(lesson);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return AdminResult<LessonAdminSummary>.Failure(
                AdminErrorCodes.OrderConflict);
        }

        return AdminResult<LessonAdminSummary>.Success(
            ToSummary(lesson, exerciseCount: 0));
    }

    public async Task<AdminResult<LessonAdminSummary>> UpdateLessonAsync(
        Guid lessonId,
        UpdateLessonRequest request,
        CancellationToken cancellationToken = default)
    {
        var lesson = await dbContext.Lessons
            .SingleOrDefaultAsync(item => item.Id == lessonId, cancellationToken);

        if (lesson is null)
        {
            return AdminResult<LessonAdminSummary>.Failure(
                ContentErrorCodes.LessonNotFound);
        }

        var orderTaken = await dbContext.Lessons
            .AnyAsync(
                item => item.ModuleId == lesson.ModuleId &&
                        item.Order == request.Order &&
                        item.Id != lessonId,
                cancellationToken);

        if (orderTaken)
        {
            return AdminResult<LessonAdminSummary>.Failure(
                AdminErrorCodes.OrderConflict);
        }

        // §5.2: full replacement; ModuleId stays as it is, so a lesson cannot be
        // moved between modules through the body.
        lesson.Title = Normalize(request.Title);
        lesson.Order = request.Order;
        lesson.Theory = Normalize(request.Theory);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return AdminResult<LessonAdminSummary>.Failure(
                AdminErrorCodes.OrderConflict);
        }

        var exerciseCount = await dbContext.Exercises
            .CountAsync(exercise => exercise.LessonId == lessonId, cancellationToken);

        return AdminResult<LessonAdminSummary>.Success(
            ToSummary(lesson, exerciseCount));
    }

    public async Task<AdminResult> DeleteLessonAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        var lesson = await dbContext.Lessons
            .SingleOrDefaultAsync(item => item.Id == lessonId, cancellationToken);

        if (lesson is null)
        {
            return AdminResult.Failure(ContentErrorCodes.LessonNotFound);
        }

        // §5.3/§13 п. 7: the attempt FK is Restrict, so a lesson with history is
        // not physically deletable. Unpublishing the course is the safe path.
        var hasAttempts = await dbContext.LessonAttempts
            .AnyAsync(attempt => attempt.LessonId == lessonId, cancellationToken);

        if (hasAttempts)
        {
            return AdminResult.Failure(AdminErrorCodes.ContentInUse);
        }

        dbContext.Lessons.Remove(lesson);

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

    public async Task<AdminResult<ExerciseAdmin>> CreateExerciseAsync(
        Guid lessonId,
        CreateExerciseRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!TryParseType(request.Type, out var type))
        {
            return AdminResult<ExerciseAdmin>.Failure(
                ContentErrorCodes.ValidationError);
        }

        var lessonExists = await dbContext.Lessons
            .AnyAsync(lesson => lesson.Id == lessonId, cancellationToken);

        if (!lessonExists)
        {
            return AdminResult<ExerciseAdmin>.Failure(
                ContentErrorCodes.LessonNotFound);
        }

        var orderTaken = await dbContext.Exercises
            .AnyAsync(
                exercise => exercise.LessonId == lessonId &&
                            exercise.Order == request.Order,
                cancellationToken);

        if (orderTaken)
        {
            return AdminResult<ExerciseAdmin>.Failure(
                AdminErrorCodes.OrderConflict);
        }

        var tags = await ResolveTagsAsync(request.TagCodes, cancellationToken);
        if (!tags.Succeeded)
        {
            return AdminResult<ExerciseAdmin>.Failure(tags.ErrorCode!);
        }

        var exercise = new Exercise
        {
            Id = Guid.NewGuid(),
            LessonId = lessonId,
            Order = request.Order,
            Type = type
        };

        var newOptions = new List<ExerciseOption>();

        ApplyExercisePayload(
            exercise,
            request.Prompt,
            request.AnswerKeyJson,
            request.Options,
            newOptions);

        AddTagLinks(exercise, tags.Value!);
        dbContext.Exercises.Add(exercise);

        // New rows are tracked explicitly as Added: a dependent discovered on an
        // already-tracked parent can otherwise be treated as Modified, which
        // would UPDATE a row that does not exist yet.
        if (newOptions.Count > 0)
        {
            dbContext.ExerciseOptions.AddRange(newOptions);
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return AdminResult<ExerciseAdmin>.Failure(
                AdminErrorCodes.OrderConflict);
        }

        return AdminResult<ExerciseAdmin>.Success(
            ToExerciseAdmin(exercise, tags.Value!));
    }

    public async Task<AdminResult<ExerciseAdmin>> UpdateExerciseAsync(
        Guid exerciseId,
        UpdateExerciseRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!TryParseType(request.Type, out var type))
        {
            return AdminResult<ExerciseAdmin>.Failure(
                ContentErrorCodes.ValidationError);
        }

        var exercise = await dbContext.Exercises
            .Include(item => item.Options)
            .Include(item => item.Tags)
            .SingleOrDefaultAsync(item => item.Id == exerciseId, cancellationToken);

        if (exercise is null)
        {
            return AdminResult<ExerciseAdmin>.Failure(
                ContentErrorCodes.ExerciseNotFound);
        }

        var orderTaken = await dbContext.Exercises
            .AnyAsync(
                item => item.LessonId == exercise.LessonId &&
                        item.Order == request.Order &&
                        item.Id != exerciseId,
                cancellationToken);

        if (orderTaken)
        {
            return AdminResult<ExerciseAdmin>.Failure(
                AdminErrorCodes.OrderConflict);
        }

        var tags = await ResolveTagsAsync(request.TagCodes, cancellationToken);
        if (!tags.Succeeded)
        {
            return AdminResult<ExerciseAdmin>.Failure(tags.ErrorCode!);
        }

        // §6.2: options and tagCodes are replaced as a whole. Old rows are
        // removed and new ones get fresh server ids; the client must re-read.
        // The unique index (ExerciseId, Order) / (ExerciseId, TopicTagId) can
        // reject an insert that reuses an old key before the delete is applied,
        // so removals are flushed first inside one transaction.
        await using var transaction =
            await dbContext.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var oldOptions = exercise.Options.ToList();
            dbContext.ExerciseOptions.RemoveRange(oldOptions);
            exercise.Options.Clear();

            var oldTags = exercise.Tags.ToList();
            dbContext.ExerciseTags.RemoveRange(oldTags);
            exercise.Tags.Clear();

            await dbContext.SaveChangesAsync(cancellationToken);

            exercise.Order = request.Order;
            exercise.Type = type;

            // LessonId is not assigned: an exercise cannot move between lessons,
            // and historical attempts are not re-evaluated (§13 п. 23).
            var newOptions = new List<ExerciseOption>();

            ApplyExercisePayload(
                exercise,
                request.Prompt,
                request.AnswerKeyJson,
                request.Options,
                newOptions);

            AddTagLinks(exercise, tags.Value!);

            if (newOptions.Count > 0)
            {
                dbContext.ExerciseOptions.AddRange(newOptions);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);

            return AdminResult<ExerciseAdmin>.Failure(
                AdminErrorCodes.OrderConflict);
        }

        return AdminResult<ExerciseAdmin>.Success(
            ToExerciseAdmin(exercise, tags.Value!));
    }

    public async Task<AdminResult> DeleteExerciseAsync(
        Guid exerciseId,
        CancellationToken cancellationToken = default)
    {
        var exercise = await dbContext.Exercises
            .SingleOrDefaultAsync(item => item.Id == exerciseId, cancellationToken);

        if (exercise is null)
        {
            return AdminResult.Failure(ContentErrorCodes.ExerciseNotFound);
        }

        var hasAttempts = await dbContext.ExerciseAttempts
            .AnyAsync(attempt => attempt.ExerciseId == exerciseId, cancellationToken);

        if (hasAttempts)
        {
            return AdminResult.Failure(AdminErrorCodes.ContentInUse);
        }

        // §6.3: SRS cards are snapshots with no FK to the exercise, so they stay
        // valid and are deliberately left untouched.
        dbContext.Exercises.Remove(exercise);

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

    public async Task<AdminResult<IReadOnlyList<TopicTagAdmin>>> GetTagsAsync(
        CancellationToken cancellationToken = default)
    {
        var tags = await dbContext.TopicTags
            .AsNoTracking()
            .Select(tag => new
            {
                tag.Id,
                tag.Code,
                tag.Name,
                ExerciseCount = tag.Exercises.Count()
            })
            .ToListAsync(cancellationToken);

        IReadOnlyList<TopicTagAdmin> response = tags
            .OrderBy(tag => tag.Code, StringComparer.Ordinal)
            .Select(tag => new TopicTagAdmin(
                tag.Id,
                tag.Code,
                tag.Name,
                tag.ExerciseCount))
            .ToList();

        return AdminResult<IReadOnlyList<TopicTagAdmin>>.Success(response);
    }

    public async Task<AdminResult<TopicTagAdmin>> GetTagAsync(
        Guid tagId,
        CancellationToken cancellationToken = default)
    {
        var tag = await dbContext.TopicTags
            .AsNoTracking()
            .Where(item => item.Id == tagId)
            .Select(item => new
            {
                item.Id,
                item.Code,
                item.Name,
                ExerciseCount = item.Exercises.Count()
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (tag is null)
        {
            return AdminResult<TopicTagAdmin>.Failure(
                AdminErrorCodes.TopicTagNotFound);
        }

        return AdminResult<TopicTagAdmin>.Success(
            new TopicTagAdmin(tag.Id, tag.Code, tag.Name, tag.ExerciseCount));
    }

    public async Task<AdminResult<TopicTagAdmin>> CreateTagAsync(
        CreateTagRequest request,
        CancellationToken cancellationToken = default)
    {
        var code = Normalize(request.Code);
        var codeTaken = await dbContext.TopicTags
            .AnyAsync(tag => tag.Code == code, cancellationToken);

        if (codeTaken)
        {
            return AdminResult<TopicTagAdmin>.Failure(
                AdminErrorCodes.TagCodeTaken);
        }

        var tag = new TopicTag
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = Normalize(request.Name)
        };

        dbContext.TopicTags.Add(tag);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The unique index on Code is the last line of defence (§11).
            return AdminResult<TopicTagAdmin>.Failure(
                AdminErrorCodes.TagCodeTaken);
        }

        return AdminResult<TopicTagAdmin>.Success(
            new TopicTagAdmin(tag.Id, tag.Code, tag.Name, ExerciseCount: 0));
    }

    public async Task<AdminResult<TopicTagAdmin>> UpdateTagAsync(
        Guid tagId,
        UpdateTagRequest request,
        CancellationToken cancellationToken = default)
    {
        var tag = await dbContext.TopicTags
            .SingleOrDefaultAsync(item => item.Id == tagId, cancellationToken);

        if (tag is null)
        {
            return AdminResult<TopicTagAdmin>.Failure(
                AdminErrorCodes.TopicTagNotFound);
        }

        var code = Normalize(request.Code);
        var codeTaken = await dbContext.TopicTags
            .AnyAsync(
                item => item.Code == code && item.Id != tagId,
                cancellationToken);

        if (codeTaken)
        {
            return AdminResult<TopicTagAdmin>.Failure(
                AdminErrorCodes.TagCodeTaken);
        }

        tag.Code = code;
        tag.Name = Normalize(request.Name);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return AdminResult<TopicTagAdmin>.Failure(
                AdminErrorCodes.TagCodeTaken);
        }

        var exerciseCount = await dbContext.ExerciseTags
            .CountAsync(link => link.TopicTagId == tagId, cancellationToken);

        return AdminResult<TopicTagAdmin>.Success(
            new TopicTagAdmin(tag.Id, tag.Code, tag.Name, exerciseCount));
    }

    public async Task<AdminResult> DeleteTagAsync(
        Guid tagId,
        CancellationToken cancellationToken = default)
    {
        var tag = await dbContext.TopicTags
            .SingleOrDefaultAsync(item => item.Id == tagId, cancellationToken);

        if (tag is null)
        {
            return AdminResult.Failure(AdminErrorCodes.TopicTagNotFound);
        }

        // §7.5: deleting a linked tag would silently drop a topic from the
        // analytics and SRS history, so it is blocked.
        var isLinked = await dbContext.ExerciseTags
            .AnyAsync(link => link.TopicTagId == tagId, cancellationToken);

        if (isLinked)
        {
            return AdminResult.Failure(AdminErrorCodes.ContentInUse);
        }

        dbContext.TopicTags.Remove(tag);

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

    private static LessonAdminSummary ToSummary(Lesson lesson, int exerciseCount) =>
        new(
            lesson.Id,
            lesson.ModuleId,
            lesson.Title,
            lesson.Order,
            lesson.Theory,
            exerciseCount);

    private static ExerciseAdmin ToExerciseAdmin(
        Exercise exercise,
        IReadOnlyList<TopicTag> tags) =>
        new(
            exercise.Id,
            exercise.LessonId,
            exercise.Order,
            ToWire(exercise.Type),
            exercise.Prompt,
            exercise.AnswerKeyJson,
            tags
                .Select(tag => tag.Code)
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
                .ToList());

    /// <summary>
    /// Resolves <c>tagCodes</c> to tag rows. An unknown code fails the whole
    /// write with <c>topic_tag_not_found</c> (§6.1); the request is atomic.
    /// </summary>
    private async Task<AdminResult<IReadOnlyList<TopicTag>>> ResolveTagsAsync(
        IReadOnlyList<string>? codes,
        CancellationToken cancellationToken)
    {
        if (codes is null || codes.Count == 0)
        {
            return AdminResult<IReadOnlyList<TopicTag>>.Success([]);
        }

        var distinctCodes = codes
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var tags = await dbContext.TopicTags
            .Where(tag => distinctCodes.Contains(tag.Code))
            .ToListAsync(cancellationToken);

        if (tags.Count != distinctCodes.Count)
        {
            return AdminResult<IReadOnlyList<TopicTag>>.Failure(
                AdminErrorCodes.TopicTagNotFound);
        }

        return AdminResult<IReadOnlyList<TopicTag>>.Success(tags);
    }

    private static void ApplyExercisePayload(
        Exercise exercise,
        string? prompt,
        string? answerKeyJson,
        IReadOnlyList<ExerciseOptionRequest>? options,
        ICollection<ExerciseOption> newOptions)
    {
        exercise.Prompt = Normalize(prompt);

        if (exercise.Type == ExerciseType.Choice)
        {
            // §2.3: choice correctness lives only in options, never in the key.
            exercise.AnswerKeyJson = null;

            foreach (var option in options ?? [])
            {
                var entity = new ExerciseOption
                {
                    Id = Guid.NewGuid(),
                    Order = option.Order,
                    Text = Normalize(option.Text),
                    IsCorrect = option.IsCorrect
                };

                exercise.Options.Add(entity);
                newOptions.Add(entity);
            }

            return;
        }

        exercise.AnswerKeyJson = string.IsNullOrWhiteSpace(answerKeyJson)
            ? null
            : answerKeyJson.Trim();
    }

    private void AddTagLinks(Exercise exercise, IReadOnlyList<TopicTag> tags)
    {
        var links = new List<ExerciseTag>();

        foreach (var tag in tags)
        {
            var link = new ExerciseTag
            {
                ExerciseId = exercise.Id,
                TopicTagId = tag.Id
            };

            exercise.Tags.Add(link);
            links.Add(link);
        }

        if (links.Count > 0)
        {
            dbContext.ExerciseTags.AddRange(links);
        }
    }

    private static bool TryParseType(string? wire, out ExerciseType type)
    {
        switch (wire)
        {
            case "choice":
                type = ExerciseType.Choice;
                return true;
            case "translation":
                type = ExerciseType.Translation;
                return true;
            case "matching":
                type = ExerciseType.Matching;
                return true;
            case "fill_blank":
                type = ExerciseType.FillBlank;
                return true;
            case "audio_stub":
                type = ExerciseType.AudioStub;
                return true;
            default:
                type = default;
                return false;
        }
    }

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
