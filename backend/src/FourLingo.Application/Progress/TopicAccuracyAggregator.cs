using FourLingo.Application.Content;

namespace FourLingo.Application.Progress;

/// <summary>
/// One answered exercise paired with one of its topics. The flat shape is what
/// both callers can produce with a single query: <c>/progress/topics</c> filters
/// by the current user, the admin error statistics does not filter at all.
/// </summary>
public sealed record AnsweredTopic(bool IsCorrect, string Code, string Name);

/// <summary>
/// Aggregation behind <c>GET /progress/topics</c> (<c>docs/API_PROGRESS.md</c>
/// §9.7) and <c>GET /admin/stats/errors</c> (<c>docs/API_ADMIN.md</c> §9.3).
/// Both contracts require the same numbers — answered/correct counts, the shared
/// percentage and the shared weak threshold — so the calculation lives in one
/// place. Only the row filter and the ordering differ between the callers, and
/// those stay with them.
/// </summary>
public static class TopicAccuracyAggregator
{
    /// <summary>
    /// Folds answers into per-topic accuracy. An answer counts once for every
    /// tag of its exercise, as §9.7 requires. The result keeps the first-seen
    /// order of topics; each caller applies its own contract ordering.
    /// </summary>
    public static IReadOnlyList<TopicAccuracy> Aggregate(
        IEnumerable<AnsweredTopic> answers)
    {
        var answersByTopic =
            new Dictionary<(string Code, string Name), (int Answered, int Correct)>();

        foreach (var answer in answers)
        {
            var key = (answer.Code, answer.Name);
            var current = answersByTopic.GetValueOrDefault(key);
            answersByTopic[key] = (
                current.Answered + 1,
                current.Correct + (answer.IsCorrect ? 1 : 0));
        }

        return answersByTopic
            .Select(entry =>
            {
                var (answeredCount, correctCount) = entry.Value;
                var accuracyPercent = ProgressCalculator.Percent(
                    correctCount,
                    answeredCount);

                return new TopicAccuracy(
                    entry.Key.Code,
                    entry.Key.Name,
                    answeredCount,
                    correctCount,
                    accuracyPercent,
                    // §8: the shared rule, not a copy of it — recommendations,
                    // the learner topics and the admin statistics must never
                    // disagree about which topic is weak.
                    TopicWeaknessRules.IsWeak(answeredCount, accuracyPercent));
            })
            .ToList();
    }
}
