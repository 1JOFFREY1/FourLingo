namespace FourLingo.Application.Progress;

/// <summary>
/// Decides which achievements a user has just earned, from the aggregates known
/// at the moment of the event. No database access: the caller loads the
/// snapshot, persists the grants and relies on the unique
/// <c>(UserId, Code)</c> index for the final guarantee.
/// </summary>
public static class AchievementEvaluator
{
    /// <param name="hasAnyPassedLesson">At least one completed attempt with <c>Passed = true</c>.</param>
    /// <param name="hasPerfectLesson">At least one completed attempt with <c>Score = 100</c>.</param>
    /// <param name="distinctPassedLessonsCount">Lessons with at least one passed attempt.</param>
    /// <param name="correctAnswersCount">Answered exercises with <c>IsCorrect = true</c>.</param>
    /// <param name="currentStreak">Current streak in days.</param>
    /// <param name="totalXp">Sum of all XP events.</param>
    public readonly record struct AchievementSnapshot(
        bool HasAnyPassedLesson,
        bool HasPerfectLesson,
        int DistinctPassedLessonsCount,
        int CorrectAnswersCount,
        int CurrentStreak,
        int TotalXp);

    /// <summary>
    /// Returns the codes that are satisfied by <paramref name="snapshot"/> and
    /// were not granted yet, in catalogue order.
    /// </summary>
    public static IReadOnlyList<string> Earned(
        IEnumerable<string> alreadyEarned,
        AchievementSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(alreadyEarned);

        // A set, so the result does not depend on the order or on repeats in
        // the input, and the caller's collection is never touched.
        var granted = new HashSet<string>(alreadyEarned, StringComparer.Ordinal);
        var earned = new List<string>();

        foreach (var achievement in AchievementCatalog.All)
        {
            if (!IsSatisfied(achievement.Code, snapshot))
            {
                continue;
            }

            if (granted.Add(achievement.Code))
            {
                earned.Add(achievement.Code);
            }
        }

        return earned;
    }

    private static bool IsSatisfied(string code, AchievementSnapshot snapshot) => code switch
    {
        AchievementCatalog.FirstLesson => snapshot.HasAnyPassedLesson,
        AchievementCatalog.PerfectLesson => snapshot.HasPerfectLesson,
        AchievementCatalog.LessonsTen => snapshot.DistinctPassedLessonsCount >= 10,
        AchievementCatalog.CorrectFifty => snapshot.CorrectAnswersCount >= 50,
        AchievementCatalog.StreakSeven => snapshot.CurrentStreak >= 7,
        AchievementCatalog.StreakThirty => snapshot.CurrentStreak >= 30,
        AchievementCatalog.XpFiveHundred => snapshot.TotalXp >= 500,
        AchievementCatalog.XpTwoThousand => snapshot.TotalXp >= 2000,
        _ => false
    };
}
