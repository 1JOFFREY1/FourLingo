using FourLingo.Application.Content;

namespace FourLingo.Application.Srs;

/// <summary>
/// Builds the initial card state of §4.1 from answered exercises of a completed
/// attempt. Pure and side-effect free, so the tag choice and the reference
/// answer resolution are unit-testable.
/// </summary>
public static class SrsCardFactory
{
    /// <summary>
    /// One seed per answered exercise that has a tag and a derivable reference
    /// answer. The first review is due immediately after a wrong answer and one
    /// day later after a correct one; later scheduling is owned by
    /// <see cref="SrsCalculator"/> only.
    /// </summary>
    public static IReadOnlyList<SrsCardSeed> Create(
        IReadOnlyList<SrsExerciseContent> answeredExercises,
        DateTimeOffset completedAt)
    {
        ArgumentNullException.ThrowIfNull(answeredExercises);

        var seeds = new List<SrsCardSeed>(answeredExercises.Count);

        foreach (var exercise in answeredExercises)
        {
            // §4.1: an exercise without tags produces no card, because the queue
            // and the recommendations group by topic.
            var tag = exercise.Tags
                .OrderBy(item => item.Code, StringComparer.Ordinal)
                .FirstOrDefault();

            if (tag is null)
            {
                continue;
            }

            var answer = ResolveAnswer(exercise);
            if (answer is null)
            {
                continue;
            }

            seeds.Add(new SrsCardSeed(
                exercise.ExerciseId,
                tag.Code,
                tag.Name,
                exercise.Prompt,
                answer,
                IntervalDays: 1,
                Repetitions: 0,
                Ease: SrsCalculator.InitialEase,
                NextReviewAtUtc: exercise.IsCorrect
                    ? completedAt.AddDays(1)
                    : completedAt));
        }

        return seeds;
    }

    /// <summary>
    /// "The text of the correct variant" (§4.1), in contract order:
    /// <list type="number">
    /// <item>a correct <c>ExerciseOption</c> when the type has options (choice);</item>
    /// <item>the first accepted answer of <c>AnswerKeyJson</c> for text types;</item>
    /// <item>the authored pairs of a matching exercise, rendered as
    /// <c>left — right</c> and joined by semicolons.</item>
    /// </list>
    /// Returns <c>null</c> when the content carries no derivable answer; such an
    /// exercise is skipped instead of storing an empty card side.
    /// </summary>
    private static string? ResolveAnswer(SrsExerciseContent exercise)
    {
        var correctOption = exercise.Options
            .FirstOrDefault(option => option.IsCorrect);

        if (correctOption is not null && !string.IsNullOrWhiteSpace(correctOption.Text))
        {
            return correctOption.Text.Trim();
        }

        var acceptedTexts = AnswerGrader.ParseAcceptedTexts(exercise.AnswerKeyJson);
        if (acceptedTexts.Count > 0)
        {
            return acceptedTexts[0].Trim();
        }

        var pairs = AnswerGrader.ParseMatchingPairs(exercise.AnswerKeyJson);
        if (pairs.Count > 0)
        {
            // Sorted by the left side so the rendered answer is deterministic
            // regardless of dictionary enumeration order.
            return string.Join(
                "; ",
                pairs
                    .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                    .Select(pair => $"{pair.Key} — {pair.Value}"));
        }

        return null;
    }
}