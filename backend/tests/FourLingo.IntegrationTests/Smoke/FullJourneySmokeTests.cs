using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Application.Admin;
using FourLingo.Application.Ai;
using FourLingo.Application.Auth;
using FourLingo.Application.Content;
using FourLingo.Application.Progress;
using FourLingo.Application.Recommendations;
using FourLingo.Application.Srs;
using FourLingo.Domain.Users;
using FourLingo.Infrastructure.Identity;
using FourLingo.IntegrationTests.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FourLingo.IntegrationTests.Smoke;

/// <summary>
/// One end-to-end journey over a single <see cref="HttpClient"/> and one
/// database: health, registration, admin content authoring and publication,
/// a learner attempt, progress, SRS, recommendations, chat and the admin
/// statistics that see all of it. Content seeding is disabled on purpose, so
/// every number below comes from this test's own data.
/// </summary>
public sealed class FullJourneySmokeTests
{
    private const string Password = "Passw0rd123";

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task FullJourneyFromRegistrationToAdminStatistics()
    {
        using var factory = new UnseededApiFactory();
        using var client = factory.CreateClient();

        // Seeding is off, so the roles are created explicitly: everything else
        // is authored through the API below.
        using (var scope = factory.Services.CreateScope())
        {
            await RoleSeeder.SeedAsync(scope.ServiceProvider);
        }

        // 1. Health check.
        var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("Healthy", (await health.Content.ReadAsStringAsync()).Trim());

        // 2. Register → confirm → login.
        var (studentId, studentEmail, studentToken) =
            await RegisterAndLoginAsync(factory, client);
        Assert.NotEqual(Guid.Empty, studentId);
        Assert.NotEmpty(studentToken);

        // 3. Admin account.
        var adminToken = await CreateAdminAndLoginAsync(factory, client);

        // 4. Admin authors the content: tag → course → module → lesson →
        // exercises, then publishes the course.
        var tag = await SendJsonAsync<AdminCreateTagRequest, TopicTagAdmin>(
            client,
            adminToken,
            HttpMethod.Post,
            "/api/v1/admin/tags",
            new AdminCreateTagRequest("smoke_greetings", "Приветствия"),
            HttpStatusCode.Created);

        var course = await SendJsonAsync<AdminCreateCourseRequest, CourseAdminSummary>(
            client,
            adminToken,
            HttpMethod.Post,
            "/api/v1/admin/courses",
            new AdminCreateCourseRequest("Smoke A1", "Сквозной сценарий", 1),
            HttpStatusCode.Created);
        Assert.False(course.IsPublished);

        var module = await SendJsonAsync<AdminCreateModuleRequest, ModuleAdminSummary>(
            client,
            adminToken,
            HttpMethod.Post,
            $"/api/v1/admin/courses/{course.Id}/modules",
            new AdminCreateModuleRequest("Smoke module", "Модуль сценария", 1),
            HttpStatusCode.Created);

        var lesson = await SendJsonAsync<AdminCreateLessonRequest, LessonAdminSummary>(
            client,
            adminToken,
            HttpMethod.Post,
            $"/api/v1/admin/modules/{module.Id}/lessons",
            new AdminCreateLessonRequest("Smoke lesson", 1, "Теория сценария"),
            HttpStatusCode.Created);

        var choice = await SendJsonAsync<AdminCreateExerciseRequest, ExerciseAdmin>(
            client,
            adminToken,
            HttpMethod.Post,
            $"/api/v1/admin/lessons/{lesson.Id}/exercises",
            new AdminCreateExerciseRequest(
                1,
                "choice",
                "Как поздороваться утром?",
                null,
                [tag.Code],
                [
                    new AdminExerciseOptionRequest(1, "Good morning", true),
                    new AdminExerciseOptionRequest(2, "Good night", false)
                ]),
            HttpStatusCode.Created);

        var translation = await SendJsonAsync<AdminCreateExerciseRequest, ExerciseAdmin>(
            client,
            adminToken,
            HttpMethod.Post,
            $"/api/v1/admin/lessons/{lesson.Id}/exercises",
            new AdminCreateExerciseRequest(
                2,
                "translation",
                "Переведите: привет",
                "[\"hello\"]",
                [tag.Code],
                null),
            HttpStatusCode.Created);

        // A learner cannot touch the admin surface (§11 forbidden).
        var forbidden = await SendAsync(
            client,
            studentToken,
            HttpMethod.Get,
            "/api/v1/admin/courses");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(AdminErrorCodes.Forbidden, await ReadErrorCodeAsync(forbidden));

        // 5. The course is invisible until it is published.
        var hidden = await GetAsync<CourseSummaryResponse[]>(
            client,
            studentToken,
            "/api/v1/content/courses");
        Assert.DoesNotContain(hidden, item => item.Id == course.Id);

        var published = await SendJsonAsync<AdminPublicationRequest, CourseAdminSummary>(
            client,
            adminToken,
            HttpMethod.Patch,
            $"/api/v1/admin/courses/{course.Id}/publication",
            new AdminPublicationRequest(true),
            HttpStatusCode.OK);
        Assert.True(published.IsPublished);

        var visible = await GetAsync<CourseSummaryResponse[]>(
            client,
            studentToken,
            "/api/v1/content/courses");
        var catalogCourse = Assert.Single(visible, item => item.Id == course.Id);
        Assert.Equal(1, catalogCourse.LessonCount);

        // 6. The learner walks the lesson: one correct and one wrong answer.
        var lessonDetail = await GetAsync<LessonDetailResponse>(
            client,
            studentToken,
            $"/api/v1/content/lessons/{lesson.Id}");
        Assert.Equal(2, lessonDetail.ExerciseCount);

        var attempt = await SendJsonAsync<object?, StartAttemptResponse>(
            client,
            studentToken,
            HttpMethod.Post,
            $"/api/v1/content/lessons/{lesson.Id}/attempts",
            null,
            HttpStatusCode.Created);
        Assert.Equal(2, attempt.ExerciseCount);

        var correctOptionId = choice.Options.Single(option => option.IsCorrect).Id;
        var correct = await SendJsonAsync<object, SubmitAnswerResponse>(
            client,
            studentToken,
            HttpMethod.Post,
            $"/api/v1/content/attempts/{attempt.AttemptId}/answers",
            new
            {
                exerciseId = choice.Id,
                answer = new { optionId = correctOptionId }
            },
            HttpStatusCode.OK);
        Assert.True(correct.IsCorrect);

        var wrong = await SendJsonAsync<object, SubmitAnswerResponse>(
            client,
            studentToken,
            HttpMethod.Post,
            $"/api/v1/content/attempts/{attempt.AttemptId}/answers",
            new
            {
                exerciseId = translation.Id,
                answer = new { text = "goodbye" }
            },
            HttpStatusCode.OK);
        Assert.False(wrong.IsCorrect);

        var completed = await SendJsonAsync<object?, CompleteAttemptResponse>(
            client,
            studentToken,
            HttpMethod.Post,
            $"/api/v1/content/attempts/{attempt.AttemptId}/complete",
            null,
            HttpStatusCode.OK);
        Assert.Equal(1, completed.CorrectCount);
        Assert.Equal(2, completed.ExerciseCount);
        Assert.Equal(50, completed.Score);
        Assert.False(completed.Passed);

        // 7. Progress: a failed attempt pays 5 XP per correct answer (§3.2),
        // which is below the 50 XP daily goal, so the streak is still zero.
        var overview = await GetAsync<ProgressOverview>(
            client,
            studentToken,
            "/api/v1/progress");
        Assert.Equal(5, overview.TotalXp);
        Assert.Equal(1, overview.Level);
        Assert.Equal(100, overview.NextLevelXp);
        Assert.Equal(new StreakInfo(0, 0, 0), overview.Streak);
        Assert.Equal(5, overview.DailyGoal.TodayXp);
        Assert.False(overview.DailyGoal.GoalMet);
        var courseProgress = Assert.Single(
            overview.Courses,
            item => item.CourseId == course.Id);
        Assert.Equal(1, courseProgress.CompletedLessonCount);

        var summary = await GetAsync<ProgressSummary>(
            client,
            studentToken,
            "/api/v1/progress/summary");
        Assert.Equal(5, summary.TotalXp);
        Assert.Equal(1, summary.LessonsCompletedCount);
        Assert.Equal(50, summary.OverallAccuracyPercent);

        var topics = await GetAsync<TopicsResponse>(
            client,
            studentToken,
            "/api/v1/progress/topics");
        var topic = Assert.Single(topics.Topics);
        Assert.Equal(tag.Code, topic.Code);
        Assert.Equal(2, topic.AnsweredCount);
        Assert.Equal(1, topic.CorrectCount);
        Assert.Equal(50, topic.AccuracyPercent);
        Assert.False(topic.Weak);

        // 8. SRS: the wrong answer is due immediately, the correct one is due
        // tomorrow. A good review moves the schedule forward.
        var due = await GetAsync<SrsDueResponse>(
            client,
            studentToken,
            "/api/v1/srs/due");
        Assert.Equal(1, due.DueCount);
        var card = Assert.Single(due.Items);
        Assert.Equal(tag.Code, card.TagCode);

        var reviewed = await SendJsonAsync<object, SrsCardDto>(
            client,
            studentToken,
            HttpMethod.Post,
            $"/api/v1/srs/{card.Id}/review",
            new { grade = "good" },
            HttpStatusCode.OK);
        Assert.Equal(1, reviewed.Repetitions);
        Assert.NotNull(reviewed.LastReviewedAtUtc);
        Assert.True(reviewed.NextReviewAtUtc > card.NextReviewAtUtc);

        var dueAfterReview = await GetAsync<SrsDueResponse>(
            client,
            studentToken,
            "/api/v1/srs/due");
        Assert.Equal(0, dueAfterReview.DueCount);

        // 9. Recommendations: two answers are not enough for a weak topic, so
        // the empty state carries the server message.
        var recommendations = await GetAsync<RecommendationsResponse>(
            client,
            studentToken,
            "/api/v1/recommendations");
        Assert.Empty(recommendations.Items);
        Assert.False(string.IsNullOrWhiteSpace(recommendations.Message));

        // 10. Chat: opening reply, one exchange, then the full history.
        var conversation = await SendJsonAsync<object, ConversationResponse>(
            client,
            studentToken,
            HttpMethod.Post,
            "/api/v1/conversations",
            new { scenario = "cafe" },
            HttpStatusCode.Created);
        var opening = Assert.Single(conversation.Messages);
        Assert.Equal(1, opening.Sequence);
        Assert.Equal("assistant", opening.Role);

        var exchange = await SendJsonAsync<object, SendMessageResponse>(
            client,
            studentToken,
            HttpMethod.Post,
            $"/api/v1/conversations/{conversation.Id}/messages",
            new { text = "A coffee, please." },
            HttpStatusCode.OK);
        Assert.Equal(2, exchange.UserMessage.Sequence);
        Assert.Equal(3, exchange.AssistantMessage.Sequence);
        Assert.Equal("user", exchange.UserMessage.Role);
        Assert.Equal("assistant", exchange.AssistantMessage.Role);

        var history = await GetAsync<ConversationResponse>(
            client,
            studentToken,
            $"/api/v1/conversations/{conversation.Id}");
        Assert.Equal(3, history.Messages.Count);
        Assert.Equal(
            new[] { 1, 2, 3 },
            history.Messages.Select(message => message.Sequence));

        // 11. Admin statistics see the journey: both accounts, today's
        // activity, one completion, one lesson row and one error row.
        var statsOverview = await GetAsync<StatsOverview>(
            client,
            adminToken,
            "/api/v1/admin/stats/overview");
        Assert.True(statsOverview.TotalUsers >= 2);
        Assert.True(statsOverview.ActiveToday >= 1);
        Assert.True(statsOverview.CompletedLessonsToday >= 1);

        var lessonStats = await GetAsync<LessonStatsResponse>(
            client,
            adminToken,
            "/api/v1/admin/stats/lessons");
        var lessonRow = Assert.Single(
            lessonStats.Items,
            item => item.LessonId == lesson.Id);
        Assert.Equal(1, lessonRow.StartedCount);
        Assert.Equal(1, lessonRow.CompletedCount);
        Assert.Equal(0, lessonRow.PassedCount);
        Assert.Equal(50, lessonRow.AverageScore);
        Assert.True(lessonRow.CourseIsPublished);

        var errorStats = await GetAsync<TopicErrorStatsResponse>(
            client,
            adminToken,
            "/api/v1/admin/stats/errors");
        var errorRow = Assert.Single(
            errorStats.Items,
            item => item.TagCode == tag.Code);
        Assert.Equal(2, errorRow.AnsweredCount);
        Assert.Equal(1, errorRow.CorrectCount);
        Assert.Equal(1, errorRow.IncorrectCount);
        Assert.Equal(50, errorRow.AccuracyPercent);

        // 12. Sanity: a guest is unauthorized, a learner is forbidden.
        var guest = await client.GetAsync("/api/v1/progress");
        Assert.Equal(HttpStatusCode.Unauthorized, guest.StatusCode);

        var learnerOnAdmin = await SendAsync(
            client,
            studentToken,
            HttpMethod.Get,
            "/api/v1/admin/stats/overview");
        Assert.Equal(HttpStatusCode.Forbidden, learnerOnAdmin.StatusCode);
        Assert.Equal(
            AdminErrorCodes.Forbidden,
            await ReadErrorCodeAsync(learnerOnAdmin));
    }

    private static async Task<(Guid UserId, string Email, string AccessToken)>
        RegisterAndLoginAsync(ApiFactory factory, HttpClient client)
    {
        var email = $"smoke-{Guid.NewGuid():N}@example.com";

        var register = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email, password = Password, displayName = "Студент" });

        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var body = await register.Content.ReadFromJsonAsync<RegisterResponse>();
        Assert.NotNull(body);

        var message = factory.EmailSender.Sent.Single(item => item.UserId == body.UserId);
        var confirm = await client.PostAsJsonAsync(
            "/api/v1/auth/confirm-email",
            new { userId = message.UserId, token = message.Token });

        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);

        return (body.UserId, email, await LoginAsync(client, email));
    }

    private static async Task<string> CreateAdminAndLoginAsync(
        ApiFactory factory,
        HttpClient client)
    {
        var email = $"smoke-admin-{Guid.NewGuid():N}@example.com";

        using (var scope = factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider
                .GetRequiredService<UserManager<AppUser>>();

            var user = new AppUser
            {
                UserName = email,
                Email = email,
                DisplayName = "Админ",
                EmailConfirmed = true,
                LockoutEnabled = true
            };

            var created = await userManager.CreateAsync(user, Password);
            Assert.True(created.Succeeded);

            var role = await userManager.AddToRoleAsync(user, Roles.Admin);
            Assert.True(role.Succeeded);
        }

        return await LoginAsync(client, email);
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

    private static async Task<TResponse> SendJsonAsync<TRequest, TResponse>(
        HttpClient client,
        string accessToken,
        HttpMethod method,
        string url,
        TRequest? body,
        HttpStatusCode expectedStatus)
        where TResponse : class
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            accessToken);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: JsonOptions);
        }

        var response = await client.SendAsync(request);
        Assert.Equal(expectedStatus, response.StatusCode);

        return await ReadAsync<TResponse>(response);
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        string accessToken,
        HttpMethod method,
        string url)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            accessToken);

        return await client.SendAsync(request);
    }

    private static async Task<T> GetAsync<T>(
        HttpClient client,
        string accessToken,
        string url)
        where T : class
    {
        var response = await SendAsync(client, accessToken, HttpMethod.Get, url);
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
        using var problem = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        return problem.RootElement.GetProperty("code").GetString();
    }

    /// <summary>
    /// Host without the demo content: the journey authors everything through
    /// the admin API, so every statistic is attributable to this test.
    /// </summary>
    private sealed class UnseededApiFactory : ApiFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);

            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Database:SeedOnStartup"] = "false"
                    }));
        }
    }

    private sealed record AdminCreateTagRequest(string Code, string Name);

    private sealed record AdminCreateCourseRequest(
        string Title,
        string Description,
        int Level);

    private sealed record AdminCreateModuleRequest(
        string Title,
        string Description,
        int Order);

    private sealed record AdminCreateLessonRequest(
        string Title,
        int Order,
        string Theory);

    private sealed record AdminCreateExerciseRequest(
        int Order,
        string Type,
        string Prompt,
        string? AnswerKeyJson,
        IReadOnlyList<string>? TagCodes,
        IReadOnlyList<AdminExerciseOptionRequest>? Options);

    private sealed record AdminExerciseOptionRequest(
        int Order,
        string Text,
        bool IsCorrect);

    private sealed record AdminPublicationRequest(bool IsPublished);
}
