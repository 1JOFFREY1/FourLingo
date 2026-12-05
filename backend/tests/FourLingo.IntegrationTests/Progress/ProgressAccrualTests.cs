using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FourLingo.Application.Auth;
using FourLingo.Application.Content;
using FourLingo.Application.Progress;
using FourLingo.Domain.Progress;
using FourLingo.Infrastructure.Persistence;
using FourLingo.IntegrationTests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FourLingo.IntegrationTests.Progress;

public sealed class ProgressAccrualTests
{
    private static readonly Guid ChoiceExerciseId =
        Guid.Parse("a1000000-0000-4000-8000-000000000010");

    private static readonly Guid TranslationExerciseId =
        Guid.Parse("a1000000-0000-4000-8000-000000000011");

    private static readonly Guid MatchingExerciseId =
        Guid.Parse("a1000000-0000-4000-8000-000000000012");

    private static readonly Guid FillBlankExerciseId =
        Guid.Parse("a1000000-0000-4000-8000-000000000013");

    private static readonly Guid AudioStubExerciseId =
        Guid.Parse("a1000000-0000-4000-8000-000000000014");

    private static readonly Guid CorrectChoiceOptionId =
        Guid.Parse("a1000000-0000-4000-8000-000000000020");

    [Fact]
    public async Task CompletingAnAttemptAccruesXpAndKeepsTheResponse()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);
        await SubmitAllCorrectAsync(client, token, attempt.AttemptId);

        var response = await PostAsync(
            client,
            token,
            $"/api/v1/content/attempts/{attempt.AttemptId}/complete");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<CompleteAttemptResponse>();
        Assert.NotNull(body);
        Assert.Equal(100, body.Score);
        Assert.True(body.Passed);
        Assert.Equal(5, body.CorrectCount);

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var xpEvents = await dbContext.XpEvents
            .AsNoTracking()
            .Where(item => item.UserId == userId)
            .ToListAsync();

        var xpEvent = Assert.Single(xpEvents);
        Assert.Equal(XpEvent.LessonAttemptSource, xpEvent.Source);
        Assert.Equal(attempt.AttemptId, xpEvent.SourceId);
        // 5 exercises, perfect score: 5 * 12.
        Assert.Equal(60, xpEvent.Amount);

        var stored = await dbContext.LessonAttempts
            .AsNoTracking()
            .SingleAsync(item => item.Id == attempt.AttemptId);

        Assert.Equal(xpEvent.Amount, stored.XpEarned);
        Assert.Equal(xpEvent.CreatedAtUtc, stored.CompletedAtUtc);
    }

    [Fact]
    public async Task CompletingTwiceReturnsConflictAndCreatesNoSecondEvent()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);
        await SubmitAllCorrectAsync(client, token, attempt.AttemptId);

        var first = await PostAsync(
            client,
            token,
            $"/api/v1/content/attempts/{attempt.AttemptId}/complete");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var second = await PostAsync(
            client,
            token,
            $"/api/v1/content/attempts/{attempt.AttemptId}/complete");
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(
            ContentErrorCodes.AttemptAlreadyCompleted,
            await ReadErrorCodeAsync(second));

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var eventCount = await dbContext.XpEvents
            .CountAsync(item => item.UserId == userId);

        Assert.Equal(1, eventCount);
    }

    [Fact]
    public async Task RepeatingAPassedLessonPaysHalf()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var firstAttempt = await StartAttemptAsync(client, token);
        await SubmitAllCorrectAsync(client, token, firstAttempt.AttemptId);
        var first = await PostAsync(
            client,
            token,
            $"/api/v1/content/attempts/{firstAttempt.AttemptId}/complete");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var secondAttempt = await StartAttemptAsync(client, token);
        await SubmitAllCorrectAsync(client, token, secondAttempt.AttemptId);
        var second = await PostAsync(
            client,
            token,
            $"/api/v1/content/attempts/{secondAttempt.AttemptId}/complete");
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var amounts = await dbContext.XpEvents
            .AsNoTracking()
            .Where(item => item.UserId == userId)
            .Select(item => new { item.SourceId, item.Amount })
            .ToListAsync();

        // Both attempts accrue for the same lesson, so the amounts are matched
        // by attempt id: the first is the full price, the repeat is half.
        Assert.Equal(
            60,
            amounts.Single(item => item.SourceId == firstAttempt.AttemptId).Amount);
        Assert.Equal(
            30,
            amounts.Single(item => item.SourceId == secondAttempt.AttemptId).Amount);
        Assert.Equal(2, amounts.Count);

        var storedSecond = await dbContext.LessonAttempts
            .AsNoTracking()
            .SingleAsync(item => item.Id == secondAttempt.AttemptId);

        Assert.Equal(30, storedSecond.XpEarned);
    }

    [Fact]
    public async Task FailedAttemptPaysForCorrectAnswersOnly()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);
        await SubmitCorrectAsync(client, token, attempt.AttemptId, ChoiceExerciseId);
        await SubmitCorrectAsync(client, token, attempt.AttemptId, TranslationExerciseId);

        var response = await PostAsync(
            client,
            token,
            $"/api/v1/content/attempts/{attempt.AttemptId}/complete");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<CompleteAttemptResponse>();
        Assert.NotNull(body);
        Assert.Equal(40, body.Score);
        Assert.False(body.Passed);

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var xpEvent = await dbContext.XpEvents
            .AsNoTracking()
            .SingleAsync(item => item.UserId == userId);

        // 2 correct answers * 5.
        Assert.Equal(10, xpEvent.Amount);
    }

    [Fact]
    public async Task FirstPassedLessonGrantsAchievementsOnlyOnce()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var firstAttempt = await StartAttemptAsync(client, token);
        await SubmitAllCorrectAsync(client, token, firstAttempt.AttemptId);
        await PostAsync(
            client,
            token,
            $"/api/v1/content/attempts/{firstAttempt.AttemptId}/complete");

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var codes = await dbContext.UserAchievements
                .AsNoTracking()
                .Where(item => item.UserId == userId)
                .Select(item => item.Code)
                .OrderBy(code => code)
                .ToListAsync();

            Assert.Equal(["first_lesson", "perfect_lesson"], codes);
        }

        // A repeat pays half but must not grant the same achievements again.
        var secondAttempt = await StartAttemptAsync(client, token);
        await SubmitAllCorrectAsync(client, token, secondAttempt.AttemptId);
        await PostAsync(
            client,
            token,
            $"/api/v1/content/attempts/{secondAttempt.AttemptId}/complete");

        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verifyContext = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();

        var afterRepeat = await verifyContext.UserAchievements
            .AsNoTracking()
            .Where(item => item.UserId == userId)
            .Select(item => item.Code)
            .OrderBy(code => code)
            .ToListAsync();

        Assert.Equal(["first_lesson", "perfect_lesson"], afterRepeat);
    }

    [Fact]
    public async Task TwoCompletionsInOneLocalDayAdvanceTheStreakOnce()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var firstAttempt = await StartAttemptAsync(client, token);
        await SubmitAllCorrectAsync(client, token, firstAttempt.AttemptId);
        await PostAsync(
            client,
            token,
            $"/api/v1/content/attempts/{firstAttempt.AttemptId}/complete");

        var secondAttempt = await StartAttemptAsync(client, token);
        await SubmitAllCorrectAsync(client, token, secondAttempt.AttemptId);
        await PostAsync(
            client,
            token,
            $"/api/v1/content/attempts/{secondAttempt.AttemptId}/complete");

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var streak = await dbContext.Streaks
            .AsNoTracking()
            .SingleAsync(item => item.UserId == userId);

        // The default goal is 50 XP and the first attempt already gave 60, so
        // the local day counts once; the second completion changes nothing.
        Assert.Equal(1, streak.CurrentStreak);
        Assert.Equal(1, streak.BestStreak);
        Assert.Equal(0, streak.FreezeCount);
        Assert.NotNull(streak.LastGoalLocalDate);
    }

    [Fact]
    public async Task UnmetDailyGoalDoesNotStartAStreak()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        // A goal above what the lesson can pay: 5 exercises perfect = 60 XP.
        await SetDailyGoalAsync(factory, userId, dailyGoalXp: 500);

        var attempt = await StartAttemptAsync(client, token);
        await SubmitAllCorrectAsync(client, token, attempt.AttemptId);
        await PostAsync(
            client,
            token,
            $"/api/v1/content/attempts/{attempt.AttemptId}/complete");

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.False(await dbContext.Streaks.AnyAsync(item => item.UserId == userId));
    }

    [Fact]
    public async Task SecondAccrualForTheSameAttemptIsNotAnError()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);
        await SubmitAllCorrectAsync(client, token, attempt.AttemptId);
        await PostAsync(
            client,
            token,
            $"/api/v1/content/attempts/{attempt.AttemptId}/complete");

        // Replays the accrual of an already accrued attempt: the unique
        // (UserId, Source, SourceId) index rejects the second event, and that
        // must be reported as "nothing awarded" instead of escaping as an error.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var accrual = scope.ServiceProvider
                .GetRequiredService<IProgressAccrualService>();

            var replay = await accrual.AccrueForCompletedAttemptAsync(
                new ProgressAccrualRequest(
                    userId,
                    attempt.AttemptId,
                    ContentSeeder.DemoLessonId,
                    ExerciseCount: 5,
                    CorrectCount: 5,
                    Score: 100,
                    Passed: true,
                    CompletedAtUtc: DateTimeOffset.UtcNow,
                    TimeZoneId: null,
                    IsRepeat: false,
                    // Same 60 the original completion paid; the replay hits the
                    // unique index, so this amount is never awarded.
                    XpAmount: 60));

            Assert.Equal(0, replay.XpAwarded);
            Assert.Empty(replay.NewAchievementCodes);
        }

        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verifyContext = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(1, await verifyContext.XpEvents.CountAsync(item => item.UserId == userId));
        Assert.Equal(
            60,
            await verifyContext.XpEvents
                .Where(item => item.UserId == userId)
                .Select(item => item.Amount)
                .SingleAsync());
    }

    private static async Task SetDailyGoalAsync(
        ApiFactory factory,
        Guid userId,
        int dailyGoalXp)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await dbContext.Users.SingleAsync(item => item.Id == userId);
        user.DailyGoalXp = dailyGoalXp;
        await dbContext.SaveChangesAsync();
    }

    private static async Task<StartAttemptResponse> StartAttemptAsync(
        HttpClient client,
        string accessToken)
    {
        var response = await PostAsync(
            client,
            accessToken,
            $"/api/v1/content/lessons/{ContentSeeder.DemoLessonId}/attempts");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<StartAttemptResponse>();
        Assert.NotNull(body);

        return body;
    }

    private static async Task SubmitAllCorrectAsync(
        HttpClient client,
        string accessToken,
        Guid attemptId)
    {
        foreach (var exerciseId in new[]
                 {
                     ChoiceExerciseId,
                     TranslationExerciseId,
                     MatchingExerciseId,
                     FillBlankExerciseId,
                     AudioStubExerciseId
                 })
        {
            await SubmitCorrectAsync(client, accessToken, attemptId, exerciseId);
        }
    }

    private static Task<HttpResponseMessage> SubmitCorrectAsync(
        HttpClient client,
        string accessToken,
        Guid attemptId,
        Guid exerciseId)
    {
        object answer = exerciseId switch
        {
            var id when id == ChoiceExerciseId => new { optionId = CorrectChoiceOptionId },
            var id when id == MatchingExerciseId => new
            {
                pairs = new[]
                {
                    new { left = "hello", right = "привет" },
                    new { left = "goodbye", right = "пока" }
                }
            },
            var id when id == FillBlankExerciseId => new { text = "morning" },
            var id when id == AudioStubExerciseId => new { text = "пока" },
            _ => new { text = "hello" }
        };

        return PostJsonAsync(
            client,
            accessToken,
            $"/api/v1/content/attempts/{attemptId}/answers",
            new { exerciseId, answer });
    }

    private static Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string accessToken,
        string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        return client.SendAsync(request);
    }

    private static Task<HttpResponseMessage> PostJsonAsync(
        HttpClient client,
        string accessToken,
        string url,
        object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        return client.SendAsync(request);
    }

    private static async Task<string?> ReadErrorCodeAsync(HttpResponseMessage response)
    {
        using var problem = System.Text.Json.JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        return problem.RootElement.GetProperty("code").GetString();
    }

    private static async Task<(Guid UserId, string AccessToken)> RegisterStudentAsync(
        ApiFactory factory,
        HttpClient client)
    {
        var email = $"progress-{Guid.NewGuid():N}@example.com";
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
}
