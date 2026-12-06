using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Application.Auth;
using FourLingo.Application.Content;
using FourLingo.Domain.Content;
using FourLingo.Domain.Users;
using FourLingo.Infrastructure.Identity;
using FourLingo.Infrastructure.Persistence;
using FourLingo.IntegrationTests.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace FourLingo.IntegrationTests.Content;

public sealed class ContentCatalogEndpointsTests
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private static readonly int[] ExpectedExerciseOrders = [1, 2, 3, 4, 5];

    private static readonly string[] ExpectedExerciseTypes =
        ["choice", "translation", "matching", "fill_blank", "audio_stub"];

    private static readonly string[] GreetingTags = ["greetings"];

    private static readonly string[] ChoiceOptionTexts = ["Good morning", "Good night"];

    private static readonly string[] OptionPropertyNames = ["id", "text"];

    private static readonly (string Left, string Right)[] MatchingPairs =
        [("hello", "привет"), ("goodbye", "пока")];

    [Fact]
    public async Task GuestCannotReadCatalog()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/content/courses");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task EmptyCatalogReturnsEmptyArray()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, accessToken) = await RegisterStudentAsync(factory, client);

        await WithDbContextAsync(factory, async dbContext =>
        {
            dbContext.Courses.RemoveRange(dbContext.Courses);
            await dbContext.SaveChangesAsync();
        });

        var response = await GetAsync(client, "/api/v1/content/courses", accessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var courses = await response.Content
            .ReadFromJsonAsync<IReadOnlyList<CourseSummaryResponse>>();

        Assert.NotNull(courses);
        Assert.Empty(courses);
    }

    [Fact]
    public async Task CoursesListIncludesProgressFromCompletedAttemptsOnly()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, accessToken) = await RegisterStudentAsync(factory, client);

        await WithDbContextAsync(factory, async dbContext =>
        {
            var now = DateTimeOffset.UtcNow;
            dbContext.LessonAttempts.AddRange(
                new LessonAttempt
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    LessonId = ContentSeeder.DemoLessonId,
                    StartedAtUtc = now.AddMinutes(-10),
                    CompletedAtUtc = now.AddMinutes(-8),
                    CorrectCount = 4,
                    Score = 80,
                    Passed = true
                },
                new LessonAttempt
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    LessonId = ContentSeeder.DemoLessonId,
                    StartedAtUtc = now.AddMinutes(-2)
                });
            await dbContext.SaveChangesAsync();
        });

        var response = await GetAsync(client, "/api/v1/content/courses", accessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var courses = await response.Content
            .ReadFromJsonAsync<IReadOnlyList<CourseSummaryResponse>>();
        Assert.NotNull(courses);

        var course = Assert.Single(
            courses,
            item => item.Id == ContentSeeder.DemoCourseId);

        Assert.Equal(3, course.ModuleCount);
        Assert.Equal(5, course.LessonCount);
        Assert.Equal(1, course.CompletedLessonCount);
        Assert.Equal(20, course.ProgressPercent);

        var detail = await GetCourseAsync(factory, client, accessToken, course.Id);
        var lesson = Assert.Single(
            detail.Modules.SelectMany(module => module.Lessons),
            item => item.Id == ContentSeeder.DemoLessonId);

        Assert.True(lesson.Completed);
        Assert.Equal(80, lesson.BestScore);
        Assert.Equal(1, lesson.AttemptCount);
    }

    [Fact]
    public async Task CourseDetailOrdersModulesAndLessonsByOrder()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, accessToken) = await RegisterStudentAsync(factory, client);

        var courseId = Guid.NewGuid();
        var firstModuleId = Guid.NewGuid();
        var secondModuleId = Guid.NewGuid();
        var firstLessonId = Guid.NewGuid();
        var secondLessonId = Guid.NewGuid();

        await WithDbContextAsync(factory, async dbContext =>
        {
            dbContext.Courses.Add(new Course
            {
                Id = courseId,
                Title = "Курс с порядком",
                Description = "Проверка сортировки",
                Level = 1,
                IsPublished = true
            });
            dbContext.Modules.AddRange(
                new Module
                {
                    Id = secondModuleId,
                    CourseId = courseId,
                    Title = "Второй",
                    Description = "Добавлен первым",
                    Order = 2
                },
                new Module
                {
                    Id = firstModuleId,
                    CourseId = courseId,
                    Title = "Первый",
                    Description = "Добавлен вторым",
                    Order = 1
                });
            dbContext.Lessons.AddRange(
                new Lesson
                {
                    Id = secondLessonId,
                    ModuleId = firstModuleId,
                    Title = "Урок 1.2",
                    Order = 2,
                    Theory = "Второй урок"
                },
                new Lesson
                {
                    Id = firstLessonId,
                    ModuleId = firstModuleId,
                    Title = "Урок 1.1",
                    Order = 1,
                    Theory = "Первый урок"
                });
            await dbContext.SaveChangesAsync();
        });

        var detail = await GetCourseAsync(factory, client, accessToken, courseId);

        Assert.Equal(courseId, detail.Id);
        Assert.Equal(0, detail.ProgressPercent);
        Assert.Equal(
            new[] { firstModuleId, secondModuleId },
            detail.Modules.Select(module => module.Id));

        var firstModule = detail.Modules[0];
        Assert.Equal(0, firstModule.ProgressPercent);
        Assert.Equal(
            new[] { firstLessonId, secondLessonId },
            firstModule.Lessons.Select(lesson => lesson.Id));
        Assert.All(firstModule.Lessons, lesson => Assert.Equal(0, lesson.ExerciseCount));
        Assert.All(firstModule.Lessons, lesson => Assert.Null(lesson.BestScore));
        Assert.All(firstModule.Lessons, lesson => Assert.Equal(0, lesson.AttemptCount));
        Assert.Empty(detail.Modules[1].Lessons);
    }

    [Fact]
    public async Task UnknownCourseReturnsCourseNotFound()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, accessToken) = await RegisterStudentAsync(factory, client);

        var response = await GetAsync(
            client,
            $"/api/v1/content/courses/{Guid.NewGuid()}",
            accessToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(
            ContentErrorCodes.CourseNotFound,
            await ReadErrorCodeAsync(response));
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task UnpublishedCourseReturnsCourseNotPublished()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, accessToken) = await RegisterStudentAsync(factory, client);

        var courseId = Guid.NewGuid();
        var lessonId = Guid.NewGuid();

        await WithDbContextAsync(factory, async dbContext =>
        {
            var moduleId = Guid.NewGuid();
            dbContext.Courses.Add(new Course
            {
                Id = courseId,
                Title = "Черновик",
                Description = "Не опубликован",
                Level = 1,
                IsPublished = false
            });
            dbContext.Modules.Add(new Module
            {
                Id = moduleId,
                CourseId = courseId,
                Title = "Черновой модуль",
                Description = "Скрыт",
                Order = 1
            });
            dbContext.Lessons.Add(new Lesson
            {
                Id = lessonId,
                ModuleId = moduleId,
                Title = "Черновой урок",
                Order = 1,
                Theory = "Скрыт"
            });
            await dbContext.SaveChangesAsync();
        });

        var courseResponse = await GetAsync(
            client,
            $"/api/v1/content/courses/{courseId}",
            accessToken);

        Assert.Equal(HttpStatusCode.NotFound, courseResponse.StatusCode);
        Assert.Equal(
            ContentErrorCodes.CourseNotPublished,
            await ReadErrorCodeAsync(courseResponse));

        var lessonResponse = await GetAsync(
            client,
            $"/api/v1/content/lessons/{lessonId}",
            accessToken);

        Assert.Equal(HttpStatusCode.NotFound, lessonResponse.StatusCode);
        Assert.Equal(
            ContentErrorCodes.CourseNotPublished,
            await ReadErrorCodeAsync(lessonResponse));
    }

    [Fact]
    public async Task LessonReturnsOrderedExercisesWithoutAnswers()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, accessToken) = await RegisterStudentAsync(factory, client);

        var response = await GetAsync(
            client,
            $"/api/v1/content/lessons/{ContentSeeder.DemoLessonId}",
            accessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var raw = await response.Content.ReadAsStringAsync();

        // Answer keys must never reach the learner, even in a serialized field
        // that a future DTO change could accidentally expose.
        Assert.DoesNotContain("isCorrect", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("IsCorrect", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("answerKeyJson", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("AnswerKeyJson", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("correctOptionId", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("correctPairs", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("\"answer\"", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("correctAnswer", raw, StringComparison.Ordinal);

        var lesson = JsonSerializer.Deserialize<LessonDetailResponse>(
            raw,
            JsonOptions);
        Assert.NotNull(lesson);

        Assert.Equal(ContentSeeder.DemoLessonId, lesson.Id);
        Assert.Equal(ContentSeeder.DemoModuleId, lesson.ModuleId);
        Assert.Equal(ContentSeeder.DemoCourseId, lesson.CourseId);
        Assert.Equal(5, lesson.ExerciseCount);
        Assert.Equal(
            ExpectedExerciseOrders,
            lesson.Exercises.Select(exercise => exercise.Order));
        Assert.Equal(
            ExpectedExerciseTypes,
            lesson.Exercises.Select(exercise => exercise.Type));

        var choice = lesson.Exercises[0];
        Assert.Equal(GreetingTags, choice.Tags);
        Assert.Equal(
            ChoiceOptionTexts,
            choice.Options.Select(option => option.Text));
        Assert.Empty(choice.Pairs);

        var translation = lesson.Exercises[1];
        Assert.Empty(translation.Options);
        Assert.Empty(translation.Pairs);

        var matching = lesson.Exercises[2];
        Assert.Equal(
            MatchingPairs,
            matching.Pairs.Select(pair => (pair.Left, pair.Right)));

        using var document = JsonDocument.Parse(raw);
        var exercisesJson = document.RootElement.GetProperty("exercises");

        // Options expose only the identifier and the display text.
        foreach (var option in exercisesJson[0].GetProperty("options").EnumerateArray())
        {
            Assert.Equal(
                OptionPropertyNames,
                option.EnumerateObject().Select(property => property.Name));
        }

        Assert.Empty(exercisesJson[1].GetProperty("pairs").EnumerateArray());
    }

    [Fact]
    public async Task UnknownLessonReturnsLessonNotFound()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, accessToken) = await RegisterStudentAsync(factory, client);

        var response = await GetAsync(
            client,
            $"/api/v1/content/lessons/{Guid.NewGuid()}",
            accessToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(
            ContentErrorCodes.LessonNotFound,
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task AdminCanReadCatalog()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var response = await GetAsync(client, "/api/v1/content/courses", accessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static Task<HttpResponseMessage> GetAsync(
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

    private static async Task<CourseDetailResponse> GetCourseAsync(
        ApiFactory factory,
        HttpClient client,
        string accessToken,
        Guid courseId)
    {
        var response = await GetAsync(
            client,
            $"/api/v1/content/courses/{courseId}",
            accessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var detail = await response.Content.ReadFromJsonAsync<CourseDetailResponse>();
        Assert.NotNull(detail);

        return detail;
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
        var email = $"content-{Guid.NewGuid():N}@example.com";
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

    private static async Task<string> CreateAdminAndLoginAsync(
        ApiFactory factory,
        HttpClient client)
    {
        var email = $"admin-{Guid.NewGuid():N}@example.com";
        const string password = "Passw0rd123";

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

            var created = await userManager.CreateAsync(user, password);
            Assert.True(created.Succeeded);

            var role = await userManager.AddToRoleAsync(user, Roles.Admin);
            Assert.True(role.Succeeded);
        }

        var login = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email, password });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(body);

        return body.AccessToken;
    }

    private static async Task<string?> ReadErrorCodeAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        return problem.RootElement.GetProperty("code").GetString();
    }
}
