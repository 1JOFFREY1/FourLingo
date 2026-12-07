using FourLingo.Application.Ai;

namespace FourLingo.UnitTests.Ai;

public sealed class ConversationScenariosTests
{
    [Fact]
    public void CatalogueMatchesTheContractTable()
    {
        Assert.Equal(4, ConversationScenarios.All.Count);

        Assert.Collection(
            ConversationScenarios.All,
            item => AssertScenario(item, "intro", "Знакомство", "Hi! I'm Alex. What's your name?"),
            item => AssertScenario(item, "cafe", "В кафе", "Good afternoon! What can I get you?"),
            item => AssertScenario(item, "airport", "В аэропорту", "Hello! May I see your passport, please?"),
            item => AssertScenario(item, "interview", "Собеседование", "Good morning! Tell me a little about yourself."));
    }

    [Theory]
    [InlineData("intro")]
    [InlineData("cafe")]
    [InlineData("airport")]
    [InlineData("interview")]
    public void KnownCodesAreFound(string code)
    {
        Assert.True(ConversationScenarios.IsKnown(code));
        Assert.True(ConversationScenarios.TryGet(code, out var scenario));
        Assert.NotNull(scenario);
        Assert.Equal(code, scenario.Code);
        Assert.False(string.IsNullOrWhiteSpace(scenario.Title));
        Assert.False(string.IsNullOrWhiteSpace(scenario.InitialAssistantText));
        Assert.False(string.IsNullOrWhiteSpace(scenario.PersonaPrompt));
        Assert.Contains("Alex", scenario.PersonaPrompt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown")]
    [InlineData("CAFE")]
    [InlineData(" cafe ")]
    public void UnknownCodesAreRejectedWithOrdinalComparison(string? code)
    {
        Assert.False(ConversationScenarios.IsKnown(code));
        Assert.False(ConversationScenarios.TryGet(code, out var scenario));
        Assert.Null(scenario);
    }

    private static void AssertScenario(
        ConversationScenario scenario,
        string code,
        string title,
        string openingLine)
    {
        Assert.Equal(code, scenario.Code);
        Assert.Equal(title, scenario.Title);
        Assert.Equal(openingLine, scenario.InitialAssistantText);
    }
}
