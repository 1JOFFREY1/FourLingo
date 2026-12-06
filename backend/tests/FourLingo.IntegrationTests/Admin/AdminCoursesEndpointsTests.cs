using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Application.Admin;
using FourLingo.Application.Auth;
using FourLingo.Application.Content;
using FourLingo.Domain.Content;
using FourLingo.Domain.Users;
using FourLingo.Infrastructure.Identity;
using FourLingo.Infrastructure.Persistence;
using FourLingo.IntegrationTests.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FourLingo.IntegrationTests.Admin;

public sealed class AdminCoursesEndpointsTests
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task GuestGetsUnauthorized()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/admin/courses");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task StudentGetsForbiddenProblemDetails()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, accessToken) = await RegisterStudentAsync(factory, client);

        var list = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/admin/courses",
            accessToken);

        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(
            "application/problem+json",
            list.Content.Headers.ContentType?.MediaType);
        Assert.Equal(AdminErrorCodes.Forbidden, await ReadErrorCodeAsync(list));

        using var problem = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        Assert.True(problem.RootElement.TryGetProperty("traceId", out _));

        var create = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/admin/courses",
            accessToken,
            new { title = "Нельзя", level = 1 });

        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(AdminErrorCodes.Forbidden, await ReadErrorCodeAsync(create));
    }

    [Fact]
    public async Task AdminListsAllCoursesIncludingUnpublishedWithCountsAndOrder()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var apricotId = Guid.NewGuid();
        var appleId = Guid.NewGuid();
        var bananaId = Guid.NewGuid();

        await WithDbContextAsync(factory, async dbContext =>
        {
            dbContext.Courses.AddRange(
                new Course
                {
                    Id = apricotId,
                    Title = "Абрикосовый курс",
                    Description = "Черновик",
                    Level = 1,
                    IsPublished = false
                },
                new Course
                {
                    Id = appleId,
                    Title = "Яблочный курс",
                    Description = "Черновик",
                    Level = 1,
                    IsPublished = false
                },
                new Course
                {
                    Id = bananaId,
                    Title = "Банановый курс",
                    Description = "Опубликован",
                    Level = 2,
                    IsPublished = true
                });
            await dbContext.SaveChangesAsync();
        });

        var response = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/admin/courses",
            accessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var courses = await ReadAsync<IReadOnlyList<CourseAdminSummary>>(response);

        // §3.1: level ascending, then title Ordinal, then id. The unpublished
        // courses are present, not filtered.
        Assert.Equal(
            new[] { apricotId, ContentSeeder.DemoCourseId, appleId, bananaId },
            courses.Select(course => course.Id));

        var demo = Assert.Single(
            courses,
            course => course.Id == ContentSeeder.DemoCourseId);
        Assert.Equal(3, demo.ModuleCount);
        Assert.Equal(5, demo.LessonCount);
        Assert.True(demo.IsPublished);

        var draft = Assert.Single(courses, course => course.Id == apricotId);
        Assert.False(draft.IsPublished);
        Assert.Equal(0, draft.ModuleCount);
        Assert.Equal(0, draft.LessonCount);
    }

    [Fact]
    public async Task EmptyCourseListReturnsEmptyArray()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        await WithDbContextAsync(factory, async dbContext =>
        {
            dbContext.Courses.RemoveRange(dbContext.Courses);
            await dbContext.SaveChangesAsync();
        });

        var response = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/admin/courses",
            accessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var courses = await ReadAsync<IReadOnlyList<CourseAdminSummary>>(response);
        Assert.Empty(courses);
    }

    [Fact]
    public async Task CourseTreeContainsServerOnlyFieldsAndOrderedChildren()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var response = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/admin/courses/{ContentSeeder.DemoCourseId}",
            accessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var raw = await response.Content.ReadAsStringAsync();

        // Admin DTOs must expose the fields hidden from the learner catalog.
        Assert.Contains("answerKeyJson", raw, StringComparison.Ordinal);
        Assert.Contains("isCorrect", raw, StringComparison.Ordinal);

        var course = JsonSerializer.Deserialize<CourseAdminDetail>(raw, JsonOptions);
        Assert.NotNull(course);

        Assert.Equal(ContentSeeder.DemoCourseId, course.Id);
        Assert.Equal(3, course.ModuleCount);
        Assert.Equal(5, course.LessonCount);

        var module = Assert.Single(
            course.Modules,
            item => item.Id == ContentSeeder.DemoModuleId);
        Assert.Equal(ContentSeeder.DemoModuleId, module.Id);
        Assert.Equal(ContentSeeder.DemoCourseId, module.CourseId);
        Assert.Equal(1, module.Order);
        Assert.Equal(1, module.LessonCount);

        var lesson = Assert.Single(module.Lessons);
        Assert.Equal(ContentSeeder.DemoLessonId, lesson.Id);
        Assert.Equal(ContentSeeder.DemoModuleId, lesson.ModuleId);
        Assert.Equal(5, lesson.ExerciseCount);
        Assert.Equal(
            new[] { 1, 2, 3, 4, 5 },
            lesson.Exercises.Select(exercise => exercise.Order));

        var choice = lesson.Exercises[0];
        Assert.Equal("choice", choice.Type);
        Assert.Null(choice.AnswerKeyJson);
        Assert.Equal(new[] { "greetings" }, choice.TagCodes);
        Assert.Equal(
            new[] { 1, 2 },
            choice.Options.Select(option => option.Order));
        Assert.Equal(
            new[] { "Good morning", "Good night" },
            choice.Options.Select(option => option.Text));
        Assert.Equal(
            new[] { true, false },
            choice.Options.Select(option => option.IsCorrect));

        var translation = lesson.Exercises[1];
        Assert.Equal("translation", translation.Type);
        Assert.False(string.IsNullOrWhiteSpace(translation.AnswerKeyJson));
        Assert.Empty(translation.Options);
    }

    [Fact]
    public async Task UnknownCourseReturnsCourseNotFound()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var response = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/admin/courses/{Guid.NewGuid()}",
            accessToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(
            ContentErrorCodes.CourseNotFound,
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task CreateCourseIsDraftTrimsTitleIgnoresIdAndSetsLocation()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);
        var clientId = Guid.NewGuid();

        var response = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/admin/courses",
            accessToken,
            new
            {
                id = clientId,
                title = "  Английский A2  ",
                description = "  Следующий уровень  ",
                level = 2,
                isPublished = true
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await ReadAsync<CourseAdminSummary>(response);
        Assert.NotEqual(clientId, created.Id);
        Assert.Equal("Английский A2", created.Title);
        Assert.Equal("Следующий уровень", created.Description);
        Assert.Equal(2, created.Level);
        Assert.False(created.IsPublished);
        Assert.Equal(0, created.ModuleCount);
        Assert.Equal(0, created.LessonCount);

        var location = response.Headers.Location?.OriginalString;
        Assert.NotNull(location);
        Assert.EndsWith(
            $"/api/v1/admin/courses/{created.Id}",
            location,
            StringComparison.Ordinal);

        var detail = await SendAsync(
            client,
            HttpMethod.Get,
            location,
            accessToken);

        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
    }

    [Theory]
    [InlineData("   ", 1)]
    [InlineData("Курс", 0)]
    [InlineData("Курс", 6)]
    public async Task CreateCourseValidatesFields(string title, int level)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var response = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/admin/courses",
            accessToken,
            new { title, level });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            ContentErrorCodes.ValidationError,
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task UpdateCourseReplacesFieldsButNotPublication()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var created = await CreateCourseAsync(
            client,
            accessToken,
            "Черновик",
            "Описание",
            1);

        var publish = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/admin/courses/{created.Id}/publication",
            accessToken,
            new { isPublished = true });
        Assert.Equal(HttpStatusCode.OK, publish.StatusCode);

        var response = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/admin/courses/{created.Id}",
            accessToken,
            new
            {
                title = "Новое имя",
                description = "Новое описание",
                level = 3,
                isPublished = false
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updated = await ReadAsync<CourseAdminSummary>(response);
        Assert.Equal("Новое имя", updated.Title);
        Assert.Equal("Новое описание", updated.Description);
        Assert.Equal(3, updated.Level);

        // §3.4: publication is owned by PATCH and must not change here.
        Assert.True(updated.IsPublished);

        var unknown = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/admin/courses/{Guid.NewGuid()}",
            accessToken,
            new { title = "Нет", level = 1 });

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(
            ContentErrorCodes.CourseNotFound,
            await ReadErrorCodeAsync(unknown));
    }

    [Fact]
    public async Task DeleteCourseWithoutAttemptsReturnsNoContentAndCascades()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var course = await CreateCourseAsync(
            client,
            accessToken,
            "На удаление",
            string.Empty,
            1);

        var module = await CreateModuleAsync(
            client,
            accessToken,
            course.Id,
            "Модуль",
            1);

        var response = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/v1/admin/courses/{course.Id}",
            accessToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var detail = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/admin/courses/{course.Id}",
            accessToken);

        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);

        await WithDbContextAsync(factory, async dbContext =>
        {
            Assert.False(await dbContext.Modules
                .AnyAsync(item => item.Id == module.Id));
        });
    }

    [Fact]
    public async Task DeleteCourseWithAttemptReturnsContentInUse()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);
        var (userId, _) = await RegisterStudentAsync(factory, client);

        await AddLessonAttemptAsync(factory, userId, ContentSeeder.DemoLessonId);

        var response = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/v1/admin/courses/{ContentSeeder.DemoCourseId}",
            accessToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(
            AdminErrorCodes.ContentInUse,
            await ReadErrorCodeAsync(response));

        var detail = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/admin/courses/{ContentSeeder.DemoCourseId}",
            accessToken);

        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
    }

    [Fact]
    public async Task PublicationIsIdempotentAndControlsLearnerCatalog()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var adminToken = await CreateAdminAndLoginAsync(factory, client);
        var (_, studentToken) = await RegisterStudentAsync(factory, client);

        var course = await CreateCourseAsync(
            client,
            adminToken,
            "Пустой курс",
            string.Empty,
            1);

        var before = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/content/courses",
            studentToken);
        var beforeCourses =
            await ReadAsync<IReadOnlyList<CourseSummaryResponse>>(before);
        Assert.DoesNotContain(beforeCourses, item => item.Id == course.Id);

        var publish = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/admin/courses/{course.Id}/publication",
            adminToken,
            new { isPublished = true });

        Assert.Equal(HttpStatusCode.OK, publish.StatusCode);

        var published = await ReadAsync<CourseAdminSummary>(publish);
        Assert.True(published.IsPublished);
        Assert.Equal(0, published.LessonCount);

        var after = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/content/courses",
            studentToken);
        var afterCourses =
            await ReadAsync<IReadOnlyList<CourseSummaryResponse>>(after);
        Assert.Contains(afterCourses, item => item.Id == course.Id);

        // §3.6: repeating the same value is idempotent.
        var again = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/admin/courses/{course.Id}/publication",
            adminToken,
            new { isPublished = true });

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.True((await ReadAsync<CourseAdminSummary>(again)).IsPublished);

        var unpublish = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/admin/courses/{course.Id}/publication",
            adminToken,
            new { isPublished = false });

        Assert.Equal(HttpStatusCode.OK, unpublish.StatusCode);
        Assert.False((await ReadAsync<CourseAdminSummary>(unpublish)).IsPublished);

        var hidden = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/content/courses",
            studentToken);
        var hiddenCourses =
            await ReadAsync<IReadOnlyList<CourseSummaryResponse>>(hidden);
        Assert.DoesNotContain(hiddenCourses, item => item.Id == course.Id);

        var hiddenDetail = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/content/courses/{course.Id}",
            studentToken);

        Assert.Equal(HttpStatusCode.NotFound, hiddenDetail.StatusCode);
        Assert.Equal(
            ContentErrorCodes.CourseNotPublished,
            await ReadErrorCodeAsync(hiddenDetail));
    }

    [Fact]
    public async Task PublicationRequiresFlagAndKnownCourse()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var missing = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/admin/courses/{Guid.NewGuid()}/publication",
            accessToken,
            new { isPublished = true });

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(
            ContentErrorCodes.CourseNotFound,
            await ReadErrorCodeAsync(missing));

        var course = await CreateCourseAsync(
            client,
            accessToken,
            "Курс",
            string.Empty,
            1);

        var invalid = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/admin/courses/{course.Id}/publication",
            accessToken,
            new { });

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(
            ContentErrorCodes.ValidationError,
            await ReadErrorCodeAsync(invalid));
    }

    [Fact]
    public async Task CreateModuleIsNestedAndDetectsOrderConflict()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/courses/{ContentSeeder.DemoCourseId}/modules",
            accessToken,
            new
            {
                title = "  Новый модуль  ",
                description = "  Описание  ",
                order = 4
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(response.Headers.Location);

        var created = await ReadAsync<ModuleAdminSummary>(response);
        Assert.Equal(ContentSeeder.DemoCourseId, created.CourseId);
        Assert.Equal("Новый модуль", created.Title);
        Assert.Equal("Описание", created.Description);
        Assert.Equal(4, created.Order);
        Assert.Equal(0, created.LessonCount);

        var duplicate = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/courses/{ContentSeeder.DemoCourseId}/modules",
            accessToken,
            new { title = "Дубль", order = 4 });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(
            AdminErrorCodes.OrderConflict,
            await ReadErrorCodeAsync(duplicate));

        var unknownCourse = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/courses/{Guid.NewGuid()}/modules",
            accessToken,
            new { title = "Модуль", order = 1 });

        Assert.Equal(HttpStatusCode.NotFound, unknownCourse.StatusCode);
        Assert.Equal(
            ContentErrorCodes.CourseNotFound,
            await ReadErrorCodeAsync(unknownCourse));

        var invalidOrder = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/courses/{ContentSeeder.DemoCourseId}/modules",
            accessToken,
            new { title = "Модуль", order = 0 });

        Assert.Equal(HttpStatusCode.BadRequest, invalidOrder.StatusCode);
        Assert.Equal(
            ContentErrorCodes.ValidationError,
            await ReadErrorCodeAsync(invalidOrder));
    }

    [Fact]
    public async Task UpdateModuleKeepsCourseAndAllowsSameOrder()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var first = await CreateModuleAsync(
            client,
            accessToken,
            ContentSeeder.DemoCourseId,
            "Первый",
            4);

        var second = await CreateModuleAsync(
            client,
            accessToken,
            ContentSeeder.DemoCourseId,
            "Второй",
            5);

        var sameOrder = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/admin/modules/{first.Id}",
            accessToken,
            new { title = "Первый обновлён", description = "Новое", order = 4 });

        Assert.Equal(HttpStatusCode.OK, sameOrder.StatusCode);

        var updated = await ReadAsync<ModuleAdminSummary>(sameOrder);
        Assert.Equal(first.Id, updated.Id);
        Assert.Equal(ContentSeeder.DemoCourseId, updated.CourseId);
        Assert.Equal("Первый обновлён", updated.Title);

        var conflict = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/admin/modules/{first.Id}",
            accessToken,
            new { title = "Первый", order = second.Order });

        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal(
            AdminErrorCodes.OrderConflict,
            await ReadErrorCodeAsync(conflict));

        var unknown = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/admin/modules/{Guid.NewGuid()}",
            accessToken,
            new { title = "Нет", order = 1 });

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(
            AdminErrorCodes.ModuleNotFound,
            await ReadErrorCodeAsync(unknown));
    }

    [Fact]
    public async Task DeleteModuleWithoutAttemptsReturnsNoContent()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var module = await CreateModuleAsync(
            client,
            accessToken,
            ContentSeeder.DemoCourseId,
            "Временный",
            4);

        var response = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/v1/admin/modules/{module.Id}",
            accessToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var course = await GetCourseAsync(
            client,
            accessToken,
            ContentSeeder.DemoCourseId);

        Assert.DoesNotContain(course.Modules, item => item.Id == module.Id);

        var unknown = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/v1/admin/modules/{Guid.NewGuid()}",
            accessToken);

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(
            AdminErrorCodes.ModuleNotFound,
            await ReadErrorCodeAsync(unknown));
    }

    [Fact]
    public async Task DeleteModuleWithAttemptReturnsContentInUse()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);
        var (userId, _) = await RegisterStudentAsync(factory, client);

        await AddLessonAttemptAsync(factory, userId, ContentSeeder.DemoLessonId);

        var response = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/v1/admin/modules/{ContentSeeder.DemoModuleId}",
            accessToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(
            AdminErrorCodes.ContentInUse,
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task LearnerCatalogStillHidesAnswerKeysAndAcceptsStudent()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, studentToken) = await RegisterStudentAsync(factory, client);

        var response = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/content/lessons/{ContentSeeder.DemoLessonId}",
            studentToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("answerKeyJson", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("isCorrect", raw, StringComparison.Ordinal);

        var courses = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/content/courses",
            studentToken);

        Assert.Equal(HttpStatusCode.OK, courses.StatusCode);
    }

    private static async Task<CourseAdminSummary> CreateCourseAsync(
        HttpClient client,
        string accessToken,
        string title,
        string description,
        int level)
    {
        var response = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/admin/courses",
            accessToken,
            new { title, description, level });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return await ReadAsync<CourseAdminSummary>(response);
    }

    private static async Task<ModuleAdminSummary> CreateModuleAsync(
        HttpClient client,
        string accessToken,
        Guid courseId,
        string title,
        int order)
    {
        var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/courses/{courseId}/modules",
            accessToken,
            new { title, order });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return await ReadAsync<ModuleAdminSummary>(response);
    }

    private static async Task<CourseAdminDetail> GetCourseAsync(
        HttpClient client,
        string accessToken,
        Guid courseId)
    {
        var response = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/admin/courses/{courseId}",
            accessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await ReadAsync<CourseAdminDetail>(response);
    }

    private static async Task AddLessonAttemptAsync(
        ApiFactory factory,
        Guid userId,
        Guid lessonId)
    {
        await WithDbContextAsync(factory, async dbContext =>
        {
            dbContext.LessonAttempts.Add(new LessonAttempt
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                LessonId = lessonId,
                StartedAtUtc = DateTimeOffset.UtcNow
            });
            await dbContext.SaveChangesAsync();
        });
    }

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string url,
        string accessToken,
        object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            accessToken);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return client.SendAsync(request);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
        where T : class
    {
        var value = await response.Content.ReadFromJsonAsync<T>(JsonOptions);
        Assert.NotNull(value);

        return value;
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
        var email = $"admin-student-{Guid.NewGuid():N}@example.com";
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
