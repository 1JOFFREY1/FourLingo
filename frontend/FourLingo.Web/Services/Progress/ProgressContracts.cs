namespace FourLingo.Web.Services.Progress;

// Контракт прогресса и геймификации — docs/API_PROGRESS.md §9. Клиент только отображает значения сервера:
// XP, уровни, стрик и достижения считает бэкенд (§1). Все поля camelCase приходят с сервера.

/// <summary>Сводка дашборда: GET /api/v1/progress/summary (§9.5).</summary>
public sealed record ProgressSummary(
    int TotalXp,
    int Level,
    int NextLevelXp,
    int LevelProgressPercent,
    StreakInfo Streak,
    DailyGoalInfo DailyGoal,
    int LessonsCompletedCount,
    int OverallAccuracyPercent);

/// <summary>Прогресс по курсам + сводка: GET /api/v1/progress (§9.4).</summary>
public sealed record ProgressOverview(
    int TotalXp,
    int Level,
    int NextLevelXp,
    StreakInfo Streak,
    DailyGoalInfo DailyGoal,
    IReadOnlyList<ProgressCourse> Courses);

public sealed record ProgressCourse(
    Guid CourseId,
    string Title,
    int Level,
    int LessonCount,
    int CompletedLessonCount,
    int ProgressPercent);

/// <summary>Серия дней с выполненной дневной целью (§5).</summary>
public sealed record StreakInfo(int Current, int Best, int FreezeCount);

/// <summary>Статус дневной цели в текущем окне дня (§6).</summary>
public sealed record DailyGoalInfo(int TargetXp, int TodayXp, bool GoalMet);

/// <summary>Каталог достижений с флагами выдачи: GET /api/v1/progress/achievements (§9.6).</summary>
public sealed record AchievementCatalogResponse(IReadOnlyList<AchievementItem> Achievements);

public sealed record AchievementItem(
    string Code,
    string Title,
    string Description,
    bool Earned,
    DateTimeOffset? EarnedAt);

/// <summary>Точность по темам: GET /api/v1/progress/topics (§9.7).</summary>
public sealed record TopicsResponse(IReadOnlyList<TopicAccuracy> Topics);

public sealed record TopicAccuracy(
    string Code,
    string Name,
    int AnsweredCount,
    int CorrectCount,
    int AccuracyPercent,
    bool Weak);

/// <summary>Смена дневной цели: PUT /api/v1/progress/daily-goal (§9.8).</summary>
public sealed record SetDailyGoalRequest(int TargetXp);

public sealed record DailyGoalResponse(int TargetXp, int TodayXp, bool GoalMet);
