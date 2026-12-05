namespace FourLingo.Application.Placement;

/// <summary>
/// Placement rules of <c>docs/API_PERSONALIZATION.md</c> §3.2–§3.3. Pure
/// functions: no database, no clock, no side effects, so the threshold and the
/// sequence rule are unit-testable in isolation.
/// </summary>
public static class PlacementCalculator
{
    private const int PassThreshold = 2;

    public static PlacementCalculation Calculate(
        IReadOnlyList<PlacementAnswer> answers,
        int currentLevel)
    {
        ArgumentNullException.ThrowIfNull(answers);

        // The validator rejects unknown and duplicate ids before the service
        // reaches the calculator. Keeping the last occurrence here makes the
        // pure function deterministic even if a future caller skips validation.
        var answersByQuestion = new Dictionary<string, PlacementAnswer>(StringComparer.Ordinal);
        foreach (var answer in answers)
        {
            if (!string.IsNullOrWhiteSpace(answer.QuestionId))
            {
                answersByQuestion[answer.QuestionId] = answer;
            }
        }

        var perLevel = new List<PlacementLevelResult>(PlacementQuestionBank.Levels);
        var correctCount = 0;

        for (var level = 1; level <= PlacementQuestionBank.Levels; level++)
        {
            var questions = PlacementQuestionBank.All
                .Where(question => question.Level == level)
                .ToList();

            var levelCorrectCount = questions.Count(question =>
                answersByQuestion.TryGetValue(question.Id, out var answer) &&
                string.Equals(answer.OptionId, question.CorrectOptionId, StringComparison.Ordinal));

            correctCount += levelCorrectCount;
            perLevel.Add(new PlacementLevelResult(
                level,
                levelCorrectCount,
                levelCorrectCount >= PassThreshold));
        }

        // §3.2: count consecutive passed levels from A1; the first failed level
        // stops the count. Clamping keeps the contract's min 1 / max 5 even if
        // the bank or the stored profile level ever drifts outside 1..5.
        var computedLevel = 0;
        foreach (var level in perLevel)
        {
            if (!level.Passed)
            {
                break;
            }

            computedLevel++;
        }

        computedLevel = Math.Clamp(computedLevel, 1, PlacementQuestionBank.Levels);

        // §3.3: only an increase is applied.
        var effectiveCurrentLevel = Math.Clamp(currentLevel, 1, PlacementQuestionBank.Levels);
        var appliedLevel = Math.Max(effectiveCurrentLevel, computedLevel);

        return new PlacementCalculation(
            computedLevel,
            appliedLevel,
            appliedLevel > effectiveCurrentLevel,
            correctCount,
            perLevel);
    }
}