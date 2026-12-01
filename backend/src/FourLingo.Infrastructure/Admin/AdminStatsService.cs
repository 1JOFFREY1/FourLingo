using FourLingo.Application.Admin;
using FourLingo.Application.Progress;
using FourLingo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Admin;

/// <summary>
/// Statistics of <c>docs/API_ADMIN.md</c> §9. Everything is computed on request
/// from the stored attempts; there is no cache and no materialized aggregate
/// (§13: caching is out of scope for the MVP). Windows are the user's own local
/// calendar days via <see cref="UserDayClock"/>, never sliding hours.
/// </summary>
public sealed class AdminStatsService(AppDbContext dbContext, TimeProvider timeProvider)
    : IAdminStatsService
{
    public async Task<AdminResult<StatsOverview>> GetOverviewAsync(
        CancellationToken cancellationToken = default)
    {
        // §9.1: totalUsers is every account, Admin included.
        var totalUsers = await dbContext.Users
            .AsNoTracking()
            .CountAsync(cancellationToken);

        // Activity is a started/completed lesson attempt or an answered exercise
        // (§9.1). Chat and SRS rows are deliberately absent from the definition,
        // so only these two tables are read. The per-user maxima answer "is
        // there anything in the window?" without pulling every attempt: if the
        // latest event of a kind lies in the window, an event of that kind does
        // too. Attempts are written with the current instant, so a timestamp
        // after the window (a future-dated row) cannot exist.
        var activity = await dbContext.Database
            .SqlQuery<UserActivityRow>(
                $"""
                SELECT
                    u."Id" AS "UserId",
                    u."TimeZoneId" AS "TimeZoneId",
                    (SELECT a."StartedAtUtc"
                     FROM "LessonAttempts" a
                     WHERE a."UserId" = u."Id"
                     ORDER BY julianday(a."StartedAtUtc") DESC
                     LIMIT 1) AS "LastStartedAtUtc",
                    (SELECT a."CompletedAtUtc"
                     FROM "LessonAttempts" a
                     WHERE a."UserId" = u."Id"
                       AND a."CompletedAtUtc" IS NOT NULL
                     ORDER BY julianday(a."CompletedAtUtc") DESC
                     LIMIT 1) AS "LastCompletedAtUtc",
                    (SELECT ea."AnsweredAtUtc"
                     FROM "ExerciseAttempts" ea
                     INNER JOIN "LessonAttempts" la
                         ON la."Id" = ea."LessonAttemptId"
                     WHERE la."UserId" = u."Id"
                       AND ea."AnsweredAtUtc" IS NOT NULL
                     ORDER BY julianday(ea."AnsweredAtUtc") DESC
                     LIMIT 1) AS "LastAnsweredAtUtc"
                FROM "AspNetUsers" u
                """)
            .ToListAsync(cancellationToken);

        // §9.1: a completion is one LessonAttempt with CompletedAtUtc; a repeat
        // completion is another one, so these are counted one by one. Only the
        // timestamp and the owner's zone are needed.
        var completions = await dbContext.Database
            .SqlQuery<CompletedLessonRow>(
                $"""
                SELECT
                    la."CompletedAtUtc" AS "CompletedAtUtc",
                    u."TimeZoneId" AS "TimeZoneId"
                FROM "LessonAttempts" la
                INNER JOIN "AspNetUsers" u ON u."Id" = la."UserId"
                WHERE la."CompletedAtUtc" IS NOT NULL
                """)
            .ToListAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();

        // Per-user windows cannot be expressed in one SQL statement (each user
        // has its own zone), so the fold happens in memory. The zones repeat, so
        // they are resolved once per id instead of once per row.
        var clocks =
            new Dictionary<string, (TimeZoneInfo Zone, DateOnly Today)>(StringComparer.Ordinal);

        (TimeZoneInfo Zone, DateOnly Today) Clock(string? timeZoneId)
        {
            var key = timeZoneId ?? string.Empty;
            if (!clocks.TryGetValue(key, out var clock))
            {
                var zone = UserDayClock.Resolve(timeZoneId);
                clock = (zone, UserDayClock.LocalDate(now, zone));
                clocks[key] = clock;
            }

            return clock;
        }

        var activeToday = 0;
        var activeLast7Days = 0;
        var activeLast30Days = 0;

        foreach (var row in activity)
        {
            var (zone, today) = Clock(row.TimeZoneId);

            // "Today" is the current local day, "7 days" today + 6 previous,
            // "30 days" today + 29 previous — calendar days, not 168/720 hours.
            if (IsActiveInWindow(row, zone, today, today))
            {
                activeToday++;
            }

            if (IsActiveInWindow(row, zone, today.AddDays(-6), today))
            {
                activeLast7Days++;
            }

            if (IsActiveInWindow(row, zone, today.AddDays(-29), today))
            {
                activeLast30Days++;
            }
        }

        var completedLessonsToday = 0;
        var completedLessonsLast7Days = 0;
        var completedLessonsLast30Days = 0;

        foreach (var row in completions)
        {
            var (zone, today) = Clock(row.TimeZoneId);
            var localDate = UserDayClock.LocalDate(row.CompletedAtUtc, zone);

            if (localDate > today)
            {
                continue;
            }

            if (localDate == today)
            {
                completedLessonsToday++;
            }

            if (localDate >= today.AddDays(-6))
            {
                completedLessonsLast7Days++;
            }

            if (localDate >= today.AddDays(-29))
            {
                completedLessonsLast30Days++;
            }
        }

        return AdminResult<StatsOverview>.Success(
            new StatsOverview(
                totalUsers,
                activeToday,
                activeLast7Days,
                activeLast30Days,
                completedLessonsToday,
                completedLessonsLast7Days,
                completedLessonsLast30Days));
    }

    public async Task<AdminResult<LessonStatsResponse>> GetLessonStatsAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        // startedCount is a plain integer aggregate, so SQLite translates it.
        var startedCounts = await dbContext.LessonAttempts
            .AsNoTracking()
            .GroupBy(attempt => attempt.LessonId)
            .Select(group => new
            {
                LessonId = group.Key,
                StartedCount = group.Count()
            })
            .ToListAsync(cancellationToken);

        // Score and the latest completion are folded in memory: the SQLite
        // provider cannot aggregate or order DateTimeOffset in SQL (the same
        // limitation SrsService and the admin user list work around).
        var completions = await dbContext.LessonAttempts
            .AsNoTracking()
            .Where(attempt => attempt.CompletedAtUtc != null)
            .Select(attempt => new
            {
                attempt.LessonId,
                CompletedAtUtc = attempt.CompletedAtUtc!.Value,
                attempt.Passed,
                attempt.Score
            })
            .ToListAsync(cancellationToken);

        var completionsByLesson = completions
            .GroupBy(completion => completion.LessonId)
            .ToDictionary(
                group => group.Key,
                group => new CompletionAggregate(
                    group.Count(),
                    group.Count(completion => completion.Passed == true),
                    group.Sum(completion => completion.Score ?? 0),
                    group.Max(completion => completion.CompletedAtUtc)));

        var lessonIds = startedCounts.Select(row => row.LessonId).ToList();

        // The join reaches the module and the course; IsPublished is not
        // filtered, because §9.2 includes unpublished content on purpose.
        var lessons = await dbContext.Lessons
            .AsNoTracking()
            .Where(lesson => lessonIds.Contains(lesson.Id))
            .Select(lesson => new
            {
                lesson.Id,
                lesson.Title,
                lesson.ModuleId,
                ModuleTitle = lesson.Module.Title,
                CourseId = lesson.Module.CourseId,
                CourseTitle = lesson.Module.Course.Title,
                lesson.Module.Course.IsPublished
            })
            .ToListAsync(cancellationToken);

        var lessonsById = lessons.ToDictionary(lesson => lesson.Id);

        var items = new List<LessonStatsItem>(startedCounts.Count);

        foreach (var row in startedCounts)
        {
            // startedCount >= 1 is already guaranteed by the grouping.
            if (!lessonsById.TryGetValue(row.LessonId, out var lesson))
            {
                continue;
            }

            var completion = completionsByLesson.GetValueOrDefault(row.LessonId);

            items.Add(new LessonStatsItem(
                lesson.Id,
                lesson.CourseId,
                lesson.ModuleId,
                lesson.Title,
                lesson.CourseTitle,
                lesson.ModuleTitle,
                lesson.IsPublished,
                row.StartedCount,
                completion?.CompletedCount ?? 0,
                completion?.PassedCount ?? 0,
                // §9.2: average over completed attempts, rounded down; null when
                // nothing was completed. Integer division is the floor here.
                completion is { CompletedCount: > 0 }
                    ? completion.ScoreSum / completion.CompletedCount
                    : null,
                completion?.LastCompletedAtUtc));
        }

        var ordered = items
            .OrderByDescending(item => item.CompletedCount)
            .ThenByDescending(item => item.StartedCount)
            .ThenBy(item => item.LessonId)
            .Take(limit)
            .ToList();

        return AdminResult<LessonStatsResponse>.Success(new LessonStatsResponse(ordered));
    }

    public async Task<AdminResult<TopicErrorStatsResponse>> GetTopicErrorsAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        // §9.3: the same rows /progress/topics reads, but over every user and
        // without a publication filter — the answers were already given, so
        // hiding them would hide real mistakes. Only answered exercises count.
        // Flattening happens in memory: SelectMany over the tags navigation
        // needs APPLY, which SQLite does not support.
        var attempts = await dbContext.ExerciseAttempts
            .AsNoTracking()
            .Where(attempt => attempt.IsCorrect != null)
            .Select(attempt => new
            {
                attempt.IsCorrect,
                Topics = attempt.Exercise.Tags
                    .Select(tag => new { tag.TopicTag.Code, tag.TopicTag.Name })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        var answers = attempts.SelectMany(
            attempt => attempt.Topics.Select(topic => new AnsweredTopic(
                attempt.IsCorrect == true,
                topic.Code,
                topic.Name)));

        var items = TopicAccuracyAggregator
            .Aggregate(answers)
            .Select(topic => new TopicErrorStatsItem(
                topic.Code,
                topic.Name,
                topic.AnsweredCount,
                topic.CorrectCount,
                topic.AnsweredCount - topic.CorrectCount,
                topic.AccuracyPercent,
                topic.Weak))
            // §9.3: only topics with at least one wrong answer.
            .Where(item => item.IncorrectCount >= 1)
            .OrderByDescending(item => item.IncorrectCount)
            .ThenBy(item => item.AccuracyPercent)
            .ThenBy(item => item.TagCode, StringComparer.Ordinal)
            .Take(limit)
            .ToList();

        return AdminResult<TopicErrorStatsResponse>.Success(
            new TopicErrorStatsResponse(items));
    }

    private static bool IsActiveInWindow(
        UserActivityRow row,
        TimeZoneInfo zone,
        DateOnly from,
        DateOnly to) =>
        IsWithinWindow(row.LastStartedAtUtc, zone, from, to) ||
        IsWithinWindow(row.LastCompletedAtUtc, zone, from, to) ||
        IsWithinWindow(row.LastAnsweredAtUtc, zone, from, to);

    private static bool IsWithinWindow(
        DateTimeOffset? instant,
        TimeZoneInfo zone,
        DateOnly from,
        DateOnly to)
    {
        if (instant is not { } value)
        {
            return false;
        }

        var localDate = UserDayClock.LocalDate(value, zone);

        return localDate >= from && localDate <= to;
    }

    /// <summary>
    /// Latest event of each kind per user plus the zone that defines the local
    /// windows. An unmapped row type for <c>Database.SqlQuery</c>; timestamps
    /// are materialized by the provider's DateTimeOffset mapping.
    /// </summary>
    private sealed class UserActivityRow
    {
        public Guid UserId { get; set; }

        public string? TimeZoneId { get; set; }

        public DateTimeOffset? LastStartedAtUtc { get; set; }

        public DateTimeOffset? LastCompletedAtUtc { get; set; }

        public DateTimeOffset? LastAnsweredAtUtc { get; set; }
    }

    /// <summary>One completed lesson attempt with its owner's zone.</summary>
    private sealed class CompletedLessonRow
    {
        public DateTimeOffset CompletedAtUtc { get; set; }

        public string? TimeZoneId { get; set; }
    }

    private sealed record CompletionAggregate(
        int CompletedCount,
        int PassedCount,
        int ScoreSum,
        DateTimeOffset LastCompletedAtUtc);
}
