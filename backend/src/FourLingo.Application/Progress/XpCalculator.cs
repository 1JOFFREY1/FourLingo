namespace FourLingo.Application.Progress;

/// <summary>
/// XP rules of <c>docs/API_PROGRESS.md</c> §3.2–§3.3. Pure functions: no
/// database, no clock, no side effects.
/// </summary>
public static class XpCalculator
{
    public static int Calculate(
        int exerciseCount,
        int correctCount,
        int score,
        bool passed,
        bool isRepeat)
    {
        if (exerciseCount < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(exerciseCount),
                exerciseCount,
                "Exercise count cannot be negative.");
        }

        if (correctCount < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(correctCount),
                correctCount,
                "Correct count cannot be negative.");
        }

        // The attempt snapshot is the source of truth, so a caller passing more
        // correct answers than exercises is clamped instead of failing: the
        // payout must never exceed the size of the lesson.
        var effectiveCorrectCount = Math.Min(correctCount, exerciseCount);

        int baseXp;
        if (passed && score == 100)
        {
            // 10 per exercise plus the 20% perfect bonus.
            baseXp = exerciseCount * 12;
        }
        else if (passed && score >= 60)
        {
            baseXp = exerciseCount * 10;
        }
        else
        {
            // Failed attempt, and also the contradictory "passed but score
            // below 60" input: both are paid as a failure on purpose, so a
            // misreported flag cannot turn into pass-level XP.
            baseXp = Math.Min(effectiveCorrectCount * 5, exerciseCount * 5);
        }

        // §3.3: a repeat of an already passed lesson pays half, rounded down.
        return isRepeat ? baseXp / 2 : baseXp;
    }
}
