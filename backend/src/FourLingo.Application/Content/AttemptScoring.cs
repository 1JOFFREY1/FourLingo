namespace FourLingo.Application.Content;

/// <summary>
/// Result of grading a completed lesson attempt.
/// </summary>
public sealed record AttemptScore(int Score, bool Passed);

public static class AttemptScoring
{
    /// <summary>
    /// Computes the lesson result. The score uses the same formula as
    /// <see cref="ProgressCalculator.Percent"/> so catalog progress and lesson
    /// scores stay consistent: <c>correct / total * 100</c>, rounded down.
    /// </summary>
    public static AttemptScore Calculate(
        int correctCount,
        int exerciseCount,
        int passingScore)
    {
        var score = ProgressCalculator.Percent(correctCount, exerciseCount);

        return new AttemptScore(score, score >= passingScore);
    }
}
