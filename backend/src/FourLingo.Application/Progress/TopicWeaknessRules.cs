namespace FourLingo.Application.Progress;

/// <summary>
/// Weak-topic rule of <c>docs/API_PROGRESS.md</c> §8 and
/// <c>docs/API_PERSONALIZATION.md</c> §5.1. Kept as pure functions so
/// <c>/progress/topics</c> and <c>/recommendations</c> share one definition:
/// a copied threshold would let the two answers drift after the first edit
/// (§8 п. 6 of the personalization contract).
/// </summary>
public static class TopicWeaknessRules
{
    /// <summary>Below this number of answers a topic is still a small sample.</summary>
    public const int MinAnsweredCount = 5;

    /// <summary>Accuracy strictly below this percentage counts as failing.</summary>
    public const int WeakAccuracyThreshold = 60;

    /// <summary>
    /// Whether a topic is weak: enough answers and accuracy under the
    /// threshold. Both conditions must hold, so four wrong answers say nothing
    /// yet and exactly 60% is already a pass.
    /// </summary>
    public static bool IsWeak(int answeredCount, int accuracyPercent) =>
        answeredCount >= MinAnsweredCount && accuracyPercent < WeakAccuracyThreshold;

    /// <summary>
    /// The ready-to-render Russian reason of §5.2. Built next to the threshold,
    /// so the number shown to the learner cannot differ from the rule.
    /// </summary>
    public static string DescribeWeakness(string tagName, int accuracyPercent) =>
        $"Точность {accuracyPercent}% по теме «{tagName}» — ниже порога {WeakAccuracyThreshold}%";
}
