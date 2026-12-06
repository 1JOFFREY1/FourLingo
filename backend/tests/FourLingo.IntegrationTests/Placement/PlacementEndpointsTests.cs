using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Application.Auth;
using FourLingo.Application.Placement;
using FourLingo.Domain.Content;
using FourLingo.Infrastructure.Persistence;
using FourLingo.IntegrationTests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FourLingo.IntegrationTests.Placement;

public sealed class PlacementEndpointsTests
{
    private const string Url = "/api/v1/placement-test";

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task GuestCannotTakePlacementTest()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsync(Url, content: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task QuestionModeNeedsNoBodyAndHidesCorrectAnswers()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var response = await SendJsonAsync(client, token, HttpMethod.Post, Url, body: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var raw = await response.Content.ReadAsStringAsync();
        var questions = JsonSerializer.Deserialize<PlacementQuestionsResponse>(raw, JsonOptions);

        Assert.NotNull(questions);
        Assert.Equal(15, questions.QuestionCount);
        Assert.Equal(7, questions.EstimatedMinutes);
        Assert.Equal(15, questions.Questions.Count);
        Assert.All(
            questions.Questions.GroupBy(question => question.Level),
            level => Assert.Equal(3, level.Count()));
        Assert.Equal(5, questions.Questions.Select(question => question.Level).Distinct().Count());
        Assert.All(questions.Questions, question => Assert.Equal(4, question.Options.Count));

        using var document = JsonDocument.Parse(raw);
        foreach (var question in document.RootElement.GetProperty("questions").EnumerateArray())
        {
            Assert.False(question.TryGetProperty("correctOptionId", out _));

            foreach (var option in question.GetProperty("options").EnumerateArray())
            {
                Assert.Equal(
                    ["id", "text"],
                    option.EnumerateObject().Select(property => property.Name));
            }
        }
    }

    [Fact]
    public async Task EmptyObjectAlsoReturnsQuestions()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var response = await SendJsonAsync(client, token, HttpMethod.Post, Url, new { });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var questions = await response.Content.ReadFromJsonAsync<PlacementQuestionsResponse>(JsonOptions);
        Assert.NotNull(questions);
        Assert.Equal(15, questions.Questions.Count);
    }

    [Fact]
    public async Task ResultRaisesLevelAndWritesHistory()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var response = await SubmitAsync(client, token, AnswersWith(3, 2, 1, 3, 3));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<PlacementTestResponse>(JsonOptions);
        Assert.NotNull(result);
        Assert.Equal(2, result.Level);
        Assert.Equal("A2", result.LevelCode);
        Assert.Equal(1, result.PreviousLevel);
        Assert.True(result.LevelRaised);
        Assert.Equal(12, result.CorrectCount);
        Assert.Equal(15, result.QuestionCount);
        Assert.Equal(
            [
                new PlacementLevelResult(1, 3, true),
                new PlacementLevelResult(2, 2, true),
                new PlacementLevelResult(3, 1, false),
                new PlacementLevelResult(4, 3, true),
                new PlacementLevelResult(5, 3, true)
            ],
            result.PerLevel);
        // The seed has only A1 content, so an A2 start module is absent (§3.2).
        Assert.Null(result.StartModuleId);

        await WithDbContextAsync(factory, async dbContext =>
        {
            var user = await dbContext.Users
                .AsNoTracking()
                .SingleAsync(item => item.Id == userId);
            Assert.Equal(2, user.Level);

            var history = await dbContext.PlacementTestResults
                .AsNoTracking()
                .SingleAsync(item => item.UserId == userId);

            Assert.Equal(12, history.CorrectCount);
            Assert.Equal(15, history.QuestionCount);
            Assert.Equal(2, history.ComputedLevel);
            Assert.Equal(2, history.AppliedLevel);
            Assert.Equal(result.TakenAtUtc, history.TakenAtUtc);
        });
    }

    [Fact]
    public async Task WorseRepeatDoesNotLowerTheAppliedLevel()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var first = await SubmitAsync(client, token, AnswersWith(3, 2, 1, 3, 3));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var second = await SubmitAsync(client, token, AnswersWith(1, 3, 3, 3, 3));
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var result = await second.Content.ReadFromJsonAsync<PlacementTestResponse>(JsonOptions);
        Assert.NotNull(result);
        Assert.Equal(13, result.CorrectCount);
        Assert.Equal(2, result.Level);
        Assert.Equal(2, result.PreviousLevel);
        Assert.False(result.LevelRaised);

        await WithDbContextAsync(factory, async dbContext =>
        {
            var user = await dbContext.Users
                .AsNoTracking()
                .SingleAsync(item => item.Id == userId);
            Assert.Equal(2, user.Level);

            var history = await dbContext.PlacementTestResults
                .AsNoTracking()
                .Where(item => item.UserId == userId)
                .ToListAsync();

            Assert.Equal(2, history.Count);
            Assert.Equal(2, history.Single(item => item.ComputedLevel == 2).AppliedLevel);
            Assert.Equal(2, history.Single(item => item.ComputedLevel == 1).AppliedLevel);
        });
    }

    [Fact]
    public async Task EmptyAnswersReturnPlacementSpecificError()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var response = await SendJsonAsync(
            client,
            token,
            HttpMethod.Post,
            Url,
            new { answers = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            PlacementErrorCodes.AnswersInvalid,
            await ReadErrorCodeAsync(response));
    }

    [Theory]
    [InlineData("pt-unknown", "a")]
    [InlineData("pt-a1-1", "z")]
    public async Task UnknownQuestionOrOptionReturnsPlacementSpecificError(
        string questionId,
        string optionId)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var response = await SendJsonAsync(
            client,
            token,
            HttpMethod.Post,
            Url,
            new { answers = new[] { new { questionId, optionId } } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            PlacementErrorCodes.AnswersInvalid,
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task DuplicateQuestionIdReturnsPlacementSpecificError()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var response = await SendJsonAsync(
            client,
            token,
            HttpMethod.Post,
            Url,
            new
            {
                answers = new[]
                {
                    new { questionId = "pt-a1-1", optionId = "a" },
                    new { questionId = "pt-a1-1", optionId = "b" }
                }
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            PlacementErrorCodes.AnswersInvalid,
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task StartModuleIsTheFirstUncompletedPublishedModule()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var before = await SubmitAsync(client, token, AnswersWith(1, 0, 0, 0, 0));
        var beforeResult = await before.Content.ReadFromJsonAsync<PlacementTestResponse>(JsonOptions);

        Assert.NotNull(beforeResult);
        Assert.Equal(1, beforeResult.Level);
        Assert.Equal(ContentSeeder.DemoModuleId, beforeResult.StartModuleId);

        await WithDbContextAsync(factory, async dbContext =>
        {
            var now = DateTimeOffset.UtcNow;
            dbContext.LessonAttempts.Add(new LessonAttempt
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                LessonId = ContentSeeder.DemoLessonId,
                StartedAtUtc = now.AddMinutes(-10),
                CompletedAtUtc = now.AddMinutes(-8),
                CorrectCount = 5,
                Score = 100,
                Passed = true
            });
            await dbContext.SaveChangesAsync();
        });

        var after = await SubmitAsync(client, token, AnswersWith(1, 0, 0, 0, 0));
        var afterResult = await after.Content.ReadFromJsonAsync<PlacementTestResponse>(JsonOptions);

        Assert.NotNull(afterResult);
        Assert.Equal(ContentSeeder.IntroductionsModuleId, afterResult.StartModuleId);
    }

    private static Task<HttpResponseMessage> SubmitAsync(
        HttpClient client,
        string accessToken,
        IReadOnlyList<PlacementAnswer> answers) =>
        SendJsonAsync(
            client,
            accessToken,
            HttpMethod.Post,
            Url,
            new
            {
                answers = answers.Select(answer => new
                {
                    questionId = answer.QuestionId,
                    optionId = answer.OptionId
                })
            });

    /// <summary>Explicit complete answer set; N correct answers per level.</summary>
    private static List<PlacementAnswer> AnswersWith(
        int a1,
        int a2,
        int b1,
        int b2,
        int c1)
    {
        var correctByLevel = new[] { a1, a2, b1, b2, c1 };
        var answers = new List<PlacementAnswer>();

        foreach (var group in PlacementQuestionBank.All.GroupBy(question => question.Level))
        {
            var correctCount = correctByLevel[group.Key - 1];
            var index = 0;

            foreach (var question in group)
            {
                var optionId = index < correctCount
                    ? question.CorrectOptionId
                    : question.Options
                        .First(option => !string.Equals(
                            option.Id,
                            question.CorrectOptionId,
                            StringComparison.Ordinal))
                        .Id;

                answers.Add(new PlacementAnswer(question.Id, optionId));
                index++;
            }
        }

        return answers;
    }

    private static Task<HttpResponseMessage> SendJsonAsync(
        HttpClient client,
        string accessToken,
        HttpMethod method,
        string url,
        object? body)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return client.SendAsync(request);
    }

    private static async Task WithDbContextAsync(
        ApiFactory factory,
        Func<AppDbContext, Task> action)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await action(dbContext);
    }

    private static async Task<(Guid UserId, string AccessToken)> RegisterStudentAsync(
        ApiFactory factory,
        HttpClient client)
    {
        var email = $"placement-{Guid.NewGuid():N}@example.com";
        const string password = "Passw0rd123";

        var register = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email, password, displayName = "Студент" });

        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var body = await register.Content.ReadFromJsonAsync<RegisterResponse>();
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

        var loginBody = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(loginBody);

        return (body.UserId, loginBody.AccessToken);
    }

    private static async Task<string?> ReadErrorCodeAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        return problem.RootElement.GetProperty("code").GetString();
    }
}