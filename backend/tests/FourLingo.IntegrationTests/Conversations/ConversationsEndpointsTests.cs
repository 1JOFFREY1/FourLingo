using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Application.Ai;
using FourLingo.Application.Auth;
using FourLingo.Application.Content;
using FourLingo.Domain.Conversations;
using FourLingo.Infrastructure.Persistence;
using FourLingo.IntegrationTests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FourLingo.IntegrationTests.Conversations;

public sealed class ConversationsEndpointsTests
{
    private const string ConversationsUrl = "/api/v1/conversations";

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task GuestCannotCreateConversation()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            ConversationsUrl,
            new { scenario = ConversationScenarios.Cafe });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task UnknownScenarioReturnsScenarioInvalid()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var response = await PostAsync(client, token, new { scenario = "unknown" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            ConversationErrorCodes.ScenarioInvalid,
            await ReadErrorCodeAsync(response));
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task EmptyObjectReturnsScenarioInvalid()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var response = await PostAsync(client, token, new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            ConversationErrorCodes.ScenarioInvalid,
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task MissingBodyReturnsScenarioInvalid()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var request = new HttpRequestMessage(HttpMethod.Post, ConversationsUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            ConversationErrorCodes.ScenarioInvalid,
            await ReadErrorCodeAsync(response));
    }

    [Theory]
    [InlineData(ConversationScenarios.Intro, "Знакомство", "Hi! I'm Alex. What's your name?")]
    [InlineData(ConversationScenarios.Cafe, "В кафе", "Good afternoon! What can I get you?")]
    [InlineData(ConversationScenarios.Airport, "В аэропорту", "Hello! May I see your passport, please?")]
    [InlineData(ConversationScenarios.Interview, "Собеседование", "Good morning! Tell me a little about yourself.")]
    public async Task CreationReturnsTheDocumentedSession(
        string scenario,
        string title,
        string openingLine)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var response = await PostAsync(client, token, new { scenario });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        var conversationId = root.GetProperty("id").GetGuid();

        Assert.NotEqual(Guid.Empty, conversationId);
        Assert.Equal(scenario, root.GetProperty("scenario").GetString());
        Assert.Equal(title, root.GetProperty("title").GetString());

        var createdAt = root.GetProperty("createdAtUtc").GetDateTimeOffset();
        Assert.True(createdAt > DateTimeOffset.MinValue);

        Assert.Equal(
            ConversationQuota.MessagesPerDay,
            root.GetProperty("messageLimitPerDay").GetInt32());
        Assert.Equal(
            ConversationQuota.MessagesPerDay,
            root.GetProperty("messagesRemainingToday").GetInt32());

        var message = Assert.Single(root.GetProperty("messages").EnumerateArray());

        Assert.NotEqual(Guid.Empty, message.GetProperty("id").GetGuid());
        Assert.Equal(1, message.GetProperty("sequence").GetInt32());
        Assert.Equal(ConversationRoles.Assistant, message.GetProperty("role").GetString());
        Assert.Equal(openingLine, message.GetProperty("text").GetString());
        Assert.Equal(
            createdAt,
            message.GetProperty("createdAtUtc").GetDateTimeOffset());

        var location = response.Headers.Location;
        Assert.NotNull(location);
        Assert.True(
            location.OriginalString.EndsWith(
                $"/{conversationId}",
                StringComparison.OrdinalIgnoreCase),
            $"Location '{location}' must point at the created session.");

        // The opening line is stored, not only echoed in the response.
        await WithDbContextAsync(factory, async dbContext =>
        {
            var conversation = await dbContext.Conversations
                .Include(item => item.Messages)
                .SingleAsync(item => item.Id == conversationId);

            Assert.Equal(userId, conversation.UserId);
            Assert.Equal(scenario, conversation.ScenarioCode);

            var stored = Assert.Single(conversation.Messages);

            Assert.Equal(1, stored.Sequence);
            Assert.Equal(ConversationRole.Assistant, stored.Role);
            Assert.Equal(openingLine, stored.Text);
        });
    }

    [Fact]
    public async Task OpeningLinesDoNotConsumeTheQuota()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        for (var index = 0; index < 3; index++)
        {
            var response = await PostAsync(
                client,
                token,
                new { scenario = ConversationScenarios.Intro });

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            using var document = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync());

            Assert.Equal(
                ConversationQuota.MessagesPerDay,
                document.RootElement.GetProperty("messagesRemainingToday").GetInt32());
        }
    }

    [Theory]
    [InlineData(0, 50)]
    [InlineData(49, 1)]
    [InlineData(50, 0)]
    [InlineData(51, 0)]
    public async Task RemainingQuotaCountsUserMessagesAcrossSessions(
        int usedMessages,
        int expectedRemaining)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        await SeedUserMessagesAsync(
            factory,
            userId,
            usedMessages,
            DateTimeOffset.UtcNow);

        var response = await PostAsync(
            client,
            token,
            new { scenario = ConversationScenarios.Cafe });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        Assert.Equal(
            expectedRemaining,
            root.GetProperty("messagesRemainingToday").GetInt32());
        Assert.Equal(
            ConversationQuota.MessagesPerDay,
            root.GetProperty("messageLimitPerDay").GetInt32());
        Assert.Equal(1, root.GetProperty("messages").GetArrayLength());
    }

    [Fact]
    public async Task PreviousDayMessagesDoNotConsumeTodayQuota()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        // The profile has no time zone, so the local day is UTC; yesterday is
        // outside the window whatever the clock time is.
        await SeedUserMessagesAsync(
            factory,
            userId,
            ConversationQuota.MessagesPerDay,
            DateTimeOffset.UtcNow.AddDays(-1));

        var response = await PostAsync(
            client,
            token,
            new { scenario = ConversationScenarios.Cafe });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(
            ConversationQuota.MessagesPerDay,
            document.RootElement.GetProperty("messagesRemainingToday").GetInt32());
    }

    [Fact]
    public async Task GuestCannotReadOrSendMessages()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var conversationId = Guid.NewGuid();

        var get = await client.GetAsync($"{ConversationsUrl}/{conversationId}");
        var send = await client.PostAsJsonAsync(
            $"{ConversationsUrl}/{conversationId}/messages",
            new { text = "Hello" });

        Assert.Equal(HttpStatusCode.Unauthorized, get.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, send.StatusCode);
    }

    [Fact]
    public async Task SendMessageStoresTrimmedPairAndHistoryReturnsSequenceOrder()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);
        var conversation = await CreateConversationAsync(client, token);

        var first = await SendMessageAsync(
            client,
            token,
            conversation.Id,
            "  A coffee, please.  ");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var firstBody = await first.Content
            .ReadFromJsonAsync<SendMessageResponse>(JsonOptions);
        Assert.NotNull(firstBody);

        Assert.Equal(2, firstBody.UserMessage.Sequence);
        Assert.Equal(ConversationRoles.User, firstBody.UserMessage.Role);
        Assert.Equal("A coffee, please.", firstBody.UserMessage.Text);
        Assert.Equal(3, firstBody.AssistantMessage.Sequence);
        Assert.Equal(ConversationRoles.Assistant, firstBody.AssistantMessage.Role);
        Assert.Equal(
            "Sure! Would you like milk or sugar?",
            firstBody.AssistantMessage.Text);
        Assert.Equal(
            ConversationQuota.MessagesPerDay - 1,
            firstBody.MessagesRemainingToday);
        Assert.False(firstBody.LimitReached);

        var second = await SendMessageAsync(
            client,
            token,
            conversation.Id,
            "Another one, please.");

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var secondBody = await second.Content
            .ReadFromJsonAsync<SendMessageResponse>(JsonOptions);
        Assert.NotNull(secondBody);

        Assert.Equal(4, secondBody.UserMessage.Sequence);
        Assert.Equal(5, secondBody.AssistantMessage.Sequence);
        Assert.Equal(
            ConversationQuota.MessagesPerDay - 2,
            secondBody.MessagesRemainingToday);
        Assert.False(secondBody.LimitReached);

        var historyResponse = await GetConversationAsync(client, token, conversation.Id);

        Assert.Equal(HttpStatusCode.OK, historyResponse.StatusCode);

        var history = await historyResponse.Content
            .ReadFromJsonAsync<ConversationResponse>(JsonOptions);
        Assert.NotNull(history);

        Assert.Equal([1, 2, 3, 4, 5], history.Messages.Select(message => message.Sequence));
        Assert.Equal(
            [
                ConversationRoles.Assistant,
                ConversationRoles.User,
                ConversationRoles.Assistant,
                ConversationRoles.User,
                ConversationRoles.Assistant
            ],
            history.Messages.Select(message => message.Role));
        Assert.Equal("A coffee, please.", history.Messages[1].Text);
        Assert.Equal("Another one, please.", history.Messages[3].Text);
        Assert.Equal("В кафе", history.Title);
        Assert.Equal(
            ConversationQuota.MessagesPerDay - 2,
            history.MessagesRemainingToday);
    }

    [Fact]
    public async Task RepeatedTextCreatesANewMessagePair()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);
        var conversation = await CreateConversationAsync(client, token);

        var first = await SendMessageAsync(client, token, conversation.Id, "Hello");
        var second = await SendMessageAsync(client, token, conversation.Id, "Hello");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var secondBody = await second.Content
            .ReadFromJsonAsync<SendMessageResponse>(JsonOptions);
        Assert.NotNull(secondBody);
        Assert.Equal(4, secondBody.UserMessage.Sequence);
        Assert.Equal(5, secondBody.AssistantMessage.Sequence);
        Assert.Equal("Hello", secondBody.UserMessage.Text);

        var historyResponse = await GetConversationAsync(client, token, conversation.Id);
        var history = await historyResponse.Content
            .ReadFromJsonAsync<ConversationResponse>(JsonOptions);
        Assert.NotNull(history);

        Assert.Equal(5, history.Messages.Count);
        Assert.Equal(
            2,
            history.Messages.Count(message =>
                message.Role == ConversationRoles.User &&
                message.Text == "Hello"));
    }

    [Fact]
    public async Task ParallelMessagesAreStoredAsConsecutiveUniquePairs()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);
        var conversation = await CreateConversationAsync(client, token);

        // Both requests read the same history max before either writes. The
        // unique (ConversationId, Sequence) index rejects the loser's pair, so
        // it re-reads the max and retries instead of returning 500 (C2).
        var responses = await Task.WhenAll(
            SendMessageAsync(client, token, conversation.Id, "A coffee, please."),
            SendMessageAsync(client, token, conversation.Id, "And a croissant."));

        Assert.All(
            responses,
            response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));

        var bodies = new List<SendMessageResponse>();
        foreach (var response in responses)
        {
            var body = await response.Content
                .ReadFromJsonAsync<SendMessageResponse>(JsonOptions);
            Assert.NotNull(body);
            bodies.Add(body);
        }

        // Both pairs are stored, so the quota is spent twice. Which response
        // observes 49 and which observes 48 is not fixed by the race.
        Assert.Equal(
            [ConversationQuota.MessagesPerDay - 1, ConversationQuota.MessagesPerDay - 2],
            bodies
                .Select(body => body.MessagesRemainingToday)
                .OrderByDescending(remaining => remaining));

        using (var scope = factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stored = await dbContext.ConversationMessages
                .AsNoTracking()
                .Where(message => message.ConversationId == conversation.Id)
                .OrderBy(message => message.Sequence)
                .ToListAsync();

            Assert.Equal(5, stored.Count);
            Assert.Equal([1, 2, 3, 4, 5], stored.Select(message => message.Sequence));
            Assert.Equal(
                [
                    ConversationRole.Assistant,
                    ConversationRole.User,
                    ConversationRole.Assistant,
                    ConversationRole.User,
                    ConversationRole.Assistant
                ],
                stored.Select(message => message.Role));
        }

        var historyResponse = await GetConversationAsync(client, token, conversation.Id);
        Assert.Equal(HttpStatusCode.OK, historyResponse.StatusCode);

        var history = await historyResponse.Content
            .ReadFromJsonAsync<ConversationResponse>(JsonOptions);
        Assert.NotNull(history);

        Assert.Equal(5, history.Messages.Count);
        Assert.Equal([1, 2, 3, 4, 5], history.Messages.Select(message => message.Sequence));
        Assert.Equal(
            2,
            history.Messages.Count(message => message.Role == ConversationRoles.User));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task BlankTextReturnsValidationError(string? text)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);
        var conversation = await CreateConversationAsync(client, token);

        var response = await SendMessageAsync(client, token, conversation.Id, text);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            ContentErrorCodes.ValidationError,
            await ReadErrorCodeAsync(response));
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(1, await CountMessagesAsync(factory, conversation.Id));
    }

    [Fact]
    public async Task TextLengthBoundaryIsOneToFiveHundred()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);
        var conversation = await CreateConversationAsync(client, token);

        var tooLong = await SendMessageAsync(
            client,
            token,
            conversation.Id,
            new string('a', ConversationTextRules.MaxLength + 1));

        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal(
            ContentErrorCodes.ValidationError,
            await ReadErrorCodeAsync(tooLong));
        Assert.Equal(1, await CountMessagesAsync(factory, conversation.Id));

        var atLimit = new string('a', ConversationTextRules.MaxLength);
        var accepted = await SendMessageAsync(client, token, conversation.Id, atLimit);

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);

        var body = await accepted.Content
            .ReadFromJsonAsync<SendMessageResponse>(JsonOptions);
        Assert.NotNull(body);
        Assert.Equal(ConversationTextRules.MaxLength, body.UserMessage.Text.Length);
    }

    [Fact]
    public async Task ForeignOrUnknownConversationReturnsNotFound()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, ownerToken) = await RegisterStudentAsync(factory, client);
        var conversation = await CreateConversationAsync(client, ownerToken);
        var (_, foreignToken) = await RegisterStudentAsync(factory, client);

        var foreignGet = await GetConversationAsync(client, foreignToken, conversation.Id);
        var foreignSend = await SendMessageAsync(
            client,
            foreignToken,
            conversation.Id,
            "Hello");
        var missingGet = await GetConversationAsync(client, ownerToken, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, foreignGet.StatusCode);
        Assert.Equal(
            ConversationErrorCodes.NotFound,
            await ReadErrorCodeAsync(foreignGet));
        Assert.Equal(
            "application/problem+json",
            foreignGet.Content.Headers.ContentType?.MediaType);

        Assert.Equal(HttpStatusCode.NotFound, foreignSend.StatusCode);
        Assert.Equal(
            ConversationErrorCodes.NotFound,
            await ReadErrorCodeAsync(foreignSend));

        Assert.Equal(HttpStatusCode.NotFound, missingGet.StatusCode);
        Assert.Equal(
            ConversationErrorCodes.NotFound,
            await ReadErrorCodeAsync(missingGet));

        // A foreign send must not append anything to the owner's session.
        Assert.Equal(1, await CountMessagesAsync(factory, conversation.Id));
    }

    [Fact]
    public async Task SharedQuotaIsReportedAsLimitReachedAfterSending()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);
        var conversation = await CreateConversationAsync(client, token);

        // One message is left today, and it is spent in another session.
        await SeedUserMessagesAsync(
            factory,
            userId,
            ConversationQuota.MessagesPerDay - 1,
            DateTimeOffset.UtcNow);

        var response = await SendMessageAsync(client, token, conversation.Id, "Hello");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content
            .ReadFromJsonAsync<SendMessageResponse>(JsonOptions);
        Assert.NotNull(body);

        Assert.Equal(2, body.UserMessage.Sequence);
        Assert.Equal(3, body.AssistantMessage.Sequence);
        Assert.Equal(0, body.MessagesRemainingToday);
        Assert.True(body.LimitReached);
    }

    [Fact]
    public async Task ExhaustedQuotaReturns429WithoutWritingAndNewSessionIsStillCreated()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        await SeedUserMessagesAsync(
            factory,
            userId,
            ConversationQuota.MessagesPerDay,
            DateTimeOffset.UtcNow);

        // §6.6: an opening line spends nothing, so creation stays allowed.
        var conversation = await CreateConversationAsync(client, token);
        Assert.Equal(0, conversation.MessagesRemainingToday);

        var response = await SendMessageAsync(client, token, conversation.Id, "Hello");

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var problem = document.RootElement;

        Assert.Equal(ConversationErrorCodes.LimitReached, problem.GetProperty("code").GetString());
        Assert.Equal("Слишком много запросов", problem.GetProperty("title").GetString());
        Assert.Equal(429, problem.GetProperty("status").GetInt32());
        Assert.Contains("rfc6585", problem.GetProperty("type").GetString(), StringComparison.Ordinal);

        var bodySeconds = problem.GetProperty("retryAfterSeconds").GetInt32();
        Assert.True(bodySeconds > 0);

        Assert.True(response.Headers.TryGetValues("Retry-After", out var retryAfterValues));
        var headerSeconds = int.Parse(
            Assert.Single(retryAfterValues),
            CultureInfo.InvariantCulture);

        Assert.Equal(headerSeconds, bodySeconds);

        // The 429 happens before the provider and before any write.
        Assert.Equal(1, await CountMessagesAsync(factory, conversation.Id));

        var secondConversation = await CreateConversationAsync(client, token);
        Assert.Equal(0, secondConversation.MessagesRemainingToday);

        var secondSend = await SendMessageAsync(
            client,
            token,
            secondConversation.Id,
            "Hello");

        Assert.Equal(HttpStatusCode.TooManyRequests, secondSend.StatusCode);
        Assert.Equal(1, await CountMessagesAsync(factory, secondConversation.Id));
    }

    [Fact]
    public async Task ExhaustedQuotaDetailReportsTheRealUsedCount()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        // One over the limit is reachable when parallel sends both pass the
        // shared quota read. The 429 detail must name what is actually stored
        // instead of repeating the limit as the used count.
        await SeedUserMessagesAsync(
            factory,
            userId,
            ConversationQuota.MessagesPerDay + 1,
            DateTimeOffset.UtcNow);

        var conversation = await CreateConversationAsync(client, token);
        var response = await SendMessageAsync(client, token, conversation.Id, "Hello");

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(
            $"Дневной лимит сообщений исчерпан: {ConversationQuota.MessagesPerDay + 1} из {ConversationQuota.MessagesPerDay}",
            document.RootElement.GetProperty("detail").GetString());
    }

    /// <summary>
    /// Seeds one session of another scenario with <paramref name="count"/> user
    /// messages: the daily quota is shared across sessions, so these messages
    /// must be visible to a newly created session.
    /// </summary>
    private static async Task SeedUserMessagesAsync(
        ApiFactory factory,
        Guid userId,
        int count,
        DateTimeOffset createdAt)
    {
        await WithDbContextAsync(factory, async dbContext =>
        {
            var conversation = new Conversation
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                ScenarioCode = ConversationScenarios.Interview,
                CreatedAtUtc = createdAt
            };

            for (var sequence = 1; sequence <= count; sequence++)
            {
                conversation.Messages.Add(new ConversationMessage
                {
                    Id = Guid.NewGuid(),
                    ConversationId = conversation.Id,
                    Sequence = sequence,
                    Role = ConversationRole.User,
                    Text = $"message {sequence}",
                    CreatedAtUtc = createdAt
                });
            }

            dbContext.Conversations.Add(conversation);
            await dbContext.SaveChangesAsync();
        });
    }

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string accessToken,
        object body,
        string? url = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url ?? ConversationsUrl)
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        return await client.SendAsync(request);
    }

    private static async Task<ConversationResponse> CreateConversationAsync(
        HttpClient client,
        string accessToken,
        string scenario = ConversationScenarios.Cafe)
    {
        var response = await PostAsync(client, accessToken, new { scenario });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var conversation = await response.Content
            .ReadFromJsonAsync<ConversationResponse>(JsonOptions);
        Assert.NotNull(conversation);

        return conversation;
    }

    private static Task<HttpResponseMessage> SendMessageAsync(
        HttpClient client,
        string accessToken,
        Guid conversationId,
        string? text) =>
        PostAsync(
            client,
            accessToken,
            new { text },
            $"{ConversationsUrl}/{conversationId}/messages");

    private static async Task<HttpResponseMessage> GetConversationAsync(
        HttpClient client,
        string accessToken,
        Guid conversationId)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"{ConversationsUrl}/{conversationId}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        return await client.SendAsync(request);
    }

    private static async Task<int> CountMessagesAsync(
        ApiFactory factory,
        Guid conversationId)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await dbContext.ConversationMessages
            .CountAsync(message => message.ConversationId == conversationId);
    }

    private static async Task<string?> ReadErrorCodeAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        return problem.RootElement.GetProperty("code").GetString();
    }

    private static async Task WithDbContextAsync(
        ApiFactory factory,
        Func<AppDbContext, Task> action)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await action(dbContext);
    }

    private static async Task<(Guid UserId, string AccessToken)> RegisterStudentAsync(
        ApiFactory factory,
        HttpClient client)
    {
        var email = $"conversations-{Guid.NewGuid():N}@example.com";
        const string password = "Passw0rd123";

        var register = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email, password, displayName = "Студент" });

        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var body = await register.Content.ReadFromJsonAsync<RegisterResponse>(JsonOptions);
        Assert.NotNull(body);

        var message = factory.EmailSender.Sent.Single(item => item.UserId == body.UserId);
        var confirm = await client.PostAsJsonAsync(
            "/api/v1/auth/confirm-email",
            new { userId = message.UserId, token = message.Token });

        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);

        var login = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email, password });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var loginBody = await login.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions);
        Assert.NotNull(loginBody);

        return (body.UserId, loginBody.AccessToken);
    }
}
