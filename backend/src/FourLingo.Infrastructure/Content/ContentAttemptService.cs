using System.Text.Json;
using FourLingo.Application.Content;
using FourLingo.Domain.Content;
using FourLingo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Content;

public sealed class ContentAttemptService(
    AppDbContext dbContext,
    TimeProvider timeProvider,
    ContentOptions options)
    : IContentAttemptService
{
    public async Task<ContentResult<StartAttemptResponse>> StartAttemptAsync(
        Guid userId,
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        var lesson = await dbContext.Lessons
            .AsNoTracking()
            .Where(item => item.Id == lessonId)
            .Select(item => new
            {
                item.Id,
                IsCoursePublished = item.Module.Course.IsPublished,
                Exercises = item.Exercises
                    .OrderBy(exercise => exercise.Order)
                    .Select(exercise => new { exercise.Id, exercise.Order })
                    .ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (lesson is null)
        {
            return ContentResult<StartAttemptResponse>.Failure(
                ContentErrorCodes.LessonNotFound);
        }

        if (!lesson.IsCoursePublished)
        {
            return ContentResult<StartAttemptResponse>.Failure(
                ContentErrorCodes.CourseNotPublished);
        }

        var startedAt = timeProvider.GetUtcNow();
        var attempt = new LessonAttempt
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            LessonId = lesson.Id,
            StartedAtUtc = startedAt
        };

        // The exercise order is snapshotted into the attempt, so later content
        // edits cannot reorder an attempt that is already in progress.
        foreach (var exercise in lesson.Exercises)
        {
            attempt.ExerciseAttempts.Add(new ExerciseAttempt
            {
                Id = Guid.NewGuid(),
                LessonAttemptId = attempt.Id,
                ExerciseId = exercise.Id,
                Order = exercise.Order
            });
        }

        dbContext.LessonAttempts.Add(attempt);
        await dbContext.SaveChangesAsync(cancellationToken);

        var exerciseIds = attempt.ExerciseAttempts
            .OrderBy(item => item.Order)
            .Select(item => item.ExerciseId)
            .ToList();

        return ContentResult<StartAttemptResponse>.Success(
            new StartAttemptResponse(
                attempt.Id,
                lesson.Id,
                startedAt,
                exerciseIds.Count,
                exerciseIds));
    }

    public async Task<ContentResult<SubmitAnswerResponse>> SubmitAnswerAsync(
        Guid userId,
        Guid attemptId,
        SubmitAnswerRequest request,
        CancellationToken cancellationToken = default)
    {
        // Shape validation happens before any database access.
        if (request.ExerciseId == Guid.Empty)
        {
            return ContentResult<SubmitAnswerResponse>.Failure(
                ContentErrorCodes.ValidationError);
        }

        var payloadError = AnswerGrader.ValidatePayload(request.Answer);
        if (payloadError is not null)
        {
            return ContentResult<SubmitAnswerResponse>.Failure(payloadError);
        }

        var attempt = await FindOwnedAttemptAsync(userId, attemptId, cancellationToken);
        if (attempt is null)
        {
            return ContentResult<SubmitAnswerResponse>.Failure(
                ContentErrorCodes.AttemptNotFound);
        }

        if (attempt.CompletedAtUtc is not null)
        {
            return ContentResult<SubmitAnswerResponse>.Failure(
                ContentErrorCodes.AttemptAlreadyCompleted);
        }

        var exerciseAttempt = attempt.ExerciseAttempts
            .SingleOrDefault(item => item.ExerciseId == request.ExerciseId);

        if (exerciseAttempt is null)
        {
            return ContentResult<SubmitAnswerResponse>.Failure(
                ContentErrorCodes.ExerciseNotFound);
        }

        if (exerciseAttempt.IsCorrect is not null)
        {
            return ContentResult<SubmitAnswerResponse>.Failure(
                ContentErrorCodes.AnswerAlreadySubmitted);
        }

        var exercise = await dbContext.Exercises
            .AsNoTracking()
            .Where(item => item.Id == request.ExerciseId)
            .Select(item => new
            {
                item.Id,
                item.Type,
                item.AnswerKeyJson,
                CorrectOptionIds = item.Options
                    .Where(option => option.IsCorrect)
                    .Select(option => option.Id)
                    .ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (exercise is null)
        {
            return ContentResult<SubmitAnswerResponse>.Failure(
                ContentErrorCodes.ExerciseNotFound);
        }

        if (!AnswerGrader.TryNormalize(request.Answer!, exercise.Type, out var normalized))
        {
            return ContentResult<SubmitAnswerResponse>.Failure(
                ContentErrorCodes.InvalidAnswer);
        }

        var isCorrect = AnswerGrader.IsCorrect(
            exercise.Type,
            normalized,
            exercise.CorrectOptionIds,
            exercise.AnswerKeyJson);

        exerciseAttempt.AnswerJson = SerializeAnswer(normalized);
        exerciseAttempt.IsCorrect = isCorrect;
        exerciseAttempt.AnsweredAtUtc = timeProvider.GetUtcNow();

        await dbContext.SaveChangesAsync(cancellationToken);

        var exerciseCount = attempt.ExerciseAttempts.Count;
        var answeredCount = attempt.ExerciseAttempts.Count(item => item.IsCorrect is not null);

        return ContentResult<SubmitAnswerResponse>.Success(
            new SubmitAnswerResponse(
                exercise.Id,
                isCorrect,
                answeredCount,
                exerciseCount));
    }

    public async Task<ContentResult<CompleteAttemptResponse>> CompleteAttemptAsync(
        Guid userId,
        Guid attemptId,
        CancellationToken cancellationToken = default)
    {
        var attempt = await FindOwnedAttemptAsync(userId, attemptId, cancellationToken);
        if (attempt is null)
        {
            return ContentResult<CompleteAttemptResponse>.Failure(
                ContentErrorCodes.AttemptNotFound);
        }

        // Completion is idempotent by result: a finished attempt is never
        // recomputed, it is reported as a conflict instead.
        if (attempt.CompletedAtUtc is not null)
        {
            return ContentResult<CompleteAttemptResponse>.Failure(
                ContentErrorCodes.AttemptAlreadyCompleted);
        }

        var exerciseAttempts = attempt.ExerciseAttempts
            .OrderBy(item => item.Order)
            .ToList();

        var exerciseCount = exerciseAttempts.Count;
        var correctCount = exerciseAttempts.Count(item => item.IsCorrect == true);
        var (score, passed) = AttemptScoring.Calculate(
            correctCount,
            exerciseCount,
            options.PassingScore);

        var completedAt = timeProvider.GetUtcNow();
        attempt.CompletedAtUtc = completedAt;
        attempt.CorrectCount = correctCount;
        attempt.Score = score;
        attempt.Passed = passed;

        await dbContext.SaveChangesAsync(cancellationToken);

        var results = exerciseAttempts
            .Select(item => new ExerciseResultResponse(
                item.ExerciseId,
                item.IsCorrect == true,
                item.IsCorrect is not null))
            .ToList();

        return ContentResult<CompleteAttemptResponse>.Success(
            new CompleteAttemptResponse(
                attempt.Id,
                attempt.LessonId,
                completedAt,
                correctCount,
                exerciseCount,
                score,
                attempt.Passed.Value,
                results));
    }

    private Task<LessonAttempt?> FindOwnedAttemptAsync(
        Guid userId,
        Guid attemptId,
        CancellationToken cancellationToken) =>
        dbContext.LessonAttempts
            .Include(attempt => attempt.ExerciseAttempts)
            .SingleOrDefaultAsync(
                attempt => attempt.Id == attemptId && attempt.UserId == userId,
                cancellationToken);

    private static string SerializeAnswer(NormalizedAnswer answer)
    {
        if (answer.OptionId is { } optionId)
        {
            return JsonSerializer.Serialize(new { optionId });
        }

        if (answer.Text is { } text)
        {
            return JsonSerializer.Serialize(new { text });
        }

        return JsonSerializer.Serialize(new
        {
            pairs = answer.Pairs.Select(pair => new { left = pair.Left, right = pair.Right })
        });
    }
}
