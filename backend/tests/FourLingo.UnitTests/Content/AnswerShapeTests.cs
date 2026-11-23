using FourLingo.Application.Content;
using FourLingo.Domain.Content;

namespace FourLingo.UnitTests.Content;

public sealed class AnswerShapeTests
{
    [Fact]
    public void MissingPayloadIsAValidationError()
    {
        Assert.Equal(
            ContentErrorCodes.ValidationError,
            AnswerGrader.ValidatePayload(null));

        Assert.Equal(
            ContentErrorCodes.ValidationError,
            AnswerGrader.ValidatePayload(new AnswerPayload(null, null, null)));

        Assert.Equal(
            ContentErrorCodes.ValidationError,
            AnswerGrader.ValidatePayload(
                new AnswerPayload(null, "   ", [])));
    }

    [Fact]
    public void MixedShapesAreRejectedAsInvalidAnswer()
    {
        Assert.Equal(
            ContentErrorCodes.InvalidAnswer,
            AnswerGrader.ValidatePayload(
                new AnswerPayload(Guid.NewGuid(), "hello", null)));
    }

    [Fact]
    public void TooLongTextIsInvalidAnswer()
    {
        var text = new string('a', AnswerGrader.MaxTextLength + 1);

        Assert.Equal(
            ContentErrorCodes.InvalidAnswer,
            AnswerGrader.ValidatePayload(new AnswerPayload(null, text, null)));
    }

    [Fact]
    public void PairWithEmptySideIsInvalidAnswer()
    {
        Assert.Equal(
            ContentErrorCodes.InvalidAnswer,
            AnswerGrader.ValidatePayload(
                new AnswerPayload(null, null, [new AnswerPair("hello", " ")])));
    }

    [Fact]
    public void ChoiceExerciseRequiresOptionId()
    {
        Assert.False(AnswerGrader.TryNormalize(
            new AnswerPayload(null, "hello", null),
            ExerciseType.Choice,
            out _));

        Assert.True(AnswerGrader.TryNormalize(
            new AnswerPayload(Guid.NewGuid(), null, null),
            ExerciseType.Choice,
            out var normalized));
        Assert.NotNull(normalized.OptionId);
    }

    [Theory]
    [InlineData(ExerciseType.Translation)]
    [InlineData(ExerciseType.FillBlank)]
    [InlineData(ExerciseType.AudioStub)]
    public void TextExercisesRequireText(ExerciseType type)
    {
        Assert.False(AnswerGrader.TryNormalize(
            new AnswerPayload(Guid.NewGuid(), null, null),
            type,
            out _));

        Assert.True(AnswerGrader.TryNormalize(
            new AnswerPayload(null, "  hello ", null),
            type,
            out var normalized));
        Assert.Equal("hello", normalized.Text);
    }

    [Fact]
    public void MatchingExerciseRequiresPairs()
    {
        Assert.False(AnswerGrader.TryNormalize(
            new AnswerPayload(null, "hello", null),
            ExerciseType.Matching,
            out _));

        Assert.True(AnswerGrader.TryNormalize(
            new AnswerPayload(null, null, [new AnswerPair(" hello ", " привет ")]),
            ExerciseType.Matching,
            out var normalized));
        Assert.Equal("hello", normalized.Pairs[0].Left);
        Assert.Equal("привет", normalized.Pairs[0].Right);
    }
}

public sealed class AttemptScoringTests
{
    [Theory]
    [InlineData(5, 5, 100, true)]
    [InlineData(3, 5, 60, true)]
    [InlineData(2, 5, 40, false)]
    [InlineData(1, 3, 33, false)]
    [InlineData(0, 5, 0, false)]
    public void ScoreRoundsDownAndPassesFromThreshold(
        int correct,
        int total,
        int expectedScore,
        bool expectedPassed)
    {
        var result = AttemptScoring.Calculate(correct, total, passingScore: 60);

        Assert.Equal(expectedScore, result.Score);
        Assert.Equal(expectedPassed, result.Passed);
    }

    [Fact]
    public void PassingScoreComesFromConfiguration()
    {
        Assert.True(AttemptScoring.Calculate(1, 5, passingScore: 20).Passed);
        Assert.False(AttemptScoring.Calculate(1, 5, passingScore: 30).Passed);
    }

    [Fact]
    public void AttemptWithoutExercisesIsNotPassed()
    {
        var result = AttemptScoring.Calculate(0, 0, passingScore: 60);

        Assert.Equal(0, result.Score);
        Assert.False(result.Passed);
    }
}
