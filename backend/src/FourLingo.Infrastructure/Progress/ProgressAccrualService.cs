using FourLingo.Application.Progress;
using FourLingo.Domain.Progress;
using FourLingo.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Progress;

/// <summary>
/// Accrues XP, streak and achievements for a completed attempt. The content
/// layer calls it inside the completion transaction, so a failure here rolls the
/// completion back as well.
/// </summary>
public sealed class ProgressAccrualService(
    AppDbContext dbContext,
    IStreakService streakService)
    : IProgressAccrualService
{
    public async Task<ProgressAccrualResult> AccrueForCompletedAttemptAsync(
        ProgressAccrualRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // XP arrives precomputed from the content layer, which is the single
        // authority: the denormalized LessonAttempt.XpEarned and the XP event
        // are written from the same number and can never disagree. The accrual
        // service must not recompute it from the raw fields.
        // The attempt is already completed at this point (the caller committed
        // the completion UPDATE first), so every aggregate below is read before
        // the new XP event exists and the current attempt is folded in by hand.
        var snapshotSource = await ReadSnapshotSourceAsync(request, cancellationToken);

        // A zero-amount event is stored as well: it is the idempotency marker of
        // the attempt, so XpEarned always mirrors the sum of its events.
        var inserted = await TryInsertXpEventAsync(
            request,
            request.XpAmount,
            cancellationToken);
        var xpAwarded = inserted ? request.XpAmount : 0;

        if (!inserted)
        {
            // An event for this attempt already exists: the accrual happened in
            // an earlier request, so the streak and achievements were applied
            // then. The completion itself stays valid — the collision is not an
            // API error (§3.4).
            return new ProgressAccrualResult(0, []);
        }

        var streak = await streakService.ApplyDailyGoalAsync(
            request.UserId,
            request.CompletedAtUtc,
            request.TimeZoneId,
            cancellationToken);

        var snapshot = snapshotSource.ToSnapshot(
            request.Passed,
            request.Score == 100,
            request.LessonId,
            streak.CurrentStreak,
            xpAwarded);

        var alreadyEarned = await dbContext.UserAchievements
            .AsNoTracking()
            .Where(item => item.UserId == request.UserId)
            .Select(item => item.Code)
            .ToListAsync(cancellationToken);

        var earned = AchievementEvaluator.Earned(alreadyEarned, snapshot);
        var granted = await GrantAsync(request, earned, cancellationToken);

        return new ProgressAccrualResult(xpAwarded, granted);
    }

    private async Task<SnapshotSource> ReadSnapshotSourceAsync(
        ProgressAccrualRequest request,
        CancellationToken cancellationToken)
    {
        // Everything except the current attempt: that attempt is folded in by
        // ToSnapshot, because the completion UPDATE bypasses the change tracker
        // and is therefore invisible to these queries.
        var otherCompleted = dbContext.LessonAttempts
            .AsNoTracking()
            .Where(attempt =>
                attempt.UserId == request.UserId &&
                attempt.Id != request.AttemptId &&
                attempt.CompletedAtUtc != null);

        var passedLessonIds = await otherCompleted
            .Where(attempt => attempt.Passed == true)
            .Select(attempt => attempt.LessonId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var hasAnyPassedLesson = await otherCompleted
            .AnyAsync(attempt => attempt.Passed == true, cancellationToken);
        var hasPerfectLesson = await otherCompleted
            .AnyAsync(attempt => attempt.Score == 100, cancellationToken);

        var correctAnswersCount = await dbContext.ExerciseAttempts
            .AsNoTracking()
            .CountAsync(
                attempt =>
                    attempt.LessonAttempt.UserId == request.UserId &&
                    attempt.IsCorrect == true,
                cancellationToken);

        var totalXpBefore = await dbContext.XpEvents
            .AsNoTracking()
            .Where(xpEvent => xpEvent.UserId == request.UserId)
            .SumAsync(xpEvent => (int?)xpEvent.Amount, cancellationToken) ?? 0;

        return new SnapshotSource(
            hasAnyPassedLesson,
            hasPerfectLesson,
            passedLessonIds,
            correctAnswersCount,
            totalXpBefore,
            request.LessonId);
    }

    /// <summary>
    /// Inserts the event, treating a unique-index hit as "already accrued".
    /// A savepoint isolates the failed insert, so the surrounding completion
    /// transaction stays usable and the attempt stays completed.
    /// </summary>
    private async Task<bool> TryInsertXpEventAsync(
        ProgressAccrualRequest request,
        int xp,
        CancellationToken cancellationToken)
    {
        var xpEvent = new XpEvent
        {
            Id = Guid.NewGuid(),
            UserId = request.UserId,
            Source = XpEvent.LessonAttemptSource,
            SourceId = request.AttemptId,
            Amount = xp,
            CreatedAtUtc = request.CompletedAtUtc
        };

        dbContext.XpEvents.Add(xpEvent);

        return await TrySaveIgnoringDuplicateAsync(xpEvent, cancellationToken);
    }

    private async Task<IReadOnlyList<string>> GrantAsync(
        ProgressAccrualRequest request,
        IReadOnlyList<string> earned,
        CancellationToken cancellationToken)
    {
        var granted = new List<string>(earned.Count);

        foreach (var code in earned)
        {
            var achievement = new UserAchievement
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                Code = code,
                EarnedAtUtc = request.CompletedAtUtc
            };

            dbContext.UserAchievements.Add(achievement);

            // A concurrent request may have granted the same code first; the
            // unique (UserId, Code) index is the final arbiter, and the loser
            // simply reports one code less.
            if (await TrySaveIgnoringDuplicateAsync(achievement, cancellationToken))
            {
                granted.Add(code);
            }
        }

        return granted;
    }

    /// <summary>
    /// Saves the tracked entry and returns <c>false</c> if the database rejects
    /// it with a UNIQUE constraint violation. Other update failures propagate:
    /// only the documented idempotency conflict is swallowed.
    /// </summary>
    private async Task<bool> TrySaveIgnoringDuplicateAsync(
        object entry,
        CancellationToken cancellationToken)
    {
        var transaction = dbContext.Database.CurrentTransaction;
        var savepoint = transaction is null ? null : $"accrual-{Guid.NewGuid():N}";

        if (savepoint is not null)
        {
            await transaction!.CreateSavepointAsync(savepoint, cancellationToken);
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            dbContext.Entry(entry).State = EntityState.Detached;

            if (savepoint is not null)
            {
                await transaction!.RollbackToSavepointAsync(savepoint, cancellationToken);
            }

            return false;
        }

        if (savepoint is not null)
        {
            await transaction!.ReleaseSavepointAsync(savepoint, cancellationToken);
        }

        return true;
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqliteException sqlite &&
        sqlite.SqliteErrorCode == 19 &&
        (sqlite.SqliteExtendedErrorCode == 2067 ||
         sqlite.Message.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase));

    /// <summary>Aggregates read before the new event, plus the current attempt.</summary>
    private sealed record SnapshotSource(
        bool HasAnyPassedLesson,
        bool HasPerfectLesson,
        IReadOnlyCollection<Guid> PassedLessonIds,
        int CorrectAnswersCount,
        int TotalXpBefore,
        Guid CurrentLessonId)
    {
        /// <summary>
        /// Folds the current attempt into the aggregates that deliberately exclude
        /// it, and clamps the total: the snapshot type is <c>int</c> based.
        /// <para>
        /// What is and is not folded in — this differs per aggregate:
        /// <list type="bullet">
        /// <item><c>HasAnyPassedLesson</c>, <c>HasPerfectLesson</c> and
        /// <c>PassedLessonIds</c> come from queries with an explicit
        /// <c>Id != request.AttemptId</c> filter, so the current attempt is absent
        /// and is added here.</item>
        /// <item><c>CorrectAnswersCount</c> is a plain count of all the user's
        /// answered exercises with no attempt filter. The answers were written by
        /// earlier answer requests, so <b>this attempt's answers are already
        /// included</b>. Do not add them again.</item>
        /// <item><c>TotalXpBefore</c> is read before the new XP event is inserted,
        /// so <c>xpAwarded</c> is added.</item>
        /// </list>
        /// </para>
        /// </summary>
        public AchievementEvaluator.AchievementSnapshot ToSnapshot(
            bool currentPassed,
            bool currentPerfect,
            Guid currentLessonId,
            int currentStreak,
            int xpAwarded)
        {
            var passedLessons = new HashSet<Guid>(PassedLessonIds);
            if (currentPassed)
            {
                passedLessons.Add(currentLessonId);
            }

            var totalXp = (int)Math.Min((long)TotalXpBefore + xpAwarded, int.MaxValue);

            return new AchievementEvaluator.AchievementSnapshot(
                HasAnyPassedLesson || currentPassed,
                HasPerfectLesson || currentPerfect,
                passedLessons.Count,
                CorrectAnswersCount,
                currentStreak,
                totalXp);
        }
    }
}
