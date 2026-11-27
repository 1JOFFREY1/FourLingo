using FourLingo.Application.Content;
using FourLingo.Application.Progress;
using FourLingo.Infrastructure.Identity;
using FourLingo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Progress;

/// <summary>
/// Read side of the progress API (§9). Everything is computed on request from
/// the stored attempts and events; nothing here accrues XP. Aggregates are read
/// with the user id from the token, so a foreign learner's data is never
/// addressable.
/// </summary>
public sealed class ProgressQueryService(AppDbContext dbContext, TimeProvider timeProvider)
    : IProgressQueryService
{
    public async Task<ProgressOverview> GetOverviewAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await LoadUserAsync(userId, cancellationToken);
        var today = CurrentLocalDate(user.TimeZoneId);
        var goal = await ResolveDailyGoalAsync(user, today, cancellationToken);

        var courses = await dbContext.Courses
            .AsNoTracking()
            .Where(course => course.IsPublished)
            .OrderBy(course => course.Title)
            .ThenBy(course => course.Id)
            .Select(course => new
            {
                course.Id,
                course.Title,
                course.Level,
                LessonCount = course.Modules
                    .SelectMany(module => module.Lessons)
                    .Count(),
                CompletedLessonCount = course.Modules
                    .SelectMany(module => module.Lessons)
                    .Count(lesson => lesson.Attempts.Any(attempt =>
                        attempt.UserId == userId && attempt.CompletedAtUtc != null))
            })
            .ToListAsync(cancellationToken);

        IReadOnlyList<ProgressCourse> progressCourses = courses
            .Select(course => new ProgressCourse(
                course.Id,
                course.Title,
                course.Level,
                course.LessonCount,
                course.CompletedLessonCount,
                // Same formula as the catalogue, not a copy of it.
                ProgressCalculator.Percent(
                    course.CompletedLessonCount,
                    course.LessonCount)))
            .ToList();

        var totalXp = await ReadTotalXpAsync(userId, cancellationToken);
        var level = LevelCalculator.LevelFor(totalXp);
        var streak = await ReadStreakAsync(userId, today, cancellationToken);

        return new ProgressOverview(
            totalXp,
            level,
            LevelCalculator.NextLevelXp(totalXp),
            streak,
            goal,
            progressCourses);
    }

    public async Task<ProgressSummary> GetSummaryAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await LoadUserAsync(userId, cancellationToken);
        var today = CurrentLocalDate(user.TimeZoneId);
        var goal = await ResolveDailyGoalAsync(user, today, cancellationToken);

        var totalXp = await ReadTotalXpAsync(userId, cancellationToken);
        var streak = await ReadStreakAsync(userId, today, cancellationToken);

        // Distinct lessons with at least one completed attempt: the same
        // definition the catalogue uses per course, summed up.
        var lessonsCompletedCount = await dbContext.LessonAttempts
            .AsNoTracking()
            .Where(attempt =>
                attempt.UserId == userId &&
                attempt.CompletedAtUtc != null)
            .Select(attempt => attempt.LessonId)
            .Distinct()
            .CountAsync(cancellationToken);

        var answeredCount = await dbContext.ExerciseAttempts
            .AsNoTracking()
            .CountAsync(
                attempt =>
                    attempt.LessonAttempt.UserId == userId &&
                    attempt.IsCorrect != null,
                cancellationToken);

        var correctCount = await dbContext.ExerciseAttempts
            .AsNoTracking()
            .CountAsync(
                attempt =>
                    attempt.LessonAttempt.UserId == userId &&
                    attempt.IsCorrect == true,
                cancellationToken);

        return new ProgressSummary(
            totalXp,
            LevelCalculator.LevelFor(totalXp),
            LevelCalculator.NextLevelXp(totalXp),
            LevelCalculator.LevelProgressPercent(totalXp),
            streak,
            goal,
            lessonsCompletedCount,
            ProgressCalculator.Percent(correctCount, answeredCount));
    }

    public async Task<AchievementCatalogResponse> GetAchievementsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var earned = await dbContext.UserAchievements
            .AsNoTracking()
            .Where(item => item.UserId == userId)
            .Select(item => new { item.Code, item.EarnedAtUtc })
            .ToDictionaryAsync(
                item => item.Code,
                item => item.EarnedAtUtc,
                StringComparer.Ordinal,
                cancellationToken);

        // The whole catalogue in its stable order, earned or not: the client
        // renders locked entries as well (§9.6).
        IReadOnlyList<AchievementItem> achievements = AchievementCatalog.All
            .Select(definition => new AchievementItem(
                definition.Code,
                definition.Title,
                definition.Description,
                earned.ContainsKey(definition.Code),
                earned.TryGetValue(definition.Code, out var earnedAt) ? earnedAt : null))
            .ToList();

        return new AchievementCatalogResponse(achievements);
    }

    public async Task<TopicsResponse> GetTopicsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        // Only answered exercises count: an unanswered one says nothing about
        // the learner's knowledge (§8). The attempt carries the exercise, and
        // the exercise carries its topics, so one query gives answer + tags.
        var attempts = await dbContext.ExerciseAttempts
            .AsNoTracking()
            .Where(attempt =>
                attempt.LessonAttempt.UserId == userId &&
                attempt.IsCorrect != null)
            .Select(attempt => new
            {
                attempt.IsCorrect,
                Topics = attempt.Exercise.Tags
                    .Select(tag => new { tag.TopicTag.Code, tag.TopicTag.Name })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        // An exercise may be attempted several times and several exercises may
        // share a topic, so each answer is added to every topic it belongs to.
        var answersByTopic = new Dictionary<(string Code, string Name), List<bool>>();
        foreach (var attempt in attempts)
        {
            foreach (var topic in attempt.Topics)
            {
                var key = (topic.Code, topic.Name);
                if (!answersByTopic.TryGetValue(key, out var answers))
                {
                    answers = [];
                    answersByTopic[key] = answers;
                }

                answers.Add(attempt.IsCorrect == true);
            }
        }

        IReadOnlyList<TopicAccuracy> topics = answersByTopic
            .Select(entry =>
            {
                var correctCount = entry.Value.Count(isCorrect => isCorrect);
                var answeredCount = entry.Value.Count;
                var accuracyPercent = ProgressCalculator.Percent(correctCount, answeredCount);

                return new TopicAccuracy(
                    entry.Key.Code,
                    entry.Key.Name,
                    answeredCount,
                    correctCount,
                    accuracyPercent,
                    // §8: the shared rule, not a copy of it — recommendations
                    // read the same flag and must never disagree.
                    TopicWeaknessRules.IsWeak(answeredCount, accuracyPercent));
            })
            // Weak first (§9.7), code as a deterministic tie-breaker.
            .OrderBy(topic => topic.AccuracyPercent)
            .ThenBy(topic => topic.Code, StringComparer.Ordinal)
            .ToList();

        return new TopicsResponse(topics);
    }

    public async Task<DailyGoalInfo> SetDailyGoalAsync(
        Guid userId,
        int targetXp,
        CancellationToken cancellationToken = default)
    {
        if (!DailyGoalRules.IsValidTarget(targetXp))
        {
            throw new ArgumentOutOfRangeException(
                nameof(targetXp),
                targetXp,
                "The daily goal must be between 10 and 500.");
        }

        var user = await dbContext.Users
            .SingleAsync(item => item.Id == userId, cancellationToken);

        var today = CurrentLocalDate(user.TimeZoneId);

        // §9.8: goalMet answers for the day that is already in progress, so it
        // uses the goal in force now — not the goal being set. The current day
        // and the streak stay untouched by a goal change.
        var effective = PendingDailyGoal.Apply(
            user.DailyGoalXp,
            user.PendingDailyGoalXp,
            user.PendingDailyGoalFromLocalDate,
            today);

        if (effective.Applied)
        {
            // A pending goal whose day already arrived is promoted first, so the
            // new request below is stored on top of a consistent state.
            user.DailyGoalXp = effective.EffectiveTargetXp;
        }

        // §6: the new goal applies from the next local window. Until then the
        // current day keeps the effective target, so the request is stored, not
        // applied.
        user.PendingDailyGoalXp = targetXp;
        user.PendingDailyGoalFromLocalDate = DailyGoalRules.NextLocalDate(today);

        await dbContext.SaveChangesAsync(cancellationToken);

        var todayXp = await ReadDayXpAsync(userId, today, user.TimeZoneId, cancellationToken);

        // targetXp is the new goal; goalMet is the state of today's window.
        return new DailyGoalInfo(
            targetXp,
            todayXp,
            todayXp >= effective.EffectiveTargetXp);
    }

    private async Task<UserSnapshot> LoadUserAsync(
        Guid userId,
        CancellationToken cancellationToken) =>
        await dbContext.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => new UserSnapshot(
                user.Id,
                user.DailyGoalXp,
                user.PendingDailyGoalXp,
                user.PendingDailyGoalFromLocalDate,
                user.TimeZoneId))
            .SingleAsync(cancellationToken);

    private DateOnly CurrentLocalDate(string? timeZoneId) =>
        UserDayClock.LocalDate(timeProvider.GetUtcNow(), timeZoneId);

    /// <summary>
    /// Goal in force today, promoting a pending one first (§6). The promotion is
    /// written on read, so the next request does not have to compute it again.
    /// </summary>
    private async Task<DailyGoalInfo> ResolveDailyGoalAsync(
        UserSnapshot user,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var pending = PendingDailyGoal.Apply(
            user.DailyGoalXp,
            user.PendingDailyGoalXp,
            user.PendingDailyGoalFromLocalDate,
            today);

        if (pending.Applied)
        {
            // Tracked update: the row is read without tracking above, so the
            // promotion is a narrow conditional UPDATE instead of a full save.
            await dbContext.Users
                .Where(item => item.Id == user.UserId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(item => item.DailyGoalXp, pending.EffectiveTargetXp)
                        .SetProperty(item => item.PendingDailyGoalXp, (int?)null)
                        .SetProperty(item => item.PendingDailyGoalFromLocalDate, (DateOnly?)null),
                    cancellationToken);
        }

        var todayXp = await ReadDayXpAsync(
            user.UserId,
            today,
            user.TimeZoneId,
            cancellationToken);

        return new DailyGoalInfo(
            pending.EffectiveTargetXp,
            todayXp,
            todayXp >= pending.EffectiveTargetXp);
    }

    private async Task<int> ReadTotalXpAsync(
        Guid userId,
        CancellationToken cancellationToken) =>
        await dbContext.XpEvents
            .AsNoTracking()
            .Where(xpEvent => xpEvent.UserId == userId)
            .SumAsync(xpEvent => (int?)xpEvent.Amount, cancellationToken) ?? 0;

    private Task<int> ReadDayXpAsync(
        Guid userId,
        DateOnly today,
        string? timeZoneId,
        CancellationToken cancellationToken)
    {
        var (startUtc, endUtc) = UserDayClock.LocalDayWindow(today, timeZoneId);

        return ReadDayXpInWindowAsync(userId, startUtc, endUtc, cancellationToken);
    }

    private async Task<int> ReadDayXpInWindowAsync(
        Guid userId,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken cancellationToken)
    {
        // SQLite stores DateTimeOffset as text, so EF cannot translate a range
        // comparison on it; julianday() compares the parsed instants instead.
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

    /// <summary>
    /// Streak block for the response, with the lazy decay of §5.3 applied and
    /// persisted: a lapsed series must not read as "7 days" on the dashboard.
    /// </summary>
    private async Task<StreakInfo> ReadStreakAsync(
        Guid userId,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var streak = await dbContext.Streaks
            .SingleOrDefaultAsync(item => item.UserId == userId, cancellationToken);

        if (streak is null)
        {
            return new StreakInfo(0, 0, 0);
        }

        var decayed = StreakCalculator.DecayIfLapsed(
            streak.LastGoalLocalDate,
            today,
            streak.CurrentStreak,
            streak.BestStreak,
            streak.FreezeCount);

        if (decayed.CurrentStreak != streak.CurrentStreak)
        {
            // Write the reset once, so every later read agrees without
            // recomputing the decay.
            streak.CurrentStreak = decayed.CurrentStreak;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return new StreakInfo(
            decayed.CurrentStreak,
            decayed.BestStreak,
            decayed.FreezeCount);
    }

    /// <summary>Profile fields needed by the read side.</summary>
    private sealed record UserSnapshot(
        Guid UserId,
        int DailyGoalXp,
        int? PendingDailyGoalXp,
        DateOnly? PendingDailyGoalFromLocalDate,
        string? TimeZoneId);
}
