namespace FourLingo.Application.Admin;

/// <summary>
/// <c>GET /admin/stats/overview</c> response (<c>docs/API_ADMIN.md</c> §9.1).
/// Every window is the user's own local calendar days, not a sliding number of
/// hours; <c>active*</c> counts users with a started/completed lesson attempt or
/// an answered exercise in that window, <c>completedLessons*</c> counts completed
/// attempts one by one (a repeat completion counts again).
/// </summary>
public sealed record StatsOverview(
    int TotalUsers,
    int ActiveToday,
    int ActiveLast7Days,
    int ActiveLast30Days,
    int CompletedLessonsToday,
    int CompletedLessonsLast7Days,
    int CompletedLessonsLast30Days);

/// <summary>One row of <c>GET /admin/stats/lessons</c> (§9.2).</summary>
public sealed record LessonStatsItem(
    Guid LessonId,
    Guid CourseId,
    Guid ModuleId,
    string Title,
    string CourseTitle,
    string ModuleTitle,
    bool CourseIsPublished,
    int StartedCount,
    int CompletedCount,
    int PassedCount,
    int? AverageScore,
    DateTimeOffset? LastCompletedAtUtc);

/// <summary>
/// <c>GET /admin/stats/lessons</c> response (§9.2). Unpublished content is
/// included on purpose: the attempts already happened, and hiding them would
/// distort the history; <c>CourseIsPublished</c> lets the UI mark such rows.
/// </summary>
public sealed record LessonStatsResponse(IReadOnlyList<LessonStatsItem> Items);

/// <summary>One row of <c>GET /admin/stats/errors</c> (§9.3).</summary>
public sealed record TopicErrorStatsItem(
    string TagCode,
    string TagName,
    int AnsweredCount,
    int CorrectCount,
    int IncorrectCount,
    int AccuracyPercent,
    bool Weak);

/// <summary>
/// <c>GET /admin/stats/errors</c> response (§9.3): the learner
/// <c>/progress/topics</c> aggregation over all users, restricted to topics that
/// actually have at least one wrong answer.
/// </summary>
public sealed record TopicErrorStatsResponse(IReadOnlyList<TopicErrorStatsItem> Items);

/// <summary>
/// Query string of the two limited statistics endpoints (§9.2, §9.3). A
/// separate type so the shared <c>ValidationFilter</c> turns an out-of-range
/// value into the contract's <c>400 validation_error</c> before the service
/// runs, exactly like <see cref="AdminUsersQuery"/> does for pagination.
/// </summary>
public sealed class AdminStatsQuery
{
    public int? Limit { get; set; }
}
