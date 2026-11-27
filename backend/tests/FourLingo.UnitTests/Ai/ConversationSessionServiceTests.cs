using FourLingo.Application.Ai;
using FourLingo.Application.Content;
using FourLingo.Domain.Conversations;
using FourLingo.Infrastructure.Conversations;
using FourLingo.Infrastructure.Identity;
using FourLingo.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.UnitTests.Ai;

public sealed class ConversationSessionServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid UserId =
        Guid.Parse("c1000000-0000-4000-8000-000000000001");

    [Fact]
    public async Task HistoryIsLimitedToTheLastTwentyMessages()
    {
        var provider = new RecordingConversationService();
        await using var harness = await CreateHarnessAsync(provider);
        var conversation = await SeedConversationAsync(
            harness.DbContext,
            messageCount: 25,
            roleSelector: sequence => sequence % 2 == 0
                ? ConversationRole.User
                : ConversationRole.Assistant);

        var result = await harness.Service.SendMessageAsync(
            UserId,
            conversation.Id,
            "  hello  ");

        Assert.True(result.Succeeded);

        var request = Assert.IsType<ConversationRequest>(provider.LastRequest);
        Assert.Equal(20, request.History.Count);
        Assert.Equal("message 6", request.History[0].Text);
        Assert.Equal("message 25", request.History[^1].Text);
        Assert.Equal("hello", request.UserText);
        Assert.Equal(ConversationScenarios.Cafe, request.Scenario);

        var value = Assert.IsType<SendMessageResponse>(result.Value);
        Assert.Equal(26, value.UserMessage.Sequence);
        Assert.Equal(27, value.AssistantMessage.Sequence);
        Assert.Equal(ConversationRoles.User, value.UserMessage.Role);
        Assert.Equal(ConversationRoles.Assistant, value.AssistantMessage.Role);
        Assert.Equal("hello", value.UserMessage.Text);
    }

    [Fact]
    public async Task ProviderIsNotCalledWhenQuotaIsExhausted()
    {
        var provider = new RecordingConversationService();
        await using var harness = await CreateHarnessAsync(provider);
        var conversation = await SeedConversationAsync(
            harness.DbContext,
            ConversationQuota.MessagesPerDay);

        var result = await harness.Service.SendMessageAsync(
            UserId,
            conversation.Id,
            "hello");

        Assert.False(result.Succeeded);
        Assert.Equal(ConversationErrorCodes.LimitReached, result.ErrorCode);
        Assert.Equal(43200, result.RetryAfterSeconds);
        Assert.Equal(0, provider.Calls);
        Assert.Equal(
            ConversationQuota.MessagesPerDay,
            await harness.DbContext.ConversationMessages.CountAsync());
    }

    [Fact]
    public async Task ProviderFailureReturnsAiUnavailableWithoutWriting()
    {
        var provider = new ThrowingConversationService();
        await using var harness = await CreateHarnessAsync(provider);
        var conversation = await SeedConversationAsync(
            harness.DbContext,
            messageCount: 1,
            roleSelector: _ => ConversationRole.Assistant);

        var result = await harness.Service.SendMessageAsync(
            UserId,
            conversation.Id,
            "hello");

        Assert.False(result.Succeeded);
        Assert.Equal(ConversationErrorCodes.AiUnavailable, result.ErrorCode);
        Assert.Equal(1, provider.Calls);
        Assert.Equal(1, await harness.DbContext.ConversationMessages.CountAsync());
    }

    [Fact]
    public async Task UnknownOrForeignConversationIsNotFound()
    {
        var provider = new RecordingConversationService();
        await using var harness = await CreateHarnessAsync(provider);
        var conversation = await SeedConversationAsync(harness.DbContext, messageCount: 1);

        var foreign = await harness.Service.SendMessageAsync(
            Guid.NewGuid(),
            conversation.Id,
            "hello");
        var missing = await harness.Service.SendMessageAsync(
            UserId,
            Guid.NewGuid(),
            "hello");

        Assert.Equal(ConversationErrorCodes.NotFound, foreign.ErrorCode);
        Assert.Equal(ConversationErrorCodes.NotFound, missing.ErrorCode);
        Assert.Equal(0, provider.Calls);
    }

    [Fact]
    public async Task InvalidTextReturnsValidationErrorWithoutCallingTheProvider()
    {
        var provider = new RecordingConversationService();
        await using var harness = await CreateHarnessAsync(provider);
        var conversation = await SeedConversationAsync(harness.DbContext, messageCount: 1);

        var result = await harness.Service.SendMessageAsync(
            UserId,
            conversation.Id,
            "   ");

        Assert.False(result.Succeeded);
        Assert.Equal(ContentErrorCodes.ValidationError, result.ErrorCode);
        Assert.Equal(0, provider.Calls);
    }

    [Fact]
    public async Task GetAsyncReturnsSequenceOrderAndTheUsersQuota()
    {
        var provider = new RecordingConversationService();
        await using var harness = await CreateHarnessAsync(provider);
        var conversation = await SeedConversationAsync(
            harness.DbContext,
            messageCount: 3,
            roleSelector: sequence => sequence == 2
                ? ConversationRole.User
                : ConversationRole.Assistant);

        var response = await harness.Service.GetAsync(UserId, conversation.Id);

        var value = Assert.IsType<ConversationResponse>(response);
        Assert.Equal("В кафе", value.Title);
        Assert.Equal([1, 2, 3], value.Messages.Select(message => message.Sequence));
        Assert.Equal(
            ConversationQuota.MessagesPerDay - 1,
            value.MessagesRemainingToday);
        Assert.Equal(ConversationQuota.MessagesPerDay, value.MessageLimitPerDay);
    }

    [Fact]
    public async Task GetAsyncHidesForeignConversations()
    {
        var provider = new RecordingConversationService();
        await using var harness = await CreateHarnessAsync(provider);
        var conversation = await SeedConversationAsync(harness.DbContext, messageCount: 1);

        var response = await harness.Service.GetAsync(Guid.NewGuid(), conversation.Id);

        Assert.Null(response);
    }

    private static async Task<TestHarness> CreateHarnessAsync(
        IConversationService provider)
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        var dbContext = new AppDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();

        dbContext.Users.Add(new AppUser
        {
            Id = UserId,
            UserName = "student",
            NormalizedUserName = "STUDENT",
            Email = "student@example.com",
            NormalizedEmail = "STUDENT@EXAMPLE.COM",
            EmailConfirmed = true
        });
        await dbContext.SaveChangesAsync();

        return new TestHarness(
            connection,
            dbContext,
            new ConversationSessionService(
                dbContext,
                provider,
                new FixedTimeProvider(Now)));
    }

    private static async Task<Conversation> SeedConversationAsync(
        AppDbContext dbContext,
        int messageCount,
        Func<int, ConversationRole>? roleSelector = null)
    {
        var conversation = new Conversation
        {
            Id = Guid.NewGuid(),
            UserId = UserId,
            ScenarioCode = ConversationScenarios.Cafe,
            CreatedAtUtc = Now
        };

        for (var sequence = 1; sequence <= messageCount; sequence++)
        {
            conversation.Messages.Add(new ConversationMessage
            {
                Id = Guid.NewGuid(),
                ConversationId = conversation.Id,
                Sequence = sequence,
                Role = roleSelector?.Invoke(sequence) ?? ConversationRole.User,
                Text = $"message {sequence}",
                CreatedAtUtc = Now
            });
        }

        dbContext.Conversations.Add(conversation);
        await dbContext.SaveChangesAsync();

        return conversation;
    }

    private sealed class TestHarness(
        SqliteConnection connection,
        AppDbContext dbContext,
        ConversationSessionService service) : IAsyncDisposable
    {
        public AppDbContext DbContext { get; } = dbContext;

        public ConversationSessionService Service { get; } = service;

        public async ValueTask DisposeAsync()
        {
            await DbContext.DisposeAsync();
            await connection.DisposeAsync();
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class RecordingConversationService : IConversationService
    {
        public int Calls { get; private set; }

        public ConversationRequest? LastRequest { get; private set; }

        public Task<ConversationReply> ReplyAsync(
            ConversationRequest request,
            CancellationToken cancellationToken)
        {
            Calls++;
            LastRequest = request;

            return Task.FromResult(new ConversationReply(
                "Sure! Would you like milk or sugar?",
                SuggestedReplies: null));
        }
    }

    private sealed class ThrowingConversationService : IConversationService
    {
        public int Calls { get; private set; }

        public Task<ConversationReply> ReplyAsync(
            ConversationRequest request,
            CancellationToken cancellationToken)
        {
            Calls++;
            throw new InvalidOperationException("Provider failure.");
        }
    }
}
