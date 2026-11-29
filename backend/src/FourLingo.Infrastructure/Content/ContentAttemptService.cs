using System.Text.Json;
using FourLingo.Application.Content;
using FourLingo.Application.Progress;
using FourLingo.Application.Srs;
using FourLingo.Domain.Content;
using FourLingo.Domain.Progress;
using FourLingo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Content;

public sealed class ContentAttemptService(
    AppDbContext dbContext,
    TimeProvider timeProvider,
    ContentOptions options,
    IProgressAccrualService progressAccrual,
    ISrsService srs)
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

        // The early check above is only a fast path: two parallel requests can
        // both pass it. The decision is therefore made by the write itself, as a
        // single conditional UPDATE. A unique index cannot help here, because
        // both requests update the same row; only "was the row still unanswered
        // when we wrote it" can tell the winner from the loser.
        // The attempt flag is part of the condition as well, so an answer never
        // lands in an attempt that was completed in the meantime.
        var answeredAt = timeProvider.GetUtcNow();
        var answerJson = SerializeAnswer(normalized);

        var updatedRows = await dbContext.ExerciseAttempts
            .Where(item =>
                item.Id == exerciseAttempt.Id &&
                item.IsCorrect == null &&
                !dbContext.LessonAttempts.Any(lessonAttempt =>
                    lessonAttempt.Id == attemptId &&
                    lessonAttempt.CompletedAtUtc != null))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.AnswerJson, answerJson)
                    .SetProperty(item => item.IsCorrect, isCorrect)
                    .SetProperty(item => item.AnsweredAtUtc, answeredAt),
                cancellationToken);

        if (updatedRows == 0)
        {
            // Re-read only the flag needed to pick the right conflict code.
            var attemptCompleted = await dbContext.LessonAttempts
                .AsNoTracking()
                .Where(item => item.Id == attemptId)
                .Select(item => item.CompletedAtUtc != null)
                .SingleAsync(cancellationToken);

            return ContentResult<SubmitAnswerResponse>.Failure(
                attemptCompleted
                    ? ContentErrorCodes.AttemptAlreadyCompleted
                    : ContentErrorCodes.AnswerAlreadySubmitted);
        }

        var exerciseCount = attempt.ExerciseAttempts.Count;
        // ExecuteUpdate bypasses the change tracker, so the answer written above
        // is not reflected in the loaded graph and is counted explicitly.
        var answeredCount = attempt.ExerciseAttempts.Count(item => item.IsCorrect is not null) + 1;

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
        var attempt = await FindOwnedAttemptWithContentAsync(
            userId,
            attemptId,
            cancellationToken);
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

        // §3.1: XP is accrued in the same transaction as the completion. The
        // conditional UPDATE below is executed immediately, so without a
        // transaction a failed accrual could not roll "the attempt is finished"
        // back, leaving a completed attempt without XP.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            cancellationToken);

        // §3.3: a repeat of an already passed lesson pays half. Resolved before
        // the write, so XpEarned and the XP event use the same value: this one
        // xp number is passed to the accrual service below and is not
        // recomputed there.
        // Known race: two parallel first attempts of the same lesson both see
        // "no repeat" and both pay in full. The unique index only protects the
        // same SourceId, so this is accepted on purpose.
        var isRepeat = await dbContext.LessonAttempts
            .AsNoTracking()
            .AnyAsync(
                item =>
                    item.UserId == userId &&
                    item.LessonId == attempt.LessonId &&
                    item.Id != attemptId &&
                    item.CompletedAtUtc != null &&
                    item.Passed == true,
                cancellationToken);

        var xp = XpCalculator.Calculate(
            exerciseCount,
            correctCount,
            score,
            passed,
            isRepeat);

        // The early check above is only a fast path (see SubmitAnswerAsync):
        // the conditional UPDATE below is what actually guarantees that exactly
        // one of two parallel completions wins.
        var updatedRows = await dbContext.LessonAttempts
            .Where(item =>
                item.Id == attemptId &&
                item.UserId == userId &&
                item.CompletedAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.CompletedAtUtc, completedAt)
                    .SetProperty(item => item.CorrectCount, correctCount)
                    .SetProperty(item => item.Score, score)
                    .SetProperty(item => item.Passed, passed)
                    .SetProperty(item => item.XpEarned, xp),
                cancellationToken);

        if (updatedRows == 0)
        {
            await transaction.RollbackAsync(cancellationToken);

            return ContentResult<CompleteAttemptResponse>.Failure(
                ContentErrorCodes.AttemptAlreadyCompleted);
        }

        var accrual = await progressAccrual.AccrueForCompletedAttemptAsync(
            new ProgressAccrualRequest(
                userId,
                attemptId,
                attempt.LessonId,
                exerciseCount,
                correctCount,
                score,
                passed,
                completedAt,
                // Null means "resolve from the profile": the streak service is
                // the single place that reads AppUser.TimeZoneId.
                TimeZoneId: null,
                isRepeat,
                xp),
            cancellationToken);

        // §3.4: XpEarned is a denormalized copy of the attempt's events. XP is
        // computed once and passed into the accrual, so a mismatch here can only
        // mean a unique-index collision: an event already existed for this
        // attempt and the accrual awarded 0. Realign the copy with the stored
        // amount instead of claiming XP that no event backs.
        if (accrual.XpAwarded != xp)
        {
            var storedAmount = await dbContext.XpEvents
                .AsNoTracking()
                .Where(item =>
                    item.UserId == userId &&
                    item.Source == XpEvent.LessonAttemptSource &&
                    item.SourceId == attemptId)
                .Select(item => (int?)item.Amount)
                .SingleOrDefaultAsync(cancellationToken) ?? 0;

            await dbContext.LessonAttempts
                .Where(item => item.Id == attemptId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        item => item.XpEarned,
                        storedAmount),
                    cancellationToken);
        }

        // §4.1: cards are created in the same transaction as XP, from the
        // exercises that were actually answered. Unanswered exercises produce
        // no card, so partial answers cannot farm the queue.
        var answeredExercises = exerciseAttempts
            .Where(item => item.IsCorrect is not null)
            .Select(item => new SrsExerciseContent(
                item.ExerciseId,
                item.Exercise.Prompt,
                item.IsCorrect == true,
                item.Exercise.AnswerKeyJson,
                item.Exercise.Options
                    .Select(option => new SrsOptionContent(option.Text, option.IsCorrect))
                    .ToList(),
                item.Exercise.Tags
                    .Select(tag => new SrsTagContent(tag.TopicTag.Code, tag.TopicTag.Name))
                    .ToList()))
            .ToList();

        await srs.CreateForCompletedAttemptAsync(
            userId,
            attemptId,
            answeredExercises,
            completedAt,
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);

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
                passed,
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

    /// <summary>
    /// Completion additionally needs the prompt, the options, the answer key and
    /// the tags of every exercise to build SRS cards (§4.1). The answer path
    /// keeps the lighter <see cref="FindOwnedAttemptAsync"/>.
    /// </summary>
    private Task<LessonAttempt?> FindOwnedAttemptWithContentAsync(
        Guid userId,
        Guid attemptId,
        CancellationToken cancellationToken) =>
        dbContext.LessonAttempts
            .Include(attempt => attempt.ExerciseAttempts)
                .ThenInclude(exerciseAttempt => exerciseAttempt.Exercise)
                    .ThenInclude(exercise => exercise.Options)
            .Include(attempt => attempt.ExerciseAttempts)
                .ThenInclude(exerciseAttempt => exerciseAttempt.Exercise)
                    .ThenInclude(exercise => exercise.Tags)
                        .ThenInclude(tag => tag.TopicTag)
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
