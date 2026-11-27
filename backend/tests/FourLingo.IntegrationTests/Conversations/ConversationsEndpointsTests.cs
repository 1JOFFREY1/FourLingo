using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Application.Ai;
using FourLingo.Application.Auth;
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
        object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, ConversationsUrl)
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        return await client.SendAsync(request);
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
