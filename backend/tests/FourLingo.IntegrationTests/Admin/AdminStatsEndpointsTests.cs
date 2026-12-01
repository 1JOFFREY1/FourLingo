using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Application.Admin;
using FourLingo.Application.Auth;
using FourLingo.Application.Progress;
using FourLingo.Domain.Content;
using FourLingo.Domain.Conversations;
using FourLingo.Domain.Srs;
using FourLingo.Domain.Users;
using FourLingo.Infrastructure.Identity;
using FourLingo.Infrastructure.Persistence;
using FourLingo.IntegrationTests.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FourLingo.IntegrationTests.Admin;

public sealed class AdminStatsEndpointsTests
{
    private const string Password = "Passw0rd123";

    /// <summary>
    /// Fixed instant of the whole suite. The host resolves "now" through
    /// <see cref="TimeProvider"/>, so every local window is deterministic; the
    /// instant is far enough in the future that the issued access tokens are
    /// still valid for the real clock of the test run.
    /// </summary>
    private static readonly DateTimeOffset FixedNow =
        new(2027, 3, 10, 23, 30, 0, TimeSpan.Zero);

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private static readonly string[] LessonStatsFields =
    [
        "averageScore",
        "completedCount",
        "courseId",
        "courseIsPublished",
        "courseTitle",
        "lastCompletedAtUtc",
        "lessonId",
        "moduleId",
        "moduleTitle",
        "passedCount",
        "startedCount",
        "title"
    ];

    private static readonly string[] ErrorTopicOrder =
    [
        "small_sample",
        "weak_a",
        "weak_b",
        "at_threshold"
    ];

    [Fact]
    public async Task GuestGetsUnauthorizedOnEveryEndpoint()
    {
        using var factory = new StatsApiFactory();
        using var client = factory.CreateClient();

        foreach (var url in StatsUrls)
        {
            var response = await client.GetAsync(url);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task StudentGetsForbiddenProblemDetailsOnEveryEndpoint()
    {
        using var factory = new StatsApiFactory();
        using var client = factory.CreateClient();
        var (_, email) = await CreateUserAsync(factory, Roles.Student);
        var accessToken = await LoginAsync(client, email);

        foreach (var url in StatsUrls)
        {
            var response = await SendAsync(client, url, accessToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal(
                "application/problem+json",
                response.Content.Headers.ContentType?.MediaType);
            Assert.Equal(AdminErrorCodes.Forbidden, await ReadErrorCodeAsync(response));
        }
    }

    [Fact]
    public async Task EmptyStatisticsReturnZerosAndEmptyLists()
    {
        using var factory = new StatsApiFactory();
        using var client = factory.CreateClient();
        var (_, email) = await CreateUserAsync(factory, Roles.Admin);
        var accessToken = await LoginAsync(client, email);

        var overview = await GetAsync<StatsOverview>(
            client,
            "/api/v1/admin/stats/overview",
            accessToken);

        // The only account is the admin itself: §9.1 counts every account.
        Assert.Equal(
            new StatsOverview(1, 0, 0, 0, 0, 0, 0),
            overview);

        var lessons = await GetAsync<LessonStatsResponse>(
            client,
            "/api/v1/admin/stats/lessons",
            accessToken);
        Assert.Empty(lessons.Items);

        var errors = await GetAsync<TopicErrorStatsResponse>(
            client,
            "/api/v1/admin/stats/errors",
            accessToken);
        Assert.Empty(errors.Items);
    }

    [Fact]
    public async Task OverviewUsesEachUsersLocalDayWindows()
    {
        using var factory = new StatsApiFactory();
        using var client = factory.CreateClient();

        var (_, adminEmail) = await CreateUserAsync(factory, Roles.Admin);
        var (utcUserId, _) = await CreateUserAsync(factory, Roles.Student);
        var (tokyoUserId, _) = await CreateUserAsync(
            factory,
            Roles.Student,
            "Asia/Tokyo");
        await CreateUserAsync(factory, Roles.Student);

        var content = await SeedCourseAsync(
            factory,
            "A1",
            isPublished: true,
            ("Hello", null));

        var lessonId = content.Lessons[0].LessonId;

        // UTC user: two completions today (a repeat completion counts again),
        // one 6 days back (inside "7 days"), one 8 days back (inside "30 days"
        // only) and one 37 days back (outside every window).
        await SeedAttemptAsync(
            factory,
            utcUserId,
            lessonId,
            At("2027-03-10T22:00:00Z"),
            completedAt: At("2027-03-10T22:05:00Z"),
            score: 80,
            passed: true);
        await SeedAttemptAsync(
            factory,
            utcUserId,
            lessonId,
            At("2027-03-10T22:06:00Z"),
            completedAt: At("2027-03-10T22:10:00Z"),
            score: 60,
            passed: true);
        await SeedAttemptAsync(
            factory,
            utcUserId,
            lessonId,
            At("2027-03-04T12:00:00Z"),
            completedAt: At("2027-03-04T12:10:00Z"),
            score: 70,
            passed: true);
        await SeedAttemptAsync(
            factory,
            utcUserId,
            lessonId,
            At("2027-03-02T12:00:00Z"),
            completedAt: At("2027-03-02T12:10:00Z"),
            score: 70,
            passed: true);
        await SeedAttemptAsync(
            factory,
            utcUserId,
            lessonId,
            At("2027-02-01T12:00:00Z"),
            completedAt: At("2027-02-01T12:10:00Z"),
            score: 70,
            passed: true);

        // Tokyo user (UTC+9): 14:00Z is still the 10th locally (their
        // yesterday), 15:30Z is already the 11th locally (their today). The
        // same UTC day therefore lands in different local days.
        await SeedAttemptAsync(
            factory,
            tokyoUserId,
            lessonId,
            At("2027-03-10T14:00:00Z"),
            completedAt: At("2027-03-10T14:30:00Z"),
            score: 50,
            passed: false);
        await SeedAttemptAsync(
            factory,
            tokyoUserId,
            lessonId,
            At("2027-03-10T15:30:00Z"),
            completedAt: At("2027-03-10T15:35:00Z"),
            score: 90,
            passed: true);

        var accessToken = await LoginAsync(client, adminEmail);

        var overview = await GetAsync<StatsOverview>(
            client,
            "/api/v1/admin/stats/overview",
            accessToken);

        Assert.Equal(4, overview.TotalUsers);
        // utc user (22:00Z) and the Tokyo user's 15:30Z attempt; the 14:00Z
        // attempt is the Tokyo user's yesterday and must not count.
        Assert.Equal(2, overview.ActiveToday);
        Assert.Equal(2, overview.ActiveLast7Days);
        Assert.Equal(2, overview.ActiveLast30Days);
        // Two UTC completions today + the Tokyo completion of their 11th.
        Assert.Equal(3, overview.CompletedLessonsToday);
        // ... + the 6-days-back completion + the Tokyo completion of their 10th.
        Assert.Equal(5, overview.CompletedLessonsLast7Days);
        // ... + the 8-days-back completion; the 37-days-back one is outside.
        Assert.Equal(6, overview.CompletedLessonsLast30Days);
    }

    [Fact]
    public async Task OverviewCountsAnsweredExercisesAndIgnoresChatAndSrs()
    {
        using var factory = new StatsApiFactory();
        using var client = factory.CreateClient();

        var (_, adminEmail) = await CreateUserAsync(factory, Roles.Admin);
        var (answeringUserId, _) = await CreateUserAsync(factory, Roles.Student);
        var (chatAndSrsUserId, _) = await CreateUserAsync(factory, Roles.Student);

        var content = await SeedCourseAsync(
            factory,
            "A1",
            isPublished: true,
            ("Hello", "stats_greetings"));

        var lesson = content.Lessons[0];

        // The lesson was started long ago, so only the answer keeps the user
        // active today: §9.1 lists ExerciseAttempt.AnsweredAtUtc on its own.
        await SeedAnswerAsync(
            factory,
            answeringUserId,
            lesson.LessonId,
            lesson.ExerciseId,
            isCorrect: true,
            answeredAt: At("2027-03-10T20:00:00Z"),
            startedAt: At("2027-01-01T10:00:00Z"));

        // Chat and SRS rows of today do not make a user active: neither is a
        // started/completed lesson or an answered exercise.
        using (var scope = factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            dbContext.SrsCards.Add(new SrsCard
            {
                Id = Guid.NewGuid(),
                UserId = chatAndSrsUserId,
                SourceExerciseId = lesson.ExerciseId,
                TagCode = "stats_greetings",
                TagName = "Приветствия",
                Prompt = "Hello",
                Answer = "привет",
                Ease = 2.5m,
                IntervalDays = 1,
                Repetitions = 1,
                NextReviewAtUtc = At("2027-03-10T20:00:00Z"),
                CreatedAtUtc = At("2027-03-10T20:00:00Z")
            });

            var conversation = new Conversation
            {
                Id = Guid.NewGuid(),
                UserId = chatAndSrsUserId,
                ScenarioCode = "greeting",
                CreatedAtUtc = At("2027-03-10T20:00:00Z")
            };
            conversation.Messages.Add(new ConversationMessage
            {
                Id = Guid.NewGuid(),
                ConversationId = conversation.Id,
                Sequence = 1,
                Role = ConversationRole.User,
                Text = "Hello",
                CreatedAtUtc = At("2027-03-10T20:00:00Z")
            });

            dbContext.Conversations.Add(conversation);
            await dbContext.SaveChangesAsync();
        }

        var accessToken = await LoginAsync(client, adminEmail);

        var overview = await GetAsync<StatsOverview>(
            client,
            "/api/v1/admin/stats/overview",
            accessToken);

        Assert.Equal(3, overview.TotalUsers);
        Assert.Equal(1, overview.ActiveToday);
        Assert.Equal(1, overview.ActiveLast7Days);
        Assert.Equal(1, overview.ActiveLast30Days);
        Assert.Equal(0, overview.CompletedLessonsToday);
        Assert.Equal(0, overview.CompletedLessonsLast7Days);
        Assert.Equal(0, overview.CompletedLessonsLast30Days);
    }

    [Fact]
    public async Task LessonStatsReturnContractAggregates()
    {
        using var factory = new StatsApiFactory();
        using var client = factory.CreateClient();

        var (_, adminEmail) = await CreateUserAsync(factory, Roles.Admin);
        var (userId, _) = await CreateUserAsync(factory, Roles.Student);

        var content = await SeedCourseAsync(
            factory,
            "Английский A1",
            isPublished: true,
            ("Hello!", null),
            ("Goodbye!", null),
            ("Never started", null));

        var hello = content.Lessons[0].LessonId;
        var goodbye = content.Lessons[1].LessonId;

        // Hello!: one unfinished attempt and two completions with scores 3 and
        // 4 — the average must be 3, rounded down.
        await SeedAttemptAsync(
            factory,
            userId,
            hello,
            At("2027-03-09T10:00:00Z"));
        await SeedAttemptAsync(
            factory,
            userId,
            hello,
            At("2027-03-10T10:00:00Z"),
            completedAt: At("2027-03-10T10:05:00Z"),
            score: 3,
            passed: false);
        await SeedAttemptAsync(
            factory,
            userId,
            hello,
            At("2027-03-10T11:00:00Z"),
            completedAt: At("2027-03-10T11:15:00Z"),
            score: 4,
            passed: true);

        // Goodbye!: three attempts, two completions (80 and 90), both passed.
        await SeedAttemptAsync(
            factory,
            userId,
            goodbye,
            At("2027-03-08T10:00:00Z"));
        await SeedAttemptAsync(
            factory,
            userId,
            goodbye,
            At("2027-03-09T10:00:00Z"),
            completedAt: At("2027-03-09T10:10:00Z"),
            score: 80,
            passed: true);
        await SeedAttemptAsync(
            factory,
            userId,
            goodbye,
            At("2027-03-10T09:00:00Z"),
            completedAt: At("2027-03-10T09:10:00Z"),
            score: 90,
            passed: true);

        var accessToken = await LoginAsync(client, adminEmail);

        var response = await SendAsync(
            client,
            "/api/v1/admin/stats/lessons",
            accessToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Exact field set of §9.2, checked on the raw JSON.
        using (var document = JsonDocument.Parse(
                   await response.Content.ReadAsStringAsync()))
        {
            var first = document.RootElement
                .GetProperty("items")[0]
                .EnumerateObject()
                .Select(property => property.Name)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();

            Assert.Equal(LessonStatsFields, first);
        }

        var body = await ReadAsync<LessonStatsResponse>(response);

        // Sorting: completedCount desc, then startedCount desc (both lessons
        // tie on 2/3 here), then lessonId.
        Assert.Equal(
            new[] { goodbye, hello }.OrderBy(id => id),
            body.Items.Select(item => item.LessonId));

        var goodbyeItem = body.Items.Single(item => item.LessonId == goodbye);
        Assert.Equal(content.CourseId, goodbyeItem.CourseId);
        Assert.Equal(content.ModuleId, goodbyeItem.ModuleId);
        Assert.Equal("Goodbye!", goodbyeItem.Title);
        Assert.Equal("Английский A1", goodbyeItem.CourseTitle);
        Assert.Equal("Модуль Английский A1", goodbyeItem.ModuleTitle);
        Assert.True(goodbyeItem.CourseIsPublished);
        Assert.Equal(3, goodbyeItem.StartedCount);
        Assert.Equal(2, goodbyeItem.CompletedCount);
        Assert.Equal(2, goodbyeItem.PassedCount);
        Assert.Equal(85, goodbyeItem.AverageScore);
        Assert.Equal(
            At("2027-03-10T09:10:00Z"),
            goodbyeItem.LastCompletedAtUtc);

        var helloItem = body.Items.Single(item => item.LessonId == hello);
        Assert.Equal(3, helloItem.StartedCount);
        Assert.Equal(2, helloItem.CompletedCount);
        Assert.Equal(1, helloItem.PassedCount);
        Assert.Equal(3, helloItem.AverageScore);
        Assert.Equal(
            At("2027-03-10T11:15:00Z"),
            helloItem.LastCompletedAtUtc);

        // The lesson without attempts is absent, not zero-filled (§9.2).
        Assert.DoesNotContain(
            body.Items,
            item => item.LessonId == content.Lessons[2].LessonId);
    }

    [Fact]
    public async Task LessonStatsIncludeUnpublishedCourses()
    {
        using var factory = new StatsApiFactory();
        using var client = factory.CreateClient();

        var (_, adminEmail) = await CreateUserAsync(factory, Roles.Admin);
        var (userId, _) = await CreateUserAsync(factory, Roles.Student);

        var content = await SeedCourseAsync(
            factory,
            "Черновик",
            isPublished: false,
            ("Скрытый урок", null));

        await SeedAttemptAsync(
            factory,
            userId,
            content.Lessons[0].LessonId,
            At("2027-03-10T10:00:00Z"),
            completedAt: At("2027-03-10T10:10:00Z"),
            score: 100,
            passed: true);

        var accessToken = await LoginAsync(client, adminEmail);

        var body = await GetAsync<LessonStatsResponse>(
            client,
            "/api/v1/admin/stats/lessons",
            accessToken);

        var item = Assert.Single(body.Items);
        Assert.Equal(content.Lessons[0].LessonId, item.LessonId);
        Assert.False(item.CourseIsPublished);
        Assert.Equal(1, item.CompletedCount);
    }

    [Fact]
    public async Task LessonStatsSortByLessonIdWhenCountsTie()
    {
        using var factory = new StatsApiFactory();
        using var client = factory.CreateClient();

        var (_, adminEmail) = await CreateUserAsync(factory, Roles.Admin);
        var (userId, _) = await CreateUserAsync(factory, Roles.Student);

        var content = await SeedCourseAsync(
            factory,
            "A1",
            isPublished: true,
            ("First", null),
            ("Second", null));

        foreach (var lesson in content.Lessons)
        {
            await SeedAttemptAsync(
                factory,
                userId,
                lesson.LessonId,
                At("2027-03-10T10:00:00Z"),
                completedAt: At("2027-03-10T10:10:00Z"),
                score: 70,
                passed: true);
        }

        var accessToken = await LoginAsync(client, adminEmail);

        var all = await GetAsync<LessonStatsResponse>(
            client,
            "/api/v1/admin/stats/lessons",
            accessToken);

        Assert.Equal(
            content.Lessons
                .Select(lesson => lesson.LessonId)
                .OrderBy(id => id),
            all.Items.Select(item => item.LessonId));

        var limited = await GetAsync<LessonStatsResponse>(
            client,
            "/api/v1/admin/stats/lessons?limit=1",
            accessToken);

        Assert.Equal(
            new[] { all.Items[0].LessonId },
            limited.Items.Select(item => item.LessonId));
    }

    [Fact]
    public async Task LessonStatsDefaultLimitIsTwenty()
    {
        using var factory = new StatsApiFactory();
        using var client = factory.CreateClient();

        var (_, adminEmail) = await CreateUserAsync(factory, Roles.Admin);
        var (userId, _) = await CreateUserAsync(factory, Roles.Student);

        var lessons = Enumerable
            .Range(0, 21)
            .Select(index => ($"Урок {index}", (string?)null))
            .ToArray();
        var content = await SeedCourseAsync(factory, "A1", isPublished: true, lessons);

        foreach (var lesson in content.Lessons)
        {
            await SeedAttemptAsync(
                factory,
                userId,
                lesson.LessonId,
                At("2027-03-10T10:00:00Z"));
        }

        var accessToken = await LoginAsync(client, adminEmail);

        var defaulted = await GetAsync<LessonStatsResponse>(
            client,
            "/api/v1/admin/stats/lessons",
            accessToken);
        Assert.Equal(20, defaulted.Items.Count);

        var all = await GetAsync<LessonStatsResponse>(
            client,
            "/api/v1/admin/stats/lessons?limit=100",
            accessToken);
        Assert.Equal(21, all.Items.Count);
    }

    [Fact]
    public async Task OutOfRangeLimitReturnsValidationError()
    {
        using var factory = new StatsApiFactory();
        using var client = factory.CreateClient();
        var (_, adminEmail) = await CreateUserAsync(factory, Roles.Admin);
        var accessToken = await LoginAsync(client, adminEmail);

        foreach (var url in new[]
                 {
                     "/api/v1/admin/stats/lessons?limit=0",
                     "/api/v1/admin/stats/lessons?limit=101",
                     "/api/v1/admin/stats/lessons?limit=-1",
                     "/api/v1/admin/stats/errors?limit=0",
                     "/api/v1/admin/stats/errors?limit=101"
                 })
        {
            var response = await SendAsync(client, url, accessToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(
                FourLingo.Application.Content.ContentErrorCodes.ValidationError,
                await ReadErrorCodeAsync(response));
        }

        // The bounds themselves are valid.
        foreach (var url in new[]
                 {
                     "/api/v1/admin/stats/lessons?limit=1",
                     "/api/v1/admin/stats/lessons?limit=100",
                     "/api/v1/admin/stats/errors?limit=1",
                     "/api/v1/admin/stats/errors?limit=100"
                 })
        {
            var response = await SendAsync(client, url, accessToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task TopicErrorsUseTheSharedWeakThreshold()
    {
        using var factory = new StatsApiFactory();
        using var client = factory.CreateClient();

        var (_, adminEmail) = await CreateUserAsync(factory, Roles.Admin);
        var (userId, _) = await CreateUserAsync(factory, Roles.Student);

        // Unpublished on purpose: §9.3 counts the answers that were given.
        var content = await SeedCourseAsync(
            factory,
            "Черновик",
            isPublished: false,
            ("Темы", "small_sample"),
            ("Темы 2", "weak_a"),
            ("Темы 3", "weak_b"),
            ("Темы 4", "at_threshold"),
            ("Темы 5", "clean"));

        // 4 answers, all wrong: incorrectCount 4, but fewer than 5 answers, so
        // the shared rule does not call it weak yet.
        await SeedAnswersAsync(
            factory,
            userId,
            content.Lessons[0],
            correctCount: 0,
            answeredCount: 4);

        // 5 answers, 2 correct (40%): weak.
        await SeedAnswersAsync(
            factory,
            userId,
            content.Lessons[1],
            correctCount: 2,
            answeredCount: 5);

        // Same counts as weak_a, so the tag code breaks the tie.
        await SeedAnswersAsync(
            factory,
            userId,
            content.Lessons[2],
            correctCount: 2,
            answeredCount: 5);

        // 5 answers, 3 correct: exactly 60% is already a pass.
        await SeedAnswersAsync(
            factory,
            userId,
            content.Lessons[3],
            correctCount: 3,
            answeredCount: 5);

        // No wrong answers: the topic is not an error topic at all.
        await SeedAnswersAsync(
            factory,
            userId,
            content.Lessons[4],
            correctCount: 3,
            answeredCount: 3);

        var accessToken = await LoginAsync(client, adminEmail);

        var body = await GetAsync<TopicErrorStatsResponse>(
            client,
            "/api/v1/admin/stats/errors",
            accessToken);

        Assert.Equal(
            ErrorTopicOrder,
            body.Items.Select(item => item.TagCode));

        var small = body.Items[0];
        Assert.Equal("Тема small_sample", small.TagName);
        Assert.Equal(4, small.AnsweredCount);
        Assert.Equal(0, small.CorrectCount);
        Assert.Equal(4, small.IncorrectCount);
        Assert.Equal(0, small.AccuracyPercent);
        Assert.False(small.Weak);

        var weak = body.Items[1];
        Assert.Equal(5, weak.AnsweredCount);
        Assert.Equal(2, weak.CorrectCount);
        Assert.Equal(3, weak.IncorrectCount);
        Assert.Equal(40, weak.AccuracyPercent);
        Assert.True(weak.Weak);

        var threshold = body.Items[3];
        Assert.Equal(5, threshold.AnsweredCount);
        Assert.Equal(3, threshold.CorrectCount);
        Assert.Equal(2, threshold.IncorrectCount);
        Assert.Equal(60, threshold.AccuracyPercent);
        Assert.False(threshold.Weak);
    }

    [Fact]
    public async Task TopicErrorsMatchProgressTopics()
    {
        using var factory = new StatsApiFactory();
        using var client = factory.CreateClient();

        var (_, adminEmail) = await CreateUserAsync(factory, Roles.Admin);
        var (studentId, studentEmail) = await CreateUserAsync(factory, Roles.Student);

        var content = await SeedCourseAsync(
            factory,
            "A1",
            isPublished: true,
            ("Weak", "weak_topic"),
            ("Strong", "strong_topic"));

        await SeedAnswersAsync(
            factory,
            studentId,
            content.Lessons[0],
            correctCount: 1,
            answeredCount: 5);
        await SeedAnswersAsync(
            factory,
            studentId,
            content.Lessons[1],
            correctCount: 4,
            answeredCount: 5);

        var adminToken = await LoginAsync(client, adminEmail);
        var studentToken = await LoginAsync(client, studentEmail);

        var errors = await GetAsync<TopicErrorStatsResponse>(
            client,
            "/api/v1/admin/stats/errors",
            adminToken);
        var topics = await GetAsync<TopicsResponse>(
            client,
            "/api/v1/progress/topics",
            studentToken);

        // Both endpoints fold the same answers with the same rule: for every
        // topic that has a wrong answer the numbers and the weak flag agree.
        foreach (var error in errors.Items)
        {
            var topic = Assert.Single(
                topics.Topics,
                item => item.Code == error.TagCode);

            Assert.Equal(topic.Name, error.TagName);
            Assert.Equal(topic.AnsweredCount, error.AnsweredCount);
            Assert.Equal(topic.CorrectCount, error.CorrectCount);
            Assert.Equal(topic.AccuracyPercent, error.AccuracyPercent);
            Assert.Equal(topic.Weak, error.Weak);
            Assert.Equal(error.AnsweredCount - error.CorrectCount, error.IncorrectCount);
        }

        Assert.Equal(2, errors.Items.Count);
    }

    private static IEnumerable<string> StatsUrls =>
    [
        "/api/v1/admin/stats/overview",
        "/api/v1/admin/stats/lessons",
        "/api/v1/admin/stats/errors"
    ];

    private static DateTimeOffset At(string value) =>
        DateTimeOffset.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        string url,
        string accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            accessToken);

        return client.SendAsync(request);
    }

    private static async Task<T> GetAsync<T>(
        HttpClient client,
        string url,
        string accessToken)
        where T : class
    {
        var response = await SendAsync(client, url, accessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await ReadAsync<T>(response);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
        where T : class
    {
        var value = await response.Content.ReadFromJsonAsync<T>(JsonOptions);
        Assert.NotNull(value);

        return value;
    }

    private static async Task<string?> ReadErrorCodeAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        return problem.RootElement.GetProperty("code").GetString();
    }

    private static async Task<(Guid Id, string Email)> CreateUserAsync(
        ApiFactory factory,
        string role,
        string? timeZoneId = null)
    {
        var email = $"admin-stats-{Guid.NewGuid():N}@example.com";

        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<AppUser>>();

        var user = new AppUser
        {
            UserName = email,
            Email = email,
            DisplayName = "Пользователь",
            TimeZoneId = timeZoneId,
            EmailConfirmed = true,
            LockoutEnabled = true,
            CreatedAtUtc = FixedNow
        };

        var created = await userManager.CreateAsync(user, Password);
        Assert.True(created.Succeeded);

        var added = await userManager.AddToRoleAsync(user, role);
        Assert.True(added.Succeeded);

        return (user.Id, email);
    }

    private static async Task<string> LoginAsync(HttpClient client, string email)
    {
        var login = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email, password = Password });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(body);

        return body.AccessToken;
    }

    private static async Task<SeededCourse> SeedCourseAsync(
        ApiFactory factory,
        string courseTitle,
        bool isPublished,
        params (string LessonTitle, string? TagCode)[] lessons)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var courseId = Guid.NewGuid();
        var moduleId = Guid.NewGuid();
        var module = new Module
        {
            Id = moduleId,
            CourseId = courseId,
            Title = $"Модуль {courseTitle}",
            Description = "Описание модуля",
            Order = 1
        };

        var course = new Course
        {
            Id = courseId,
            Title = courseTitle,
            Description = "Описание курса",
            Level = 1,
            IsPublished = isPublished,
            Modules = [module]
        };

        var tags = new Dictionary<string, TopicTag>(StringComparer.Ordinal);
        var seededLessons = new List<SeededLesson>(lessons.Length);

        for (var index = 0; index < lessons.Length; index++)
        {
            var (lessonTitle, tagCode) = lessons[index];
            var lessonId = Guid.NewGuid();
            var exerciseId = Guid.NewGuid();

            var lesson = new Lesson
            {
                Id = lessonId,
                ModuleId = moduleId,
                Title = lessonTitle,
                Order = index + 1,
                Theory = "Теория"
            };

            var exercise = new Exercise
            {
                Id = exerciseId,
                LessonId = lessonId,
                Order = 1,
                Type = ExerciseType.Translation,
                Prompt = "Переведите",
                AnswerKeyJson = "[]"
            };

            if (tagCode is not null)
            {
                if (!tags.TryGetValue(tagCode, out var tag))
                {
                    tag = new TopicTag
                    {
                        Id = Guid.NewGuid(),
                        Code = tagCode,
                        Name = $"Тема {tagCode}"
                    };
                    tags[tagCode] = tag;
                    dbContext.TopicTags.Add(tag);
                }

                exercise.Tags.Add(new ExerciseTag
                {
                    ExerciseId = exerciseId,
                    TopicTagId = tag.Id,
                    TopicTag = tag
                });
            }

            lesson.Exercises.Add(exercise);
            module.Lessons.Add(lesson);
            seededLessons.Add(new SeededLesson(lessonId, exerciseId));
        }

        dbContext.Courses.Add(course);
        await dbContext.SaveChangesAsync();

        return new SeededCourse(courseId, moduleId, seededLessons);
    }

    private static async Task<Guid> SeedAttemptAsync(
        ApiFactory factory,
        Guid userId,
        Guid lessonId,
        DateTimeOffset startedAt,
        DateTimeOffset? completedAt = null,
        int? score = null,
        bool? passed = null)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var attempt = new LessonAttempt
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            LessonId = lessonId,
            StartedAtUtc = startedAt,
            CompletedAtUtc = completedAt,
            Score = score,
            Passed = passed
        };

        dbContext.LessonAttempts.Add(attempt);
        await dbContext.SaveChangesAsync();

        return attempt.Id;
    }

    private static async Task SeedAnswerAsync(
        ApiFactory factory,
        Guid userId,
        Guid lessonId,
        Guid exerciseId,
        bool isCorrect,
        DateTimeOffset answeredAt,
        DateTimeOffset? startedAt = null)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var attemptId = Guid.NewGuid();
        dbContext.LessonAttempts.Add(new LessonAttempt
        {
            Id = attemptId,
            UserId = userId,
            LessonId = lessonId,
            StartedAtUtc = startedAt ?? answeredAt
        });

        dbContext.ExerciseAttempts.Add(new ExerciseAttempt
        {
            Id = Guid.NewGuid(),
            LessonAttemptId = attemptId,
            ExerciseId = exerciseId,
            Order = 1,
            AnswerJson = "{}",
            IsCorrect = isCorrect,
            AnsweredAtUtc = answeredAt
        });

        await dbContext.SaveChangesAsync();
    }

    private static async Task SeedAnswersAsync(
        ApiFactory factory,
        Guid userId,
        SeededLesson lesson,
        int correctCount,
        int answeredCount)
    {
        for (var index = 0; index < answeredCount; index++)
        {
            await SeedAnswerAsync(
                factory,
                userId,
                lesson.LessonId,
                lesson.ExerciseId,
                isCorrect: index < correctCount,
                answeredAt: FixedNow.AddMinutes(-index));
        }
    }

    private sealed record SeededCourse(
        Guid CourseId,
        Guid ModuleId,
        IReadOnlyList<SeededLesson> Lessons);

    private sealed record SeededLesson(Guid LessonId, Guid ExerciseId);

    /// <summary>Host with a frozen clock, so every local window is deterministic.</summary>
    private sealed class StatsApiFactory : ApiFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(new FixedTimeProvider(FixedNow));

                // Access tokens are minted from the frozen clock, so their
                // nbf/exp sit in the frozen timeline. Validate them against the
                // same instant instead of the machine clock, otherwise a token
                // is "not yet valid" or "expired" for the real time.
                services.Configure<JwtBearerOptions>(
                    JwtBearerDefaults.AuthenticationScheme,
                    options =>
                    {
                        options.TokenValidationParameters.LifetimeValidator =
                            (notBefore, expires, _, _) =>
                                (notBefore is null || notBefore <= FixedNow.UtcDateTime) &&
                                (expires is null || FixedNow.UtcDateTime < expires);
                    });
            });
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
