using Bunit;
using FourLingo.UI.Components.Exercises;
using FourLingo.UI.Models;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FourLingo.UI.Tests;

public class ExerciseComponentTests : TestContext
{
    [Fact]
    public void ChoiceExercise_SubmitsSelectedOption()
    {
        string? submittedAnswer = null;
        var exercise = new ExerciseDto 
        { 
            Prompt = "Translate 'Hello'", 
            Options = new List<string> { "Привет", "Пока" } 
        };

        var cut = RenderComponent<ChoiceExercise>(parameters => parameters
            .Add(p => p.Exercise, exercise)
            .Add(p => p.OnSubmitAnswer, answer => submittedAnswer = answer));

        // Act: click first option (Привет)
        cut.Find("button[role='radio']").Click();
        cut.Find("button[type='button'].bg-indigo-600").Click(); // Submit

        Assert.Equal("Привет", submittedAnswer);
    }

    [Fact]
    public void TranslationExercise_SubmitsUserText()
    {
        string? submittedAnswer = null;
        var exercise = new ExerciseDto { Prompt = "Translate 'Hello'" };

        var cut = RenderComponent<TranslationExercise>(parameters => parameters
            .Add(p => p.Exercise, exercise)
            .Add(p => p.OnSubmitAnswer, answer => submittedAnswer = answer));

        // Act
        cut.Find("input").Change("Привет");
        cut.Find("button[type='button'].bg-indigo-600").Click();

        Assert.Equal("Привет", submittedAnswer);
    }

    [Fact]
    public void MatchingExercise_SubmitsMatchesDictionary()
    {
        Dictionary<string, string>? submittedMatches = null;
        var exercise = new ExerciseDto 
        { 
            Prompt = "Match items",
            MatchingPairs = new List<MatchingPair> 
            { 
                new MatchingPair { Left = "A", Right = "1" } 
            } 
        };

        var cut = RenderComponent<MatchingExercise>(parameters => parameters
            .Add(p => p.Exercise, exercise)
            .Add(p => p.OnSubmitAnswer, dict => submittedMatches = dict));

        // Act
        var buttons = cut.FindAll("button[type='button']");
        buttons[0].Click(); // Left "A"
        buttons[1].Click(); // Right "1"
        cut.Find("button[type='button'].bg-indigo-600").Click(); // Submit

        Assert.NotNull(submittedMatches);
        Assert.Equal("1", submittedMatches!["A"]);
    }
}
