using System.Text.Json;
using FourLingo.Application.Content;
using FourLingo.Domain.Content;
using FourLingo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Content;

public sealed class ContentCatalogService(AppDbContext dbContext)
    : IContentCatalogService
{
    public async Task<ContentResult<IReadOnlyList<CourseSummaryResponse>>> GetCoursesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        // Stable catalog order: title first, id as a tie-breaker for equal titles.
        // The contract does not prescribe an order, but the UI needs deterministic output.
        var courses = await dbContext.Courses
            .AsNoTracking()
            .Where(course => course.IsPublished)
            .OrderBy(course => course.Title)
            .ThenBy(course => course.Id)
            .Select(course => new
            {
                course.Id,
                course.Title,
                course.Description,
                course.Level,
                ModuleCount = course.Modules.Count(),
                LessonCount = course.Modules
                    .SelectMany(module => module.Lessons)
                    .Count(),
                CompletedLessonCount = course.Modules
                    .SelectMany(module => module.Lessons)
                    .Count(lesson => lesson.Attempts.Any(attempt =>
                        attempt.UserId == userId && attempt.CompletedAtUtc != null))
            })
            .ToListAsync(cancellationToken);

        IReadOnlyList<CourseSummaryResponse> response = courses
            .Select(course => new CourseSummaryResponse(
                course.Id,
                course.Title,
                course.Description,
                course.Level,
                course.ModuleCount,
                course.LessonCount,
                course.CompletedLessonCount,
                ProgressCalculator.Percent(
                    course.CompletedLessonCount,
                    course.LessonCount)))
            .ToList();

        return ContentResult<IReadOnlyList<CourseSummaryResponse>>.Success(response);
    }

    public async Task<ContentResult<CourseDetailResponse>> GetCourseAsync(
        Guid userId,
        Guid courseId,
        CancellationToken cancellationToken = default)
    {
        var course = await dbContext.Courses
            .AsNoTracking()
            .Where(item => item.Id == courseId)
            .Select(item => new
            {
                item.Id,
                item.Title,
                item.Description,
                item.Level,
                item.IsPublished
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (course is null)
        {
            return ContentResult<CourseDetailResponse>.Failure(
                ContentErrorCodes.CourseNotFound);
        }

        if (!course.IsPublished)
        {
            return ContentResult<CourseDetailResponse>.Failure(
                ContentErrorCodes.CourseNotPublished);
        }

        // Lessons and their per-user aggregates are loaded in one query, so the
        // response never triggers an additional round-trip per lesson.
        var modules = await dbContext.Modules
            .AsNoTracking()
            .Where(module => module.CourseId == courseId)
            .OrderBy(module => module.Order)
            .Select(module => new
            {
                module.Id,
                module.Title,
                module.Description,
                module.Order,
                Lessons = module.Lessons
                    .OrderBy(lesson => lesson.Order)
                    .Select(lesson => new
                    {
                        lesson.Id,
                        lesson.Title,
                        lesson.Order,
                        ExerciseCount = lesson.Exercises
                            .Select(exercise => exercise.Id)
                            .Count(),
                        Completed = lesson.Attempts.Any(attempt =>
                            attempt.UserId == userId &&
                            attempt.CompletedAtUtc != null),
                        BestScore = lesson.Attempts
                            .Where(attempt =>
                                attempt.UserId == userId &&
                                attempt.CompletedAtUtc != null)
                            .Max(attempt => (int?)attempt.Score),
                        AttemptCount = lesson.Attempts.Count(attempt =>
                            attempt.UserId == userId &&
                            attempt.CompletedAtUtc != null)
                    })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        IReadOnlyList<ModuleResponse> moduleResponses = modules
            .Select(module =>
            {
                var lessons = module.Lessons
                    .Select(lesson => new LessonSummaryResponse(
                        lesson.Id,
                        lesson.Title,
                        lesson.Order,
                        lesson.ExerciseCount,
                        lesson.Completed,
                        lesson.BestScore,
                        lesson.AttemptCount))
                    .ToList();

                return new ModuleResponse(
                    module.Id,
                    module.Title,
                    module.Description,
                    module.Order,
                    ProgressCalculator.Percent(
                        lessons.Count(lesson => lesson.Completed),
                        lessons.Count),
                    lessons);
            })
            .ToList();

        var lessonCount = moduleResponses.Sum(module => module.Lessons.Count);
        var completedLessonCount = moduleResponses
            .Sum(module => module.Lessons.Count(lesson => lesson.Completed));

        return ContentResult<CourseDetailResponse>.Success(
            new CourseDetailResponse(
                course.Id,
                course.Title,
                course.Description,
                course.Level,
                ProgressCalculator.Percent(completedLessonCount, lessonCount),
                moduleResponses));
    }

    public async Task<ContentResult<LessonDetailResponse>> GetLessonAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        var lesson = await dbContext.Lessons
            .AsNoTracking()
            .Where(item => item.Id == lessonId)
            .Select(item => new
            {
                item.Id,
                item.ModuleId,
                item.Title,
                item.Order,
                item.Theory,
                CourseId = item.Module.CourseId,
                IsCoursePublished = item.Module.Course.IsPublished,
                Exercises = item.Exercises
                    .OrderBy(exercise => exercise.Order)
                    .Select(exercise => new
                    {
                        exercise.Id,
                        exercise.Order,
                        exercise.Type,
                        exercise.Prompt,
                        exercise.AnswerKeyJson,
                        Tags = exercise.Tags
                            .Select(tag => tag.TopicTag.Code)
                            .OrderBy(code => code)
                            .ToList(),
                        // Learner-facing response: options never include IsCorrect.
                        Options = exercise.Options
                            .OrderBy(option => option.Order)
                            .Select(option => new
                            {
                                option.Id,
                                option.Text
                            })
                            .ToList()
                    })
                    .ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (lesson is null)
        {
            return ContentResult<LessonDetailResponse>.Failure(
                ContentErrorCodes.LessonNotFound);
        }

        if (!lesson.IsCoursePublished)
        {
            return ContentResult<LessonDetailResponse>.Failure(
                ContentErrorCodes.CourseNotPublished);
        }

        var exercises = lesson.Exercises
            .Select(exercise => new ExerciseResponse(
                exercise.Id,
                exercise.Order,
                ToApiType(exercise.Type),
                exercise.Prompt,
                exercise.Tags,
                exercise.Options
                    .Select(option => new ExerciseOptionResponse(option.Id, option.Text))
                    .ToList(),
                exercise.Type == ExerciseType.Matching
                    ? ParseMatchingPairs(exercise.AnswerKeyJson)
                    : []))
            .ToList();

        return ContentResult<LessonDetailResponse>.Success(
            new LessonDetailResponse(
                lesson.Id,
                lesson.ModuleId,
                lesson.CourseId,
                lesson.Title,
                lesson.Order,
                lesson.Theory,
                exercises.Count,
                exercises));
    }

    private static string ToApiType(ExerciseType type) => type switch
    {
        ExerciseType.Choice => "choice",
        ExerciseType.Translation => "translation",
        ExerciseType.Matching => "matching",
        ExerciseType.FillBlank => "fill_blank",
        ExerciseType.AudioStub => "audio_stub",
        _ => throw new ArgumentOutOfRangeException(
            nameof(type),
            type,
            "Неизвестный тип упражнения.")
    };

    // Matching pairs are exposed in the content order as left/right text only.
    // The dictionary is serialized with insertion order preserved, so the
    // learner receives the authored sequence; shuffling is a client concern.
    private static List<MatchingPairResponse> ParseMatchingPairs(
        string? answerKeyJson)
    {
        if (string.IsNullOrWhiteSpace(answerKeyJson))
        {
            return [];
        }

        using var document = JsonDocument.Parse(answerKeyJson);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        var pairs = new List<MatchingPairResponse>();
        foreach (var property in document.RootElement.EnumerateObject())
        {
            pairs.Add(new MatchingPairResponse(
                property.Name,
                property.Value.GetString() ?? string.Empty));
        }

        return pairs;
    }
}
