using FourLingo.Application.Placement;

namespace FourLingo.UnitTests.Placement;

public sealed class PlacementCalculatorTests
{
    private readonly PlacementTestRequestValidator _validator = new();

    [Theory]
    [InlineData(2, 2, 0, 0, 0, 2)]
    [InlineData(3, 3, 3, 3, 3, 5)]
    [InlineData(1, 3, 3, 3, 3, 1)]
    [InlineData(2, 2, 1, 3, 3, 2)]
    public void LevelIsTheLongestPassedPrefix(
        int a1,
        int a2,
        int b1,
        int b2,
        int c1,
        int expectedLevel)
    {
        var calculation = PlacementCalculator.Calculate(
            AnswersWith(a1, a2, b1, b2, c1),
            currentLevel: 1);

        Assert.Equal(expectedLevel, calculation.ComputedLevel);
    }

    [Fact]
    public void OneCorrectAnswerFailsTheLevel()
    {
        var calculation = PlacementCalculator.Calculate(
            AnswersWith(1, 3, 3, 3, 3),
            currentLevel: 1);

        // 1/3 does not pass A1, so the count never reaches A2 even though the
        // later levels were answered correctly.
        Assert.Equal(1, calculation.ComputedLevel);
        Assert.False(calculation.PerLevel[0].Passed);
        Assert.True(calculation.PerLevel[1].Passed);
    }

    [Fact]
    public void TwoCorrectAnswersPassTheLevel()
    {
        var calculation = PlacementCalculator.Calculate(
            AnswersWith(2, 0, 0, 0, 0),
            currentLevel: 1);

        Assert.Equal(1, calculation.ComputedLevel);
        Assert.True(calculation.PerLevel[0].Passed);
        Assert.False(calculation.PerLevel[1].Passed);
    }

    [Fact]
    public void AllCorrectAnswersReachTheMaximumLevel()
    {
        var calculation = PlacementCalculator.Calculate(
            AnswersWith(3, 3, 3, 3, 3),
            currentLevel: 1);

        Assert.Equal(5, calculation.ComputedLevel);
        Assert.Equal(15, calculation.CorrectCount);
        Assert.All(calculation.PerLevel, level => Assert.True(level.Passed));
    }

    [Fact]
    public void NoAnswersGiveTheMinimumLevel()
    {
        var calculation = PlacementCalculator.Calculate([], currentLevel: 1);

        Assert.Equal(1, calculation.ComputedLevel);
        Assert.Equal(0, calculation.CorrectCount);
        Assert.All(calculation.PerLevel, level => Assert.False(level.Passed));
    }

    [Fact]
    public void ComputedLevelAboveCurrentIsApplied()
    {
        var calculation = PlacementCalculator.Calculate(
            AnswersWith(3, 3, 0, 0, 0),
            currentLevel: 1);

        Assert.Equal(2, calculation.ComputedLevel);
        Assert.Equal(2, calculation.AppliedLevel);
        Assert.True(calculation.LevelRaised);
    }

    [Fact]
    public void ComputedLevelBelowCurrentDoesNotLowerIt()
    {
        var calculation = PlacementCalculator.Calculate(
            AnswersWith(3, 3, 0, 0, 0),
            currentLevel: 4);

        Assert.Equal(2, calculation.ComputedLevel);
        Assert.Equal(4, calculation.AppliedLevel);
        Assert.False(calculation.LevelRaised);
    }

    [Fact]
    public void EqualLevelIsNotReportedAsRaised()
    {
        var calculation = PlacementCalculator.Calculate(
            AnswersWith(3, 3, 0, 0, 0),
            currentLevel: 2);

        Assert.Equal(2, calculation.AppliedLevel);
        Assert.False(calculation.LevelRaised);
    }

    [Fact]
    public void CurrentLevelBelowTheContractRangeIsClamped()
    {
        var calculation = PlacementCalculator.Calculate(
            AnswersWith(0, 0, 0, 0, 0),
            currentLevel: 0);

        Assert.Equal(1, calculation.ComputedLevel);
        Assert.Equal(1, calculation.AppliedLevel);
        Assert.False(calculation.LevelRaised);
    }

    [Fact]
    public void PerLevelAndCorrectCountMatchTheAnswers()
    {
        var calculation = PlacementCalculator.Calculate(
            AnswersWith(3, 2, 1, 3, 3),
            currentLevel: 1);

        Assert.Equal(
            [
                new PlacementLevelResult(1, 3, true),
                new PlacementLevelResult(2, 2, true),
                new PlacementLevelResult(3, 1, false),
                new PlacementLevelResult(4, 3, true),
                new PlacementLevelResult(5, 3, true)
            ],
            calculation.PerLevel);
        Assert.Equal(12, calculation.CorrectCount);
    }

    [Fact]
    public void UnansweredQuestionsCountAsWrong()
    {
        var calculation = PlacementCalculator.Calculate(
            [new PlacementAnswer("pt-a1-1", "a")],
            currentLevel: 1);

        Assert.Equal(1, calculation.CorrectCount);
        Assert.Equal(1, calculation.ComputedLevel);
    }

    [Fact]
    public void BankHasThreeFourOptionQuestionsPerLevel()
    {
        Assert.Equal(15, PlacementQuestionBank.All.Count);
        Assert.Equal(
            15,
            PlacementQuestionBank.All
                .Select(question => question.Id)
                .Distinct(StringComparer.Ordinal)
                .Count());

        foreach (var level in PlacementQuestionBank.All.GroupBy(question => question.Level))
        {
            Assert.InRange(level.Key, 1, 5);
            Assert.Equal(3, level.Count());

            foreach (var question in level)
            {
                Assert.Equal(4, question.Options.Count);
                Assert.Equal(
                    4,
                    question.Options
                        .Select(option => option.Id)
                        .Distinct(StringComparer.Ordinal)
                        .Count());
                Assert.Contains(
                    question.Options,
                    option => string.Equals(
                        option.Id,
                        question.CorrectOptionId,
                        StringComparison.Ordinal));
            }
        }
    }

    [Fact]
    public void QuestionModeWithoutAnswersIsValid()
    {
        var result = _validator.Validate(new PlacementTestRequest(Answers: null));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void EmptyAnswersAreRejected()
    {
        var result = _validator.Validate(new PlacementTestRequest([]));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void DuplicateQuestionIdsAreRejected()
    {
        var request = new PlacementTestRequest(
        [
            new PlacementAnswer("pt-a1-1", "a"),
            new PlacementAnswer("pt-a1-1", "b")
        ]);

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(
            result.Errors,
            failure => failure.ErrorMessage.Contains("повторяться", StringComparison.Ordinal));
    }

    [Fact]
    public void UnknownQuestionIdsAreRejected()
    {
        var request = new PlacementTestRequest(
        [
            new PlacementAnswer("pt-unknown", "a")
        ]);

        Assert.False(_validator.Validate(request).IsValid);
    }

    [Fact]
    public void UnknownOptionIdsAreRejected()
    {
        var request = new PlacementTestRequest(
        [
            new PlacementAnswer("pt-a1-1", "z")
        ]);

        Assert.False(_validator.Validate(request).IsValid);
    }

    [Fact]
    public void PartialKnownAnswersAreValid()
    {
        var request = new PlacementTestRequest(
        [
            new PlacementAnswer("pt-a1-1", "a"),
            new PlacementAnswer("pt-b1-2", "a")
        ]);

        Assert.True(_validator.Validate(request).IsValid);
    }

    /// <summary>
    /// Builds a complete answer set: the first N questions of each level are
    /// answered correctly, the rest wrongly. Making every question explicit
    /// also exercises the "missing answers are wrong" rule.
    /// </summary>
    private static List<PlacementAnswer> AnswersWith(
        int a1,
        int a2,
        int b1,
        int b2,
        int c1)
    {
        var correctByLevel = new[] { a1, a2, b1, b2, c1 };
        var answers = new List<PlacementAnswer>();

        foreach (var group in PlacementQuestionBank.All.GroupBy(question => question.Level))
        {
            var correctCount = correctByLevel[group.Key - 1];
            var index = 0;

            foreach (var question in group)
            {
                var optionId = index < correctCount
                    ? question.CorrectOptionId
                    : question.Options
                        .First(option => !string.Equals(
                            option.Id,
                            question.CorrectOptionId,
                            StringComparison.Ordinal))
                        .Id;

                answers.Add(new PlacementAnswer(question.Id, optionId));
                index++;
            }
        }

        return answers;
    }
}