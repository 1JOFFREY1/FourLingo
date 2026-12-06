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

        // Act: choose the first option (Привет)
        cut.Find($"input[type=radio][value='{optionId}']").Change();
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Ответить").Click();

        Assert.Equal(optionId, submittedAnswer);
    }

    [Fact]
    public void ChoiceExercise_UsesNativeRadioGroupWithRussianLabel()
    {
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
            .Add(p => p.Exercise, exercise));

        // The options are a real radiogroup: native radios inside a fieldset.
        Assert.Empty(cut.FindAll("[role='radiogroup']"));
        var radios = cut.FindAll("input[type=radio]");
        Assert.Equal(2, radios.Count);

        // Act: choose the first option (Привет)
        cut.Find($"input[type=radio][value='{optionId}']").Change();

        // Assert: the matching radio becomes checked
        Assert.True(cut.Find($"input[type=radio][value='{optionId}']").HasAttribute("checked"));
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
    public void FillBlankExercise_SubmitsUserText()
    {
        string? submittedAnswer = null;
        var exercise = new ExerciseDto { Prompt = "I ___ a student." };

        var cut = Render<FillBlankExercise>(parameters => parameters
            .Add(p => p.Exercise, exercise)
            .Add(p => p.OnSubmitAnswer, answer => submittedAnswer = answer));

        // Act
        cut.Find("input").Input("am");
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Ответить").Click();

        Assert.Equal("am", submittedAnswer);
    }

    [Fact]
    public void AudioStubExercise_ShowsNoticeAndSubmitsUserText()
    {
        string? submittedAnswer = null;
        var exercise = new ExerciseDto { Prompt = "Представьте, что услышали 'Goodbye'. Что это значит?" };

        var cut = Render<AudioStubExercise>(parameters => parameters
            .Add(p => p.Exercise, exercise)
            .Add(p => p.OnSubmitAnswer, answer => submittedAnswer = answer));

        // The target phrase is hidden from the visible prompt and speech playback controls are rendered.
        Assert.DoesNotContain("Goodbye", cut.Markup);
        Assert.Contains("Прослушайте аудиозапись", cut.Markup);
        Assert.Contains("Прослушать", cut.Markup);
        Assert.Contains("Медленно", cut.Markup);

        // Act
        cut.Find("input").Input("hello");
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Ответить").Click();

        Assert.Equal("hello", submittedAnswer);
    }

    [Fact]
    public void MatchingExercise_SubmitsMatchedPairs()
    {
        List<MatchingPair>? submittedMatches = null;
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
            .Add(p => p.OnSubmitAnswer, pairs => submittedMatches = pairs));

        // Act
        cut.FindAll("button").First(b => b.TextContent.Trim() == "A").Click();
        cut.FindAll("button").First(b => b.TextContent.Trim() == "1").Click();
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Ответить").Click();

        Assert.NotNull(submittedMatches);
        Assert.Single(submittedMatches!);
        Assert.Equal("A", submittedMatches![0].Left);
        Assert.Equal("1", submittedMatches![0].Right);
    }

    [Fact]
    public void MatchingExercise_KeepsDuplicateLeftTextsDistinct()
    {
        List<MatchingPair>? submittedMatches = null;
        var exercise = new ExerciseDto
        {
            Prompt = "Match items",
            Pairs = new List<MatchingPair>
            {
                new MatchingPair { Left = "A", Right = "1" },
                new MatchingPair { Left = "A", Right = "2" }
            }
        };

        var cut = Render<MatchingExercise>(parameters => parameters
            .Add(p => p.Exercise, exercise)
            .Add(p => p.OnSubmitAnswer, pairs => submittedMatches = pairs));

        // Act: match the two identical "A" rows to different right items
        cut.FindAll("button").First(b => b.TextContent.Trim() == "A").Click();
        cut.FindAll("button").First(b => b.TextContent.Trim() == "1").Click();
        cut.FindAll("button").First(b => b.TextContent.Trim() == "A").Click();
        cut.FindAll("button").First(b => b.TextContent.Trim() == "2").Click();
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Ответить").Click();

        Assert.NotNull(submittedMatches);
        Assert.Equal(2, submittedMatches!.Count);
        Assert.Equal("1", submittedMatches![0].Right);
        Assert.Equal("2", submittedMatches![1].Right);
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
