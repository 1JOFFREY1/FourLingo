using FourLingo.Application.Content;
using FourLingo.Domain.Content;

namespace FourLingo.UnitTests.Content;

public sealed class AnswerGraderTests
{
    private const string TextAnswerKey = "[\"hello\",\"good morning\"]";
    private const string MatchingAnswerKey = "{\"hello\":\"привет\",\"goodbye\":\"пока\"}";

    private static readonly string[] AcceptedTexts = ["hello", "good morning"];
    private static readonly string[] SingleAcceptedText = ["hello"];
    private static readonly string[] MatchingLeftSides = ["hello", "goodbye"];

    [Fact]
    public void ChoiceAnswerUsesCorrectOptionFlag()
    {
        var correctOption = Guid.NewGuid();
        var wrongOption = Guid.NewGuid();
        var answer = NormalizedAnswer.FromOption(correctOption);

        Assert.True(AnswerGrader.IsCorrect(
            ExerciseType.Choice,
            answer,
            [correctOption],
            answerKeyJson: null));

        Assert.False(AnswerGrader.IsCorrect(
            ExerciseType.Choice,
            NormalizedAnswer.FromOption(wrongOption),
            [correctOption],
            answerKeyJson: null));
    }

    [Theory]
    [InlineData("hello")]
    [InlineData("  HELLO  ")]
    [InlineData("Good Morning")]
    public void TextAnswerMatchesAnyAcceptedValueIgnoringCaseAndPadding(string submitted)
    {
        Assert.True(AnswerGrader.IsCorrect(
            ExerciseType.Translation,
            NormalizedAnswer.FromText(submitted),
            [],
            TextAnswerKey));
    }

    [Fact]
    public void TextAnswerRejectsUnknownValue()
    {
        Assert.False(AnswerGrader.IsCorrect(
            ExerciseType.Translation,
            NormalizedAnswer.FromText("goodbye"),
            [],
            TextAnswerKey));
    }

    [Theory]
    [InlineData(ExerciseType.FillBlank)]
    [InlineData(ExerciseType.AudioStub)]
    public void TextTypesShareTheSameArrayFormat(ExerciseType type)
    {
        Assert.True(AnswerGrader.IsCorrect(
            type,
            NormalizedAnswer.FromText("hello"),
            [],
            TextAnswerKey));
    }

    [Fact]
    public void MatchingAnswerMatchesAllPairsIgnoringOrderAndCase()
    {
        var answer = NormalizedAnswer.FromPairs(
        [
            new AnswerPair("Goodbye", "Пока"),
            new AnswerPair(" HELLO ", "привет")
        ]);

        Assert.True(AnswerGrader.IsCorrect(
            ExerciseType.Matching,
            answer,
            [],
            MatchingAnswerKey));
    }

    [Fact]
    public void MatchingAnswerRequiresEveryPair()
    {
        var partial = NormalizedAnswer.FromPairs([new AnswerPair("hello", "привет")]);

        Assert.False(AnswerGrader.IsCorrect(
            ExerciseType.Matching,
            partial,
            [],
            MatchingAnswerKey));
    }

    [Fact]
    public void MatchingAnswerRejectsWrongRightSide()
    {
        var answer = NormalizedAnswer.FromPairs(
        [
            new AnswerPair("hello", "пока"),
            new AnswerPair("goodbye", "привет")
        ]);

        Assert.False(AnswerGrader.IsCorrect(
            ExerciseType.Matching,
            answer,
            [],
            MatchingAnswerKey));
    }

    [Fact]
    public void ParseAcceptedTextsReadsJsonArray()
    {
        Assert.Equal(
            AcceptedTexts,
            AnswerGrader.ParseAcceptedTexts(TextAnswerKey));
    }

    [Fact]
    public void ParseAcceptedTextsToleratesBareStringAndInvalidJson()
    {
        Assert.Equal(SingleAcceptedText, AnswerGrader.ParseAcceptedTexts("\"hello\""));
        Assert.Empty(AnswerGrader.ParseAcceptedTexts("not-json"));
        Assert.Empty(AnswerGrader.ParseAcceptedTexts(null));
    }

    [Fact]
    public void ParseMatchingPairsPreservesContentOrder()
    {
        var pairs = AnswerGrader.ParseMatchingPairs(MatchingAnswerKey);

        Assert.Equal(MatchingLeftSides, pairs.Keys);
        Assert.Equal("привет", pairs["hello"]);
        Assert.Equal("пока", pairs["goodbye"]);
    }

    [Fact]
    public void ParseMatchingPairsReturnsEmptyForWrongShape()
    {
        Assert.Empty(AnswerGrader.ParseMatchingPairs("[\"hello\"]"));
        Assert.Empty(AnswerGrader.ParseMatchingPairs("{bad json"));
    }
}
