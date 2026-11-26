namespace FourLingo.Application.Progress;

/// <summary>
/// Static achievement catalogue of <c>docs/API_PROGRESS.md</c> §7. It lives in
/// code, not in the database: the MVP does not need to edit it from a UI.
/// </summary>
public static class AchievementCatalog
{
    public const string FirstLesson = "first_lesson";

    public const string PerfectLesson = "perfect_lesson";

    public const string LessonsTen = "lessons_10";

    public const string CorrectFifty = "correct_50";

    public const string StreakSeven = "streak_7";

    public const string StreakThirty = "streak_30";

    public const string XpFiveHundred = "xp_500";

    public const string XpTwoThousand = "xp_2000";

    /// <summary>All achievements in the stable order of the contract table.</summary>
    public static IReadOnlyList<AchievementDefinition> All { get; } =
    [
        new(FirstLesson, "Первый урок", "Завершить первый урок с проходным баллом."),
        new(PerfectLesson, "Безупречно", "Пройти урок со счётом 100."),
        new(LessonsTen, "Десять уроков", "Пройти 10 разных уроков."),
        new(CorrectFifty, "Полсотни верных", "Дать 50 верных ответов."),
        new(StreakSeven, "Неделя серии", "Держать серию 7 дней."),
        new(StreakThirty, "Месяц серии", "Держать серию 30 дней."),
        new(XpFiveHundred, "Первые 500", "Набрать 500 XP."),
        new(XpTwoThousand, "Две тысячи", "Набрать 2000 XP.")
    ];
}
