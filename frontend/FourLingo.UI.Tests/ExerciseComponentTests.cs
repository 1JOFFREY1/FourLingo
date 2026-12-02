using Bunit;
using FourLingo.UI.Components.Exercises;
using FourLingo.UI.Models;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FourLingo.UI.Tests;

public class ExerciseComponentTests : BunitContext
{
    [Fact]
    public void ChoiceExercise_SubmitsSelectedOption()
    {
        Guid? submittedAnswer = null;
        var optionId = Guid.NewGuid();
        var exercise = new ExerciseDto
        {
            Prompt = "Translate 'Hello'",
            Options = new List<ExerciseOptionDto>
            {
                new() { Id = optionId, Text = "Привет" },
                new() { Id = Guid.NewGuid(), Text = "Пока" }
            }
        };

        var cut = Render<ChoiceExercise>(parameters => parameters
            .Add(p => p.Exercise, exercise)
            .Add(p => p.OnSubmitAnswer, answer => submittedAnswer = answer));

        // Act: click first option (Привет)
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Привет").Click();
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Ответить").Click();

        Assert.Equal(optionId, submittedAnswer);
    }

    [Fact]
    public void ChoiceExercise_SelectedOptionShowsSelectedState()
    {
        var exercise = new ExerciseDto
        {
            Prompt = "Translate 'Hello'",
            Options = new List<ExerciseOptionDto>
            {
                new() { Id = Guid.NewGuid(), Text = "Привет" },
                new() { Id = Guid.NewGuid(), Text = "Пока" }
            }
        };

        var cut = Render<ChoiceExercise>(parameters => parameters
            .Add(p => p.Exercise, exercise));

        // Act: click first option (Привет)
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Привет").Click();

        // Assert: selected option switches to the primary (selected) variant
        Assert.Contains(cut.FindAll("button.fl-button--primary"), b => b.TextContent.Trim() == "Привет");
    }

    [Fact]
    public void TranslationExercise_SubmitsUserText()
    {
        string? submittedAnswer = null;
        var exercise = new ExerciseDto { Prompt = "Translate 'Hello'" };

        var cut = Render<TranslationExercise>(parameters => parameters
            .Add(p => p.Exercise, exercise)
            .Add(p => p.OnSubmitAnswer, answer => submittedAnswer = answer));

        // Act
        cut.Find("input").Input("Привет");
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Ответить").Click();

        Assert.Equal("Привет", submittedAnswer);
    }

    [Fact]
    public void MatchingExercise_SubmitsMatchesDictionary()
    {
        Dictionary<string, string>? submittedMatches = null;
        var exercise = new ExerciseDto
        {
            Prompt = "Match items",
            Pairs = new List<MatchingPair>
            {
                new MatchingPair { Left = "A", Right = "1" }
            }
        };

        var cut = Render<MatchingExercise>(parameters => parameters
            .Add(p => p.Exercise, exercise)
            .Add(p => p.OnSubmitAnswer, dict => submittedMatches = dict));

        // Act
        cut.FindAll("button").First(b => b.TextContent.Trim() == "A").Click();
        cut.FindAll("button").First(b => b.TextContent.Trim() == "1").Click();
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Ответить").Click();

        Assert.NotNull(submittedMatches);
        Assert.Equal("1", submittedMatches!["A"]);
    }

    [Fact]
    public void MatchingExercise_PreservesProgressOnStatusChange()
    {
        var exercise = new ExerciseDto
        {
            Prompt = "Match items",
            Pairs = new List<MatchingPair>
            {
                new MatchingPair { Left = "A", Right = "1" }
            }
        };

        var cut = Render<MatchingExercise>(parameters => parameters
            .Add(p => p.Exercise, exercise)
            .Add(p => p.Status, ExerciseStatus.Idle));

        // Act: select pair A → 1
        cut.FindAll("button").First(b => b.TextContent.Trim() == "A").Click();
        cut.FindAll("button").First(b => b.TextContent.Trim() == "1").Click();

        // Simulate parent re-render with Status = Submitting
        cut.Render(p => p.Add(x => x.Status, ExerciseStatus.Submitting));

        // Assert: progress (matched pair with ✓) is preserved
        Assert.Contains(cut.FindAll("button"), b => b.TextContent.Contains('✓'));
    }
}
