using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Application.Auth;
using FourLingo.Application.Content;
using FourLingo.Application.Progress;
using FourLingo.Domain.Progress;
using FourLingo.Infrastructure.Persistence;
using FourLingo.IntegrationTests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FourLingo.IntegrationTests.Progress;

public sealed class ProgressEndpointsTests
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

    private static readonly Guid WrongChoiceOptionId =
        Guid.Parse("a1000000-0000-4000-8000-000000000021");

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task GuestCannotReadProgress()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        foreach (var url in new[]
                 {
                     "/api/v1/progress",
                     "/api/v1/progress/summary",
                     "/api/v1/progress/achievements",
                     "/api/v1/progress/topics"
                 })
        {
            var response = await client.GetAsync(url);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task NewUserGetsZerosAndLevelOne()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var overview = await GetAsync<ProgressOverview>(client, token, "/api/v1/progress");

        Assert.Equal(0, overview.TotalXp);
        Assert.Equal(1, overview.Level);
        Assert.Equal(100, overview.NextLevelXp);
        Assert.Equal(new StreakInfo(0, 0, 0), overview.Streak);
        Assert.Equal(50, overview.DailyGoal.TargetXp);
        Assert.Equal(0, overview.DailyGoal.TodayXp);
        Assert.False(overview.DailyGoal.GoalMet);
        Assert.NotEmpty(overview.Courses);
        Assert.All(overview.Courses, course => Assert.Equal(0, course.ProgressPercent));

        var summary = await GetAsync<ProgressSummary>(
            client,
            token,
            "/api/v1/progress/summary");

        Assert.Equal(0, summary.TotalXp);
        Assert.Equal(1, summary.Level);
        Assert.Equal(100, summary.NextLevelXp);
        Assert.Equal(0, summary.LevelProgressPercent);
        Assert.Equal(0, summary.LessonsCompletedCount);
        Assert.Equal(0, summary.OverallAccuracyPercent);
        Assert.Equal(50, summary.DailyGoal.TargetXp);
    }

    [Fact]
    public async Task PerfectLessonMovesSummaryAndOverview()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        await CompleteDemoLessonAsync(client, token);

        var summary = await GetAsync<ProgressSummary>(
            client,
            token,
            "/api/v1/progress/summary");

        // 5 exercises, perfect: 5 * 12 = 60 (§3.2).
        Assert.Equal(60, summary.TotalXp);
        Assert.Equal(1, summary.Level);
        Assert.Equal(100, summary.NextLevelXp);
        // 60 of the 100 XP needed for level 2.
        Assert.Equal(60, summary.LevelProgressPercent);
        Assert.Equal(1, summary.Streak.Current);
        Assert.Equal(1, summary.Streak.Best);
        Assert.Equal(50, summary.DailyGoal.TargetXp);
        Assert.Equal(60, summary.DailyGoal.TodayXp);
        Assert.True(summary.DailyGoal.GoalMet);
        Assert.Equal(1, summary.LessonsCompletedCount);
        Assert.Equal(100, summary.OverallAccuracyPercent);

        var overview = await GetAsync<ProgressOverview>(client, token, "/api/v1/progress");

        Assert.Equal(60, overview.TotalXp);
        Assert.Equal(1, overview.Level);
        Assert.Equal(1, overview.Streak.Current);
        Assert.Equal(60, overview.DailyGoal.TodayXp);

        var course = Assert.Single(overview.Courses);
        Assert.Equal(1, course.LessonCount);
        Assert.Equal(1, course.CompletedLessonCount);
        Assert.Equal(100, course.ProgressPercent);
        // The academic course level stays separate from the XP level (§4, §9.4).
        Assert.Equal(1, course.Level);
    }

    [Fact]
    public async Task AchievementsReturnTheWholeCatalogue()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var empty = await GetAsync<AchievementCatalogResponse>(
            client,
            token,
            "/api/v1/progress/achievements");

        Assert.Equal(8, empty.Achievements.Count);
        Assert.All(empty.Achievements, item => Assert.False(item.Earned));
        Assert.All(empty.Achievements, item => Assert.Null(item.EarnedAt));
        Assert.Equal(
            [
                "first_lesson",
                "perfect_lesson",
                "lessons_10",
                "correct_50",
                "streak_7",
                "streak_30",
                "xp_500",
                "xp_2000"
            ],
            empty.Achievements.Select(item => item.Code));

        await CompleteDemoLessonAsync(client, token);

        var after = await GetAsync<AchievementCatalogResponse>(
            client,
            token,
            "/api/v1/progress/achievements");

        Assert.True(after.Achievements.Single(item => item.Code == "first_lesson").Earned);
        Assert.True(after.Achievements.Single(item => item.Code == "perfect_lesson").Earned);
        Assert.False(after.Achievements.Single(item => item.Code == "lessons_10").Earned);
        Assert.False(after.Achievements.Single(item => item.Code == "xp_500").Earned);

        var firstLesson = after.Achievements.Single(item => item.Code == "first_lesson");
        Assert.NotNull(firstLesson.EarnedAt);
        Assert.Equal("Первый урок", firstLesson.Title);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    [InlineData(501)]
    [InlineData(-5)]
    public async Task OutOfRangeDailyGoalReturnsDailyGoalInvalid(int targetXp)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var response = await SendJsonAsync(
            client,
            token,
            HttpMethod.Put,
            "/api/v1/progress/daily-goal",
            new { targetXp });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            ProgressErrorCodes.DailyGoalInvalid,
            await ReadErrorCodeAsync(response));
    }

    [Theory]
    [InlineData(10)]
    [InlineData(100)]
    [InlineData(500)]
    [InlineData(75)]
    public async Task DailyGoalAcceptsTheWholeRangeWithoutMultiplicityRule(int targetXp)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var response = await SendJsonAsync(
            client,
            token,
            HttpMethod.Put,
            "/api/v1/progress/daily-goal",
            new { targetXp });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<DailyGoalInfo>(JsonOptions);
        Assert.NotNull(body);
        Assert.Equal(targetXp, body.TargetXp);
        Assert.Equal(0, body.TodayXp);
        Assert.False(body.GoalMet);
    }

    [Fact]
    public async Task NewGoalAppliesOnlyFromTheNextLocalDay()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        // 60 XP today already meets the default goal of 50.
        await CompleteDemoLessonAsync(client, token);

        var response = await SendJsonAsync(
            client,
            token,
            HttpMethod.Put,
            "/api/v1/progress/daily-goal",
            new { targetXp = 100 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var set = await response.Content.ReadFromJsonAsync<DailyGoalInfo>(JsonOptions);
        Assert.NotNull(set);
        // targetXp is the new goal; goalMet describes today's window (§9.8).
        Assert.Equal(100, set.TargetXp);
        Assert.Equal(60, set.TodayXp);
        Assert.True(set.GoalMet);

        // The current day is still measured against the old goal of 50, so the
        // summary agrees with the PUT about the state of today.
        var summary = await GetAsync<ProgressSummary>(
            client,
            token,
            "/api/v1/progress/summary");

        Assert.Equal(50, summary.DailyGoal.TargetXp);
        Assert.Equal(60, summary.DailyGoal.TodayXp);
        Assert.True(summary.DailyGoal.GoalMet);
        Assert.Equal(set.GoalMet, summary.DailyGoal.GoalMet);

        // The goal is stored as pending, not applied.
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await dbContext.Users.AsNoTracking().SingleAsync();

        Assert.Equal(50, user.DailyGoalXp);
        Assert.Equal(100, user.PendingDailyGoalXp);
        Assert.NotNull(user.PendingDailyGoalFromLocalDate);
    }

    [Fact]
    public async Task RaisingTheGoalKeepsAClosedDayClosed()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        // 60 XP against the default goal of 50: today is already closed.
        await CompleteDemoLessonAsync(client, token);

        var before = await GetAsync<ProgressSummary>(
            client,
            token,
            "/api/v1/progress/summary");
        Assert.True(before.DailyGoal.GoalMet);

        // Raising the goal must not reopen the day that is already done (§9.8).
        var response = await SendJsonAsync(
            client,
            token,
            HttpMethod.Put,
            "/api/v1/progress/daily-goal",
            new { targetXp = 500 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var set = await response.Content.ReadFromJsonAsync<DailyGoalInfo>(JsonOptions);
        Assert.NotNull(set);
        Assert.Equal(500, set.TargetXp);
        Assert.Equal(60, set.TodayXp);
        // goalMet is judged by the goal in force today (50), not by the new 500.
        Assert.True(set.GoalMet);

        // The streak earned today survives the goal change.
        var after = await GetAsync<ProgressSummary>(
            client,
            token,
            "/api/v1/progress/summary");
        Assert.Equal(1, after.Streak.Current);
        Assert.True(after.DailyGoal.GoalMet);
    }

    [Fact]
    public async Task OpenDayStaysOpenWhenTheGoalIsRaised()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        // No XP yet, so the day is open under the default goal of 50.
        var response = await SendJsonAsync(
            client,
            token,
            HttpMethod.Put,
            "/api/v1/progress/daily-goal",
            new { targetXp = 100 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var set = await response.Content.ReadFromJsonAsync<DailyGoalInfo>(JsonOptions);
        Assert.NotNull(set);
        Assert.Equal(100, set.TargetXp);
        Assert.Equal(0, set.TodayXp);
        Assert.False(set.GoalMet);
    }

    [Fact]
    public async Task PendingGoalIsPromotedOnReadWhenItsDayArrives()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        await SetPendingGoalAsync(factory, userId, pendingXp: 100, fromToday: true);

        var summary = await GetAsync<ProgressSummary>(
            client,
            token,
            "/api/v1/progress/summary");

        Assert.Equal(100, summary.DailyGoal.TargetXp);

        // The lazy apply is persisted once, so the next read needs no promotion.
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await dbContext.Users.AsNoTracking().SingleAsync(item => item.Id == userId);

        Assert.Equal(100, user.DailyGoalXp);
        Assert.Null(user.PendingDailyGoalXp);
        Assert.Null(user.PendingDailyGoalFromLocalDate);
    }

    [Fact]
    public async Task TopicsFlagWeakAtTheSixtyPercentBoundary()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        // 2 of 5 correct: 40% with enough answers — weak.
        var (_, weakToken) = await RegisterStudentAsync(factory, client);
        await CompleteDemoLessonAsync(
            client,
            weakToken,
            correctExerciseIds:
            [
                ChoiceExerciseId,
                TranslationExerciseId
            ]);

        var weakTopics = await GetAsync<TopicsResponse>(
            client,
            weakToken,
            "/api/v1/progress/topics");
        var weak = Assert.Single(weakTopics.Topics);
        Assert.Equal("greetings", weak.Code);
        Assert.Equal(5, weak.AnsweredCount);
        Assert.Equal(2, weak.CorrectCount);
        Assert.Equal(40, weak.AccuracyPercent);
        Assert.True(weak.Weak);

        // 3 of 5 correct: exactly 60% — not weak, the rule is strict "< 60".
        var (_, boundaryToken) = await RegisterStudentAsync(factory, client);
        await CompleteDemoLessonAsync(
            client,
            boundaryToken,
            correctExerciseIds:
            [
                ChoiceExerciseId,
                TranslationExerciseId,
                MatchingExerciseId
            ]);

        var boundaryTopics = await GetAsync<TopicsResponse>(
            client,
            boundaryToken,
            "/api/v1/progress/topics");
        var boundary = Assert.Single(boundaryTopics.Topics);
        Assert.Equal(60, boundary.AccuracyPercent);
        Assert.False(boundary.Weak);
    }

    [Fact]
    public async Task TopicsNeedAtLeastFiveAnswersToBeWeak()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);
        await SubmitAnswerAsync(
            client,
            token,
            attempt.AttemptId,
            ChoiceExerciseId,
            new { optionId = WrongChoiceOptionId });

        var topics = await GetAsync<TopicsResponse>(
            client,
            token,
            "/api/v1/progress/topics");

        var topic = Assert.Single(topics.Topics);
        Assert.Equal(1, topic.AnsweredCount);
        Assert.Equal(0, topic.AccuracyPercent);
        // Below five answers the sample says nothing yet (§8).
        Assert.False(topic.Weak);
    }

    [Fact]
    public async Task TopicsAreEmptyForANewUser()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var topics = await GetAsync<TopicsResponse>(
            client,
            token,
            "/api/v1/progress/topics");

        Assert.Empty(topics.Topics);
    }

    [Fact]
    public async Task LapsedStreakReadsAsZero()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        // A user who met the goal five local days ago and never returned.
        await SetLapsedStreakAsync(factory, userId, daysAgo: 5, currentStreak: 7, bestStreak: 9);

        var summary = await GetAsync<ProgressSummary>(
            client,
            token,
            "/api/v1/progress/summary");

        Assert.Equal(0, summary.Streak.Current);
        Assert.Equal(9, summary.Streak.Best);

        // The reset is written, not just displayed.
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await dbContext.Streaks
            .AsNoTracking()
            .SingleAsync(item => item.UserId == userId);

        Assert.Equal(0, stored.CurrentStreak);
        Assert.Equal(9, stored.BestStreak);
    }

    [Fact]
    public async Task StreakFromYesterdayIsStillAlive()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        await SetLapsedStreakAsync(factory, userId, daysAgo: 1, currentStreak: 7, bestStreak: 9);

        var summary = await GetAsync<ProgressSummary>(
            client,
            token,
            "/api/v1/progress/summary");

        Assert.Equal(7, summary.Streak.Current);
    }

    [Fact]
    public async Task ProgressIsAlwaysTheCallersOwn()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, firstToken) = await RegisterStudentAsync(factory, client);
        var (_, secondToken) = await RegisterStudentAsync(factory, client);

        await CompleteDemoLessonAsync(client, firstToken);

        var secondSummary = await GetAsync<ProgressSummary>(
            client,
            secondToken,
            "/api/v1/progress/summary");

        // There is no user id in any route: the second learner sees only zeros.
        Assert.Equal(0, secondSummary.TotalXp);
        Assert.Equal(0, secondSummary.LessonsCompletedCount);
        Assert.Equal(0, secondSummary.Streak.Current);

        var secondOverview = await GetAsync<ProgressOverview>(
            client,
            secondToken,
            "/api/v1/progress");

        Assert.Equal(0, secondOverview.TotalXp);
        Assert.All(secondOverview.Courses, course => Assert.Equal(0, course.CompletedLessonCount));
    }

    private static async Task<StartAttemptResponse> StartAttemptAsync(
        HttpClient client,
        string accessToken)
    {
        var response = await SendJsonAsync(
            client,
            accessToken,
            HttpMethod.Post,
            $"/api/v1/content/lessons/{ContentSeeder.DemoLessonId}/attempts",
            body: null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<StartAttemptResponse>(JsonOptions);
        Assert.NotNull(body);

        return body;
    }

    /// <summary>
    /// Completes the demo lesson. With <paramref name="correctExerciseIds"/>
    /// only those exercises are answered correctly and the rest are answered
    /// wrongly, so the accuracy of the single topic is controllable.
    /// </summary>
    private static async Task CompleteDemoLessonAsync(
        HttpClient client,
        string accessToken,
        IReadOnlyCollection<Guid>? correctExerciseIds = null)
    {
        var attempt = await StartAttemptAsync(client, accessToken);

        foreach (var exerciseId in new[]
                 {
                     ChoiceExerciseId,
                     TranslationExerciseId,
                     MatchingExerciseId,
                     FillBlankExerciseId,
                     AudioStubExerciseId
                 })
        {
            var shouldBeCorrect =
                correctExerciseIds is null || correctExerciseIds.Contains(exerciseId);

            await SubmitAnswerAsync(
                client,
                accessToken,
                attempt.AttemptId,
                exerciseId,
                shouldBeCorrect
                    ? CorrectAnswerFor(exerciseId)
                    : WrongAnswerFor(exerciseId));
        }

        var response = await SendJsonAsync(
            client,
            accessToken,
            HttpMethod.Post,
            $"/api/v1/content/attempts/{attempt.AttemptId}/complete",
            body: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static object CorrectAnswerFor(Guid exerciseId) => exerciseId switch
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

    private static object WrongAnswerFor(Guid exerciseId) => exerciseId switch
    {
        var id when id == ChoiceExerciseId => new { optionId = WrongChoiceOptionId },
        var id when id == MatchingExerciseId => new
        {
            pairs = new[] { new { left = "hello", right = "пока" } }
        },
        var id when id == FillBlankExerciseId => new { text = "evening" },
        var id when id == AudioStubExerciseId => new { text = "привет" },
        _ => new { text = "goodbye" }
    };

    private static Task<HttpResponseMessage> SubmitAnswerAsync(
        HttpClient client,
        string accessToken,
        Guid attemptId,
        Guid exerciseId,
        object answer) =>
        SendJsonAsync(
            client,
            accessToken,
            HttpMethod.Post,
            $"/api/v1/content/attempts/{attemptId}/answers",
            new { exerciseId, answer });

    private static async Task SetPendingGoalAsync(
        ApiFactory factory,
        Guid userId,
        int pendingXp,
        bool fromToday)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await dbContext.Users.SingleAsync(item => item.Id == userId);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        user.PendingDailyGoalXp = pendingXp;
        user.PendingDailyGoalFromLocalDate = fromToday ? today : today.AddDays(1);

        await dbContext.SaveChangesAsync();
    }

    private static async Task SetLapsedStreakAsync(
        ApiFactory factory,
        Guid userId,
        int daysAgo,
        int currentStreak,
        int bestStreak)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        dbContext.Streaks.Add(new Streak
        {
            UserId = userId,
            CurrentStreak = currentStreak,
            BestStreak = bestStreak,
            FreezeCount = 0,
            LastGoalLocalDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-daysAgo)
        });

        await dbContext.SaveChangesAsync();
    }

    private static async Task<T> GetAsync<T>(
        HttpClient client,
        string accessToken,
        string url)
    {
        var response = await SendJsonAsync(
            client,
            accessToken,
            HttpMethod.Get,
            url,
            body: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var value = await response.Content.ReadFromJsonAsync<T>(JsonOptions);
        Assert.NotNull(value);

        return value;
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

    private static async Task<string?> ReadErrorCodeAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        return problem.RootElement.GetProperty("code").GetString();
    }

    private static async Task<(Guid UserId, string AccessToken)> RegisterStudentAsync(
        ApiFactory factory,
        HttpClient client)
    {
        var email = $"progress-api-{Guid.NewGuid():N}@example.com";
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
