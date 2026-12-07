using FourLingo.Application.Ai;
using FourLingo.Domain.Conversations;
using FourLingo.Infrastructure.Ai;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

namespace FourLingo.UnitTests.Ai;

public sealed class OpenAiCompatibleConversationServiceTests : IDisposable
{
    private static readonly OpenAiCompatibleOptions Options = new()
    {
        ApiKey = "test-key",
        TimeoutSeconds = 5
    };

    private readonly RecordingChatClient _client = new();

    private readonly OpenAiRequestBudget _budget = new(TimeProvider.System, Options);

    [Fact]
    public async Task OpeningLineComesFromTheCatalogueWithoutCallingTheProvider()
    {
        var service = CreateService();

        var reply = await service.ReplyAsync(
            new ConversationRequest(ConversationScenarios.Intro, [], UserText: null),
            CancellationToken.None);

        Assert.Equal("Hi! I'm Alex. What's your name?", reply.Text);
        Assert.Null(reply.SuggestedReplies);
        Assert.Equal(0, _client.CallCount);
    }

    [Fact]
    public async Task RequestCarriesSystemPromptHistoryAndTheNewUserTextInOrder()
    {
        var service = CreateService();
        var request = new ConversationRequest(
            ConversationScenarios.Intro,
            [
                new ConversationHistoryEntry(
                    ConversationRole.Assistant,
                    "Hi! I'm Alex. What's your name?"),
                new ConversationHistoryEntry(
                    ConversationRole.User,
                    "My name is Anna")
            ],
            "I am from Belarus");

        var reply = await service.ReplyAsync(request, CancellationToken.None);

        Assert.Equal("Nice to meet you! Where are you from?", reply.Text);
        Assert.Equal(1, _client.CallCount);
        Assert.Equal(4, _client.Messages.Count);

        Assert.Equal(ChatRole.System, _client.Messages[0].Role);
        Assert.Contains("Знакомство", _client.Messages[0].Text);
        Assert.Contains("A1-A2", _client.Messages[0].Text);
        Assert.Contains("meeting the learner", _client.Messages[0].Text);
        Assert.Contains("Never write the learner's lines", _client.Messages[0].Text);
        Assert.Equal(ChatRole.Assistant, _client.Messages[1].Role);
        Assert.Equal("Hi! I'm Alex. What's your name?", _client.Messages[1].Text);
        Assert.Equal(ChatRole.User, _client.Messages[2].Role);
        Assert.Equal("My name is Anna", _client.Messages[2].Text);
        Assert.Equal(ChatRole.User, _client.Messages[3].Role);
        Assert.Equal("I am from Belarus", _client.Messages[3].Text);

        Assert.NotNull(_client.Options);
        Assert.Equal(Options.MaxOutputTokens, _client.Options.MaxOutputTokens);
        Assert.Equal(0.35f, _client.Options.Temperature);
        Assert.Equal(ReasoningEffort.None, _client.Options.Reasoning?.Effort);
    }

    [Fact]
    public async Task TrimsTheProviderReply()
    {
        _client.Reply = "  Nice to meet you! Where are you from?  ";
        var service = CreateService();

        var reply = await service.ReplyAsync(
            new ConversationRequest(
                ConversationScenarios.Intro,
                [new ConversationHistoryEntry(ConversationRole.Assistant, "Hi!")],
                "Hello"),
            CancellationToken.None);

        Assert.Equal("Nice to meet you! Where are you from?", reply.Text);
    }

    [Fact]
    public async Task EmptyProviderReplyIsRejected()
    {
        _client.Reply = "   ";
        var service = CreateService();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ReplyAsync(
                new ConversationRequest(
                    ConversationScenarios.Cafe,
                    [new ConversationHistoryEntry(ConversationRole.Assistant, "Hello")],
                    "A coffee, please."),
                CancellationToken.None));
    }

    [Fact]
    public async Task ProviderTimeoutBecomesTimeoutException()
    {
        using var client = new HangingChatClient();
        var options = new OpenAiCompatibleOptions
        {
            ApiKey = "test-key",
            TimeoutSeconds = 1
        };
        var service = new OpenAiCompatibleConversationService(
            client,
            options,
            new OpenAiRequestBudget(TimeProvider.System, options),
            NullLogger<OpenAiCompatibleConversationService>.Instance);

        await Assert.ThrowsAsync<TimeoutException>(() =>
            service.ReplyAsync(
                new ConversationRequest(
                    ConversationScenarios.Cafe,
                    [new ConversationHistoryEntry(ConversationRole.Assistant, "Hello")],
                    "A coffee, please."),
                CancellationToken.None));
    }

    [Fact]
    public async Task DailyRequestBudgetStopsFurtherProviderCalls()
    {
        using var client = new RecordingChatClient();
        var options = new OpenAiCompatibleOptions
        {
            ApiKey = "test-key",
            DailyRequestLimit = 1
        };
        var budget = new OpenAiRequestBudget(TimeProvider.System, options);
        var service = new OpenAiCompatibleConversationService(
            client,
            options,
            budget,
            NullLogger<OpenAiCompatibleConversationService>.Instance);
        var request = new ConversationRequest(
            ConversationScenarios.Cafe,
            [new ConversationHistoryEntry(ConversationRole.Assistant, "Hello")],
            "A coffee, please.");

        await service.ReplyAsync(request, CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ReplyAsync(request, CancellationToken.None));

        Assert.Equal(1, client.CallCount);
    }

    [Fact]
    public async Task CallerCancellationIsPropagatedBeforeAnyProviderCall()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var service = CreateService();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            service.ReplyAsync(
                new ConversationRequest(
                    ConversationScenarios.Cafe,
                    [new ConversationHistoryEntry(ConversationRole.Assistant, "Hello")],
                    "A coffee, please."),
                cancellation.Token));

        Assert.Equal(0, _client.CallCount);
    }

    public void Dispose() => _client.Dispose();

    private OpenAiCompatibleConversationService CreateService() =>
        new(_client, Options, _budget, NullLogger<OpenAiCompatibleConversationService>.Instance);

    private sealed class HangingChatClient : IChatClient
    {
        public async Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new ChatResponse(new ChatMessage(ChatRole.Assistant, "unreachable"));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    private sealed class RecordingChatClient : IChatClient
    {
        public int CallCount { get; private set; }

        public List<ChatMessage> Messages { get; } = [];

        public ChatOptions? Options { get; private set; }

        public string Reply { get; set; } = "Nice to meet you! Where are you from?";

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            Messages.AddRange(messages);
            Options = options;

            return Task.FromResult(
                new ChatResponse(new ChatMessage(ChatRole.Assistant, Reply)));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
