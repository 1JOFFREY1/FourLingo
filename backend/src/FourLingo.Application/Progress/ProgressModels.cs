namespace FourLingo.Application.Progress;

/// <summary>Streak block shared by the overview and the summary (§9.4, §9.5).</summary>
public sealed record StreakInfo(int Current, int Best, int FreezeCount);

/// <summary>Daily goal block: the target, the XP already collected today, and the result.</summary>
public sealed record DailyGoalInfo(int TargetXp, int TodayXp, bool GoalMet);

/// <summary>One course of the overview (§9.4).</summary>
public sealed record ProgressCourse(
    Guid CourseId,
    string Title,
    int Level,
    int LessonCount,
    int CompletedLessonCount,
    int ProgressPercent);

/// <summary><c>GET /api/v1/progress</c> response (§9.4).</summary>
public sealed record ProgressOverview(
    int TotalXp,
    int Level,
    int NextLevelXp,
    StreakInfo Streak,
    DailyGoalInfo DailyGoal,
    IReadOnlyList<ProgressCourse> Courses);

/// <summary><c>GET /api/v1/progress/summary</c> response (§9.5).</summary>
public sealed record ProgressSummary(
    int TotalXp,
    int Level,
    int NextLevelXp,
    int LevelProgressPercent,
    StreakInfo Streak,
    DailyGoalInfo DailyGoal,
    int LessonsCompletedCount,
    int OverallAccuracyPercent);

/// <summary>One catalogue entry with the grant flag (§9.6).</summary>
public sealed record AchievementItem(
    string Code,
    string Title,
    string Description,
    bool Earned,
    DateTimeOffset? EarnedAt);

/// <summary><c>GET /api/v1/progress/achievements</c> response (§9.6).</summary>
public sealed record AchievementCatalogResponse(IReadOnlyList<AchievementItem> Achievements);

/// <summary>Accuracy of one topic (§9.7).</summary>
public sealed record TopicAccuracy(
    string Code,
    string Name,
    int AnsweredCount,
    int CorrectCount,
    int AccuracyPercent,
    bool Weak);

/// <summary><c>GET /api/v1/progress/topics</c> response (§9.7).</summary>
public sealed record TopicsResponse(IReadOnlyList<TopicAccuracy> Topics);

/// <summary><c>PUT /api/v1/progress/daily-goal</c> request (§9.8).</summary>
public sealed record SetDailyGoalRequest(int TargetXp);
