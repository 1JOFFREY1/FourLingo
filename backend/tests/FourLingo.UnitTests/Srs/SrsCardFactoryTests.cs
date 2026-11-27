using FourLingo.Application.Srs;

namespace FourLingo.UnitTests.Srs;

public sealed class SrsCardFactoryTests
{
    private static readonly DateTimeOffset CompletedAt =
        new(2026, 11, 26, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CorrectAnswerIsDueTomorrowWithTheInitialSchedule()
    {
        var exercise = new SrsExerciseContent(
            Guid.NewGuid(),
            "Как поздороваться утром?",
            IsCorrect: true,
            AnswerKeyJson: null,
            Options:
            [
                new SrsOptionContent("Good morning", IsCorrect: true),
                new SrsOptionContent("Good night", IsCorrect: false)
            ],
            Tags: [new SrsTagContent("greetings", "Приветствия")]);

        var seed = Assert.Single(SrsCardFactory.Create([exercise], CompletedAt));

        Assert.Equal(exercise.ExerciseId, seed.SourceExerciseId);
        Assert.Equal("greetings", seed.TagCode);
        Assert.Equal("Приветствия", seed.TagName);
        Assert.Equal(exercise.Prompt, seed.Prompt);
        Assert.Equal("Good morning", seed.Answer);
        Assert.Equal(1, seed.IntervalDays);
        Assert.Equal(0, seed.Repetitions);
        Assert.Equal(2.5m, seed.Ease);
        Assert.Equal(CompletedAt.AddDays(1), seed.NextReviewAtUtc);
    }

    [Fact]
    public void WrongAnswerIsDueImmediately()
    {
        var exercise = new SrsExerciseContent(
            Guid.NewGuid(),
            "Переведите: Здравствуйте",
            IsCorrect: false,
            AnswerKeyJson: "[\"hello\",\"good morning\"]",
            Options: [],
            Tags: [new SrsTagContent("greetings", "Приветствия")]);

        var seed = Assert.Single(SrsCardFactory.Create([exercise], CompletedAt));

        Assert.Equal("hello", seed.Answer);
        Assert.Equal(CompletedAt, seed.NextReviewAtUtc);
    }

    [Fact]
    public void OptionlessExerciseTakesTheFirstAcceptedAnswer()
    {
        var exercise = new SrsExerciseContent(
            Guid.NewGuid(),
            "Заполните пропуск: Good ___! (утро)",
            IsCorrect: true,
            AnswerKeyJson: "[\"morning\",\"mornin\"]",
            Options: [],
            Tags: [new SrsTagContent("greetings", "Приветствия")]);

        var seed = Assert.Single(SrsCardFactory.Create([exercise], CompletedAt));

        Assert.Equal("morning", seed.Answer);
    }

    [Fact]
    public void MatchingExerciseRendersTheReferencePairs()
    {
        var exercise = new SrsExerciseContent(
            Guid.NewGuid(),
            "Сопоставьте фразы и перевод",
            IsCorrect: true,
            AnswerKeyJson: "{\"hello\":\"привет\",\"goodbye\":\"пока\"}",
            Options: [],
            Tags: [new SrsTagContent("greetings", "Приветствия")]);

        var seed = Assert.Single(SrsCardFactory.Create([exercise], CompletedAt));

        Assert.Equal("goodbye — пока; hello — привет", seed.Answer);
    }

    [Fact]
    public void ExerciseWithoutTagsCreatesNoCard()
    {
        var exercise = new SrsExerciseContent(
            Guid.NewGuid(),
            "Без темы",
            IsCorrect: true,
            AnswerKeyJson: "[\"hello\"]",
            Options: [],
            Tags: []);

        Assert.Empty(SrsCardFactory.Create([exercise], CompletedAt));
    }

    [Fact]
    public void ExerciseWithoutDerivableAnswerCreatesNoCard()
    {
        var exercise = new SrsExerciseContent(
            Guid.NewGuid(),
            "Битое содержимое",
            IsCorrect: true,
            AnswerKeyJson: null,
            Options: [],
            Tags: [new SrsTagContent("greetings", "Приветствия")]);

        Assert.Empty(SrsCardFactory.Create([exercise], CompletedAt));
    }

    [Fact]
    public void AlphabeticallyFirstTagWins()
    {
        var exercise = new SrsExerciseContent(
            Guid.NewGuid(),
            "Несколько тем",
            IsCorrect: true,
            AnswerKeyJson: "[\"hello\"]",
            Options: [],
            Tags:
            [
                new SrsTagContent("polite_forms", "Вежливые формы"),
                new SrsTagContent("greetings", "Приветствия")
            ]);

        var seed = Assert.Single(SrsCardFactory.Create([exercise], CompletedAt));

        Assert.Equal("greetings", seed.TagCode);
        Assert.Equal("Приветствия", seed.TagName);
    }

    [Fact]
    public void UnansweredExercisesAreNotSeeded()
    {
        Assert.Empty(SrsCardFactory.Create([], CompletedAt));
    }
}