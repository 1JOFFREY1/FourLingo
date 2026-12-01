using FourLingo.Application.Ai;
using FourLingo.Domain.Conversations;
using FourLingo.Infrastructure.Ai;

namespace FourLingo.UnitTests.Ai;

public sealed class MockConversationServiceTests
{
    private readonly MockConversationService _service = new();

    [Theory]
    [InlineData(ConversationScenarios.Intro, "Hi! I'm Alex. What's your name?")]
    [InlineData(ConversationScenarios.Cafe, "Good afternoon! What can I get you?")]
    [InlineData(ConversationScenarios.Airport, "Hello! May I see your passport, please?")]
    [InlineData(ConversationScenarios.Interview, "Good morning! Tell me a little about yourself.")]
    public async Task EmptyHistoryReturnsTheCatalogueOpeningLine(
        string scenario,
        string expected)
    {
        var reply = await _service.ReplyAsync(
            new ConversationRequest(scenario, [], UserText: null),
            CancellationToken.None);

        Assert.Equal(expected, reply.Text);
        Assert.Null(reply.SuggestedReplies);
    }

    [Theory]
    [InlineData(ConversationScenarios.Intro)]
    [InlineData(ConversationScenarios.Cafe)]
    [InlineData(ConversationScenarios.Airport)]
    [InlineData(ConversationScenarios.Interview)]
    public async Task RepliesAreDeterministic(string scenario)
    {
        var request = new ConversationRequest(
            scenario,
            [new ConversationHistoryEntry(ConversationRole.Assistant, "Opening")],
            "Hello!");

        var first = await _service.ReplyAsync(request, CancellationToken.None);
        var second = await _service.ReplyAsync(request, CancellationToken.None);

        Assert.Equal(first.Text, second.Text);
        Assert.Equal(first.SuggestedReplies, second.SuggestedReplies);
    }

    [Fact]
    public async Task FollowUpUsesTheScenarioTemplate()
    {
        var reply = await _service.ReplyAsync(
            new ConversationRequest(
                ConversationScenarios.Cafe,
                [
                    new ConversationHistoryEntry(
                        ConversationRole.Assistant,
                        "Good afternoon! What can I get you?")
                ],
                "A coffee, please."),
            CancellationToken.None);

        Assert.Equal("Sure! Would you like milk or sugar?", reply.Text);
        Assert.Null(reply.SuggestedReplies);
    }

    [Fact]
    public async Task UnknownScenarioHasAStableFallbackInsteadOfThrowing()
    {
        var reply = await _service.ReplyAsync(
            new ConversationRequest("unknown", [], UserText: null),
            CancellationToken.None);

        Assert.False(string.IsNullOrWhiteSpace(reply.Text));
    }

    [Fact]
    public async Task CancelledCallIsObserved()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            _service.ReplyAsync(
                new ConversationRequest(ConversationScenarios.Cafe, [], UserText: null),
                cancellation.Token));
    }
}
