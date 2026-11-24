using FourLingo.Application.Progress;
using FourLingo.Domain.Progress;
using FourLingo.Infrastructure.Identity;
using FourLingo.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Progress;

/// <summary>
/// Applies the daily goal and the streak aggregate (§5, §6) for the local day of
/// a completed attempt. Called inside the completion transaction, after the new
/// XP event is stored, so "today's XP" already includes it.
/// </summary>
public sealed class StreakService(AppDbContext dbContext) : IStreakService
{
    public async Task<StreakOutcome> ApplyDailyGoalAsync(
        Guid userId,
        DateTimeOffset completedAtUtc,
        string? timeZoneId,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .Where(item => item.Id == userId)
            .SingleOrDefaultAsync(cancellationToken);

        if (user is null)
        {
            // The completion transaction guarantees the user exists; a missing
            // row means the request outlived its account, so nothing to count.
            return default;
        }

        // An explicit value (tests, future API) wins; otherwise the profile.
        var effectiveTimeZoneId = string.IsNullOrWhiteSpace(timeZoneId)
            ? user.TimeZoneId
            : timeZoneId;

        var today = UserDayClock.LocalDate(completedAtUtc, effectiveTimeZoneId);

        // §6: a goal set today applies from the next local window, so the accrual
        // reads the goal through the same single lazy-apply point as the query
        // side. Promotion happens here at most once per call, inside the
        // completion transaction.
        var pending = PendingDailyGoal.Apply(
            user.DailyGoalXp,
            user.PendingDailyGoalXp,
            user.PendingDailyGoalFromLocalDate,
            today);

        var dailyGoalXp = pending.EffectiveTargetXp;

        if (pending.Applied)
        {
            // The goal already moved to the next window: record the promotion
            // together with the streak, so it happens exactly once.
            user.DailyGoalXp = pending.EffectiveTargetXp;
            user.PendingDailyGoalXp = null;
            user.PendingDailyGoalFromLocalDate = null;
        }

        var (startUtc, endUtc) = UserDayClock.LocalDayWindow(today, effectiveTimeZoneId);

        var todayXp = await ReadDayXpAsync(userId, startUtc, endUtc, cancellationToken);

        var goalMetToday = todayXp >= dailyGoalXp;

        var existing = await dbContext.Streaks
            .SingleOrDefaultAsync(streak => streak.UserId == userId, cancellationToken);

        var outcome = StreakCalculator.Transition(
            existing?.LastGoalLocalDate,
            today,
            existing?.CurrentStreak ?? 0,
            existing?.BestStreak ?? 0,
            existing?.FreezeCount ?? 0,
            goalMetToday);

        var streakChanged = false;

        if (existing is null)
        {
            // No counted day yet and the goal is not met: only a pending goal
            // promotion may still need a write.
            if (outcome.LastGoalLocalDate is not null)
            {
                dbContext.Streaks.Add(new Streak
                {
                    UserId = userId,
                    CurrentStreak = outcome.CurrentStreak,
                    BestStreak = outcome.BestStreak,
                    FreezeCount = outcome.FreezeCount,
                    LastGoalLocalDate = outcome.LastGoalLocalDate
                });

                streakChanged = true;
            }
        }
        else
        {
            if (HasChanges(existing, outcome))
            {
                existing.CurrentStreak = outcome.CurrentStreak;
                existing.BestStreak = outcome.BestStreak;
                existing.FreezeCount = outcome.FreezeCount;
                existing.LastGoalLocalDate = outcome.LastGoalLocalDate;

                streakChanged = true;
            }
        }

        if (streakChanged)
        {
            await SaveIgnoringConcurrentCreateAsync(userId, cancellationToken);
        }
        else if (pending.Applied)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return outcome;
    }

    private async Task<int> ReadDayXpAsync(
        Guid userId,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken cancellationToken)
    {
        // SQLite stores DateTimeOffset as text, so EF cannot translate a range
        // comparison on it. julianday() parses the stored ISO-8601 text (offset
        // included), which keeps the comparison chronological even if a value
        // was written with a non-zero offset. The (UserId, CreatedAtUtc) index
        // still narrows the user's rows; the day window is a small remainder.
        var todayXp = await dbContext.Database
            .SqlQueryRaw<int>(
                """
                SELECT COALESCE(SUM("Amount"), 0) AS "Value"
                FROM "XpEvents"
                WHERE "UserId" = {0}
                  AND julianday("CreatedAtUtc") >= julianday({1})
                  AND julianday("CreatedAtUtc") < julianday({2})
                """,
                userId,
                startUtc,
                endUtc)
            .SingleAsync(cancellationToken);

        return todayXp;
    }

    private static bool HasChanges(Streak streak, StreakOutcome outcome) =>
        streak.CurrentStreak != outcome.CurrentStreak ||
        streak.BestStreak != outcome.BestStreak ||
        streak.FreezeCount != outcome.FreezeCount ||
        streak.LastGoalLocalDate != outcome.LastGoalLocalDate;

    /// <summary>
    /// Two parallel first completions can both insert the streak row. The second
    /// insert hits the primary key; the winner already recorded the same local
    /// day, so the loser simply stops instead of failing the transaction.
    /// </summary>
    private async Task SaveIgnoringConcurrentCreateAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var transaction = dbContext.Database.CurrentTransaction;
        var savepoint = transaction is null ? null : $"streak-{Guid.NewGuid():N}";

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
            foreach (var entry in dbContext.ChangeTracker
                         .Entries<Streak>()
                         .Where(entry => entry.Entity.UserId == userId))
            {
                entry.State = EntityState.Detached;
            }

            if (savepoint is not null)
            {
                await transaction!.RollbackToSavepointAsync(savepoint, cancellationToken);
            }
        }

        if (savepoint is not null)
        {
            await transaction!.ReleaseSavepointAsync(savepoint, cancellationToken);
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqliteException sqlite &&
        sqlite.SqliteErrorCode == 19 &&
        sqlite.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase);
}
