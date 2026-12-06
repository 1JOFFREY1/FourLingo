using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Application.Admin;
using FourLingo.Application.Auth;
using FourLingo.Application.Content;
using FourLingo.Domain.Content;
using FourLingo.Domain.Srs;
using FourLingo.Domain.Users;
using FourLingo.Infrastructure.Identity;
using FourLingo.Infrastructure.Persistence;
using FourLingo.IntegrationTests.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FourLingo.IntegrationTests.Admin;

public sealed class AdminLessonsEndpointsTests
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private static readonly (HttpMethod Method, object? Body)[] TagMutationCases =
    [
        (HttpMethod.Get, null),
        (HttpMethod.Put, new { code = "x", name = "X" }),
        (HttpMethod.Delete, null)
    ];

    [Fact]
    public async Task GuestGetsUnauthorized()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/admin/tags");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task StudentGetsForbiddenProblemDetails()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, accessToken) = await RegisterStudentAsync(factory, client);

        var tags = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/admin/tags",
            accessToken);

        Assert.Equal(HttpStatusCode.Forbidden, tags.StatusCode);
        Assert.Equal(
            "application/problem+json",
            tags.Content.Headers.ContentType?.MediaType);
        Assert.Equal(AdminErrorCodes.Forbidden, await ReadErrorCodeAsync(tags));

        var createLesson = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/modules/{ContentSeeder.DemoModuleId}/lessons",
            accessToken,
            new { title = "Нельзя", order = 2, theory = "" });

        Assert.Equal(HttpStatusCode.Forbidden, createLesson.StatusCode);
        Assert.Equal(
            AdminErrorCodes.Forbidden,
            await ReadErrorCodeAsync(createLesson));
    }

    [Fact]
    public async Task CreateLessonIsNestedAndDetectsOrderConflict()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/modules/{ContentSeeder.DemoModuleId}/lessons",
            accessToken,
            new
            {
                title = "  Второй урок  ",
                order = 2,
                theory = "  Новая теория  "
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(response.Headers.Location);

        var created = await ReadAsync<LessonAdminSummary>(response);
        Assert.Equal(ContentSeeder.DemoModuleId, created.ModuleId);
        Assert.Equal("Второй урок", created.Title);
        Assert.Equal(2, created.Order);
        Assert.Equal("Новая теория", created.Theory);
        Assert.Equal(0, created.ExerciseCount);

        var duplicate = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/modules/{ContentSeeder.DemoModuleId}/lessons",
            accessToken,
            new { title = "Дубль", order = 2, theory = "" });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(
            AdminErrorCodes.OrderConflict,
            await ReadErrorCodeAsync(duplicate));

        var unknownModule = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/modules/{Guid.NewGuid()}/lessons",
            accessToken,
            new { title = "Урок", order = 1, theory = "" });

        Assert.Equal(HttpStatusCode.NotFound, unknownModule.StatusCode);
        Assert.Equal(
            AdminErrorCodes.ModuleNotFound,
            await ReadErrorCodeAsync(unknownModule));

        var course = await GetCourseAsync(
            client,
            accessToken,
            ContentSeeder.DemoCourseId);

        var module = Assert.Single(
            course.Modules,
            item => item.Id == ContentSeeder.DemoModuleId);
        Assert.Equal(
            new[] { 1, 2 },
            module.Lessons.Select(lesson => lesson.Order));
    }

    [Theory]
    [InlineData("   ", 2)]
    [InlineData("Урок", 0)]
    public async Task CreateLessonValidatesFields(string title, int order)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/modules/{ContentSeeder.DemoModuleId}/lessons",
            accessToken,
            new { title, order, theory = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            ContentErrorCodes.ValidationError,
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task UpdateLessonReplacesFieldsAndKeepsModule()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var created = await CreateLessonAsync(
            client,
            accessToken,
            ContentSeeder.DemoModuleId,
            "Урок",
            2);

        var response = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/admin/lessons/{created.Id}",
            accessToken,
            new { title = "Обновлён", order = 2, theory = "Новая теория" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updated = await ReadAsync<LessonAdminSummary>(response);
        Assert.Equal(created.Id, updated.Id);
        Assert.Equal(ContentSeeder.DemoModuleId, updated.ModuleId);
        Assert.Equal("Обновлён", updated.Title);
        Assert.Equal("Новая теория", updated.Theory);

        var conflict = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/admin/lessons/{created.Id}",
            accessToken,
            new { title = "Обновлён", order = 1, theory = "" });

        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal(
            AdminErrorCodes.OrderConflict,
            await ReadErrorCodeAsync(conflict));

        var unknown = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/admin/lessons/{Guid.NewGuid()}",
            accessToken,
            new { title = "Нет", order = 1, theory = "" });

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(
            ContentErrorCodes.LessonNotFound,
            await ReadErrorCodeAsync(unknown));
    }

    [Fact]
    public async Task DeleteLessonWithoutAttemptsReturnsNoContent()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var created = await CreateLessonAsync(
            client,
            accessToken,
            ContentSeeder.DemoModuleId,
            "Временный",
            2);

        var response = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/v1/admin/lessons/{created.Id}",
            accessToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var course = await GetCourseAsync(
            client,
            accessToken,
            ContentSeeder.DemoCourseId);

        var module = Assert.Single(
            course.Modules,
            item => item.Id == ContentSeeder.DemoModuleId);
        Assert.DoesNotContain(module.Lessons, lesson => lesson.Id == created.Id);

        var unknown = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/v1/admin/lessons/{Guid.NewGuid()}",
            accessToken);

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(
            ContentErrorCodes.LessonNotFound,
            await ReadErrorCodeAsync(unknown));
    }

    [Fact]
    public async Task DeleteLessonWithAttemptReturnsContentInUse()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);
        var (userId, _) = await RegisterStudentAsync(factory, client);

        await WithDbContextAsync(factory, async dbContext =>
        {
            dbContext.LessonAttempts.Add(new LessonAttempt
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                LessonId = ContentSeeder.DemoLessonId,
                StartedAtUtc = DateTimeOffset.UtcNow
            });
            await dbContext.SaveChangesAsync();
        });

        var response = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/v1/admin/lessons/{ContentSeeder.DemoLessonId}",
            accessToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(
            AdminErrorCodes.ContentInUse,
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task CreateChoiceExerciseReturnsServerFields()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/lessons/{ContentSeeder.DemoLessonId}/exercises",
            accessToken,
            new
            {
                order = 6,
                type = "choice",
                prompt = "  Выберите приветствие  ",
                answerKeyJson = (string?)null,
                tagCodes = new[] { "greetings" },
                options = new[]
                {
                    new { order = 1, text = "Hello", isCorrect = true },
                    new { order = 2, text = "Bye", isCorrect = false }
                }
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null(response.Headers.Location);

        var created = await ReadAsync<ExerciseAdmin>(response);
        Assert.Equal(ContentSeeder.DemoLessonId, created.LessonId);
        Assert.Equal("choice", created.Type);
        Assert.Equal("Выберите приветствие", created.Prompt);
        Assert.Null(created.AnswerKeyJson);
        Assert.Equal(new[] { "greetings" }, created.TagCodes);
        Assert.Equal(new[] { 1, 2 }, created.Options.Select(option => option.Order));
        Assert.Equal(
            new[] { true, false },
            created.Options.Select(option => option.IsCorrect));
        Assert.All(created.Options, option => Assert.NotEqual(Guid.Empty, option.Id));

        var course = await GetCourseAsync(
            client,
            accessToken,
            ContentSeeder.DemoCourseId);

        var module = Assert.Single(
            course.Modules,
            item => item.Id == ContentSeeder.DemoModuleId);
        var lesson = Assert.Single(
            module.Lessons,
            item => item.Id == ContentSeeder.DemoLessonId);

        Assert.Equal(6, lesson.ExerciseCount);
        Assert.Contains(lesson.Exercises, item => item.Id == created.Id);
    }

    [Fact]
    public async Task CreateTranslationExerciseStoresAnswerKey()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/lessons/{ContentSeeder.DemoLessonId}/exercises",
            accessToken,
            new
            {
                order = 6,
                type = "translation",
                prompt = "Переведите: привет",
                answerKeyJson = "[\"hello\",\"hi\"]",
                tagCodes = Array.Empty<string>(),
                options = Array.Empty<object>()
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await ReadAsync<ExerciseAdmin>(response);
        Assert.Equal("translation", created.Type);
        Assert.Equal("[\"hello\",\"hi\"]", created.AnswerKeyJson);
        Assert.Empty(created.Options);
        Assert.Empty(created.TagCodes);
    }

    [Fact]
    public async Task CreateMatchingExerciseStoresPairObject()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/lessons/{ContentSeeder.DemoLessonId}/exercises",
            accessToken,
            new
            {
                order = 6,
                type = "matching",
                prompt = "Сопоставьте",
                answerKeyJson = "{\"hello\":\"привет\",\"bye\":\"пока\"}",
                tagCodes = new[] { "greetings" },
                options = Array.Empty<object>()
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await ReadAsync<ExerciseAdmin>(response);
        Assert.Equal("matching", created.Type);
        Assert.Equal(
            "{\"hello\":\"привет\",\"bye\":\"пока\"}",
            created.AnswerKeyJson);
        Assert.Empty(created.Options);
    }

    [Fact]
    public async Task CreateExerciseDetectsUnknownTagLessonAndOrder()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var unknownTag = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/lessons/{ContentSeeder.DemoLessonId}/exercises",
            accessToken,
            new
            {
                order = 6,
                type = "translation",
                prompt = "Текст",
                answerKeyJson = "[\"ok\"]",
                tagCodes = new[] { "no_such_tag" },
                options = Array.Empty<object>()
            });

        Assert.Equal(HttpStatusCode.NotFound, unknownTag.StatusCode);
        Assert.Equal(
            AdminErrorCodes.TopicTagNotFound,
            await ReadErrorCodeAsync(unknownTag));

        var unknownLesson = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/lessons/{Guid.NewGuid()}/exercises",
            accessToken,
            new
            {
                order = 1,
                type = "translation",
                prompt = "Текст",
                answerKeyJson = "[\"ok\"]"
            });

        Assert.Equal(HttpStatusCode.NotFound, unknownLesson.StatusCode);
        Assert.Equal(
            ContentErrorCodes.LessonNotFound,
            await ReadErrorCodeAsync(unknownLesson));

        var orderConflict = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/lessons/{ContentSeeder.DemoLessonId}/exercises",
            accessToken,
            new
            {
                order = 1,
                type = "translation",
                prompt = "Текст",
                answerKeyJson = "[\"ok\"]"
            });

        Assert.Equal(HttpStatusCode.Conflict, orderConflict.StatusCode);
        Assert.Equal(
            AdminErrorCodes.OrderConflict,
            await ReadErrorCodeAsync(orderConflict));
    }

    [Fact]
    public async Task UpdateExerciseReplacesOptionsAndTagsWholesale()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var created = await CreateChoiceExerciseAsync(
            client,
            accessToken,
            order: 6,
            tagCodes: new[] { "greetings" });

        var oldOptionIds = created.Options.Select(option => option.Id).ToList();

        // tagCodes and options are omitted on purpose: §6.2/§12.2 says an
        // absent collection means "empty", not "keep the old one".
        var response = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/admin/exercises/{created.Id}",
            accessToken,
            new
            {
                order = 6,
                type = "choice",
                prompt = "Новый вопрос",
                options = new[]
                {
                    new { order = 1, text = "One", isCorrect = false },
                    new { order = 2, text = "Two", isCorrect = true },
                    new { order = 3, text = "Three", isCorrect = false }
                }
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updated = await ReadAsync<ExerciseAdmin>(response);
        Assert.Equal("Новый вопрос", updated.Prompt);
        Assert.Empty(updated.TagCodes);
        Assert.Equal(3, updated.Options.Count);
        Assert.All(
            updated.Options,
            option => Assert.DoesNotContain(option.Id, oldOptionIds));

        await WithDbContextAsync(factory, async dbContext =>
        {
            Assert.False(await dbContext.ExerciseOptions
                .AnyAsync(option => oldOptionIds.Contains(option.Id)));
            Assert.False(await dbContext.ExerciseTags
                .AnyAsync(link => link.ExerciseId == created.Id));
        });
    }

    [Fact]
    public async Task UpdateExerciseToTextTypeClearsOptions()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var created = await CreateChoiceExerciseAsync(
            client,
            accessToken,
            order: 6,
            tagCodes: new[] { "greetings" });

        var response = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/admin/exercises/{created.Id}",
            accessToken,
            new
            {
                order = 6,
                type = "fill_blank",
                prompt = "Заполните пропуск",
                answerKeyJson = "[\"morning\"]"
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updated = await ReadAsync<ExerciseAdmin>(response);
        Assert.Equal("fill_blank", updated.Type);
        Assert.Equal("[\"morning\"]", updated.AnswerKeyJson);
        Assert.Empty(updated.Options);
        Assert.Empty(updated.TagCodes);
    }

    [Fact]
    public async Task UpdateExerciseChangesTypeWithoutReevaluatingHistory()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);
        var (userId, _) = await RegisterStudentAsync(factory, client);

        var choiceExerciseId = await FindExerciseIdAsync(
            factory,
            ContentSeeder.DemoLessonId,
            order: 1);

        var attemptId = Guid.NewGuid();

        await WithDbContextAsync(factory, async dbContext =>
        {
            var now = DateTimeOffset.UtcNow;
            var lessonAttempt = new LessonAttempt
            {
                Id = attemptId,
                UserId = userId,
                LessonId = ContentSeeder.DemoLessonId,
                StartedAtUtc = now.AddMinutes(-5),
                CompletedAtUtc = now,
                CorrectCount = 1,
                Score = 100,
                Passed = true
            };

            dbContext.LessonAttempts.Add(lessonAttempt);
            dbContext.ExerciseAttempts.Add(new ExerciseAttempt
            {
                Id = Guid.NewGuid(),
                LessonAttemptId = attemptId,
                ExerciseId = choiceExerciseId,
                Order = 1,
                AnswerJson = "{\"optionId\":\"old\"}",
                IsCorrect = true,
                AnsweredAtUtc = now,
                XpEarned = 10
            });

            await dbContext.SaveChangesAsync();
        });

        var response = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/admin/exercises/{choiceExerciseId}",
            accessToken,
            new
            {
                order = 1,
                type = "translation",
                prompt = "Новый тип",
                answerKeyJson = "[\"hello\"]"
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "translation",
            (await ReadAsync<ExerciseAdmin>(response)).Type);

        // §13 п. 23: history is a snapshot and is not re-graded by a content edit.
        await WithDbContextAsync(factory, async dbContext =>
        {
            var attempt = await dbContext.ExerciseAttempts
                .SingleAsync(item => item.LessonAttemptId == attemptId);

            Assert.True(attempt.IsCorrect);
            Assert.Equal("{\"optionId\":\"old\"}", attempt.AnswerJson);
            Assert.Equal(10, attempt.XpEarned);

            var lessonAttempt = await dbContext.LessonAttempts
                .SingleAsync(item => item.Id == attemptId);

            Assert.Equal(100, lessonAttempt.Score);
            Assert.True(lessonAttempt.Passed);
        });
    }

    [Fact]
    public async Task DeleteExerciseWithAttemptReturnsContentInUse()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);
        var (userId, _) = await RegisterStudentAsync(factory, client);

        var exerciseId = await FindExerciseIdAsync(
            factory,
            ContentSeeder.DemoLessonId,
            order: 1);

        await AddAttemptAsync(factory, userId, exerciseId);

        var response = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/v1/admin/exercises/{exerciseId}",
            accessToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(
            AdminErrorCodes.ContentInUse,
            await ReadErrorCodeAsync(response));

        var unknown = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/v1/admin/exercises/{Guid.NewGuid()}",
            accessToken);

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(
            ContentErrorCodes.ExerciseNotFound,
            await ReadErrorCodeAsync(unknown));
    }

    [Fact]
    public async Task DeleteExerciseWithoutAttemptsKeepsSrsCards()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);
        var (userId, _) = await RegisterStudentAsync(factory, client);

        var created = await CreateChoiceExerciseAsync(
            client,
            accessToken,
            order: 6,
            tagCodes: new[] { "greetings" });

        var cardId = Guid.NewGuid();

        await WithDbContextAsync(factory, async dbContext =>
        {
            var now = DateTimeOffset.UtcNow;
            dbContext.SrsCards.Add(new SrsCard
            {
                Id = cardId,
                UserId = userId,
                SourceExerciseId = created.Id,
                TagCode = "greetings",
                TagName = "Приветствия",
                Prompt = created.Prompt,
                Answer = "Hello",
                Ease = 2.5m,
                IntervalDays = 1,
                Repetitions = 1,
                NextReviewAtUtc = now.AddDays(1),
                CreatedAtUtc = now
            });
            await dbContext.SaveChangesAsync();
        });

        var response = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/v1/admin/exercises/{created.Id}",
            accessToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        // §6.3: SRS cards are snapshots with no FK, so they survive the delete.
        await WithDbContextAsync(factory, async dbContext =>
        {
            Assert.True(await dbContext.SrsCards
                .AnyAsync(card => card.Id == cardId));
            Assert.False(await dbContext.Exercises
                .AnyAsync(exercise => exercise.Id == created.Id));
        });
    }

    [Theory]
    [InlineData("choice", null, 2, 1, true)]
    [InlineData("choice", null, 1, 0, false)]
    [InlineData("choice", "[\"x\"]", 2, 1, false)]
    [InlineData("choice", null, 2, 2, false)]
    [InlineData("translation", "[\"ok\"]", 0, 0, true)]
    [InlineData("translation", null, 0, 0, false)]
    [InlineData("translation", "[]", 0, 0, false)]
    [InlineData("translation", "[\"ok\", 5]", 0, 0, false)]
    [InlineData("translation", "[", 0, 0, false)]
    [InlineData("matching", "{\"a\":\"b\",\"c\":\"d\"}", 0, 0, true)]
    [InlineData("matching", "{\"a\":\"b\"}", 0, 0, false)]
    [InlineData("matching", "[\"a\",\"b\"]", 0, 0, false)]
    public async Task ExerciseValidationEnforcesTypeInvariants(
        string type,
        string? answerKeyJson,
        int optionCount,
        int correctCount,
        bool expectedSuccess)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var options = Enumerable
            .Range(1, optionCount)
            .Select(index => new
            {
                order = index,
                text = $"Вариант {index}",
                isCorrect = index <= correctCount
            })
            .ToArray();

        var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/lessons/{ContentSeeder.DemoLessonId}/exercises",
            accessToken,
            new
            {
                order = 6,
                type,
                prompt = "Текст",
                answerKeyJson,
                tagCodes = Array.Empty<string>(),
                options
            });

        if (expectedSuccess)
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return;
        }

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            ContentErrorCodes.ValidationError,
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task ExerciseValidationRejectsBadTagCodes()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var tooMany = Enumerable
            .Range(1, 11)
            .Select(index => $"tag_{index}")
            .ToArray();

        var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/lessons/{ContentSeeder.DemoLessonId}/exercises",
            accessToken,
            new
            {
                order = 6,
                type = "translation",
                prompt = "Текст",
                answerKeyJson = "[\"ok\"]",
                tagCodes = tooMany
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            ContentErrorCodes.ValidationError,
            await ReadErrorCodeAsync(response));

        var duplicate = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/lessons/{ContentSeeder.DemoLessonId}/exercises",
            accessToken,
            new
            {
                order = 6,
                type = "translation",
                prompt = "Текст",
                answerKeyJson = "[\"ok\"]",
                tagCodes = new[] { "greetings", "greetings" }
            });

        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.Equal(
            ContentErrorCodes.ValidationError,
            await ReadErrorCodeAsync(duplicate));
    }

    [Fact]
    public async Task TagsCrudWithExerciseCountAndOrdering()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var list = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/admin/tags",
            accessToken);

        Assert.Equal(HttpStatusCode.OK, list.StatusCode);

        var seeded = await ReadAsync<IReadOnlyList<TopicTagAdmin>>(list);
        var greetings = Assert.Single(
            seeded,
            tag => tag.Code == "greetings");
        Assert.Equal(5, greetings.ExerciseCount);

        var created = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/admin/tags",
            accessToken,
            new { code = "travel", name = "  Путешествия  " });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var tag = await ReadAsync<TopicTagAdmin>(created);
        Assert.Equal("travel", tag.Code);
        Assert.Equal("Путешествия", tag.Name);
        Assert.Equal(0, tag.ExerciseCount);

        var location = created.Headers.Location?.OriginalString;
        Assert.NotNull(location);
        Assert.EndsWith($"/api/v1/admin/tags/{tag.Id}", location, StringComparison.Ordinal);

        var detail = await SendAsync(
            client,
            HttpMethod.Get,
            location,
            accessToken);

        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);

        var duplicate = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/admin/tags",
            accessToken,
            new { code = "travel", name = "Дубль" });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(
            AdminErrorCodes.TagCodeTaken,
            await ReadErrorCodeAsync(duplicate));

        var updated = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/admin/tags/{tag.Id}",
            accessToken,
            new { code = "travelling", name = "Поездки" });

        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        var updatedTag = await ReadAsync<TopicTagAdmin>(updated);
        Assert.Equal("travelling", updatedTag.Code);
        Assert.Equal("Поездки", updatedTag.Name);

        var codeTaken = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/admin/tags/{tag.Id}",
            accessToken,
            new { code = "greetings", name = "Поездки" });

        Assert.Equal(HttpStatusCode.Conflict, codeTaken.StatusCode);
        Assert.Equal(
            AdminErrorCodes.TagCodeTaken,
            await ReadErrorCodeAsync(codeTaken));

        var ordered = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/admin/tags",
            accessToken);

        var codes = (await ReadAsync<IReadOnlyList<TopicTagAdmin>>(ordered))
            .Select(item => item.Code)
            .ToList();

        Assert.Equal(
            codes.OrderBy(code => code, StringComparer.Ordinal),
            codes);

        var deleted = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/v1/admin/tags/{tag.Id}",
            accessToken);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        var gone = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/admin/tags/{tag.Id}",
            accessToken);

        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        Assert.Equal(
            AdminErrorCodes.TopicTagNotFound,
            await ReadErrorCodeAsync(gone));
    }

    [Theory]
    [InlineData("Bad-Code", "Имя")]
    [InlineData("1bad", "Имя")]
    [InlineData("good_code", "   ")]
    public async Task TagValidationRejectsBadFields(string code, string name)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var response = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/admin/tags",
            accessToken,
            new { code, name });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            ContentErrorCodes.ValidationError,
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task DeleteLinkedTagReturnsContentInUse()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);

        var response = await SendAsync(
            client,
            HttpMethod.Delete,
            "/api/v1/admin/tags/a1000000-0000-4000-8000-000000000004",
            accessToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(
            AdminErrorCodes.ContentInUse,
            await ReadErrorCodeAsync(response));

        var detail = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/admin/tags/a1000000-0000-4000-8000-000000000004",
            accessToken);

        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
    }

    [Fact]
    public async Task UnknownTagReturnsTopicTagNotFound()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var accessToken = await CreateAdminAndLoginAsync(factory, client);
        var tagId = Guid.NewGuid();

        foreach (var (method, body) in TagMutationCases)
        {
            var response = await SendAsync(
                client,
                method,
                $"/api/v1/admin/tags/{tagId}",
                accessToken,
                body);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal(
                AdminErrorCodes.TopicTagNotFound,
                await ReadErrorCodeAsync(response));
        }
    }

    [Fact]
    public async Task CourseTreeAndLearnerCatalogStayIntact()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var adminToken = await CreateAdminAndLoginAsync(factory, client);
        var (_, studentToken) = await RegisterStudentAsync(factory, client);

        var course = await GetCourseAsync(
            client,
            adminToken,
            ContentSeeder.DemoCourseId);

        Assert.True(course.IsPublished);
        var module = Assert.Single(
            course.Modules,
            item => item.Id == ContentSeeder.DemoModuleId);
        var lesson = Assert.Single(
            module.Lessons,
            item => item.Id == ContentSeeder.DemoLessonId);
        Assert.Equal(5, lesson.ExerciseCount);

        var learnerLesson = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/content/lessons/{ContentSeeder.DemoLessonId}",
            studentToken);

        Assert.Equal(HttpStatusCode.OK, learnerLesson.StatusCode);

        var raw = await learnerLesson.Content.ReadAsStringAsync();
        Assert.DoesNotContain("answerKeyJson", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("isCorrect", raw, StringComparison.Ordinal);

        var adminCourses = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/admin/courses",
            adminToken);

        Assert.Equal(HttpStatusCode.OK, adminCourses.StatusCode);
    }

    private static async Task<ExerciseAdmin> CreateChoiceExerciseAsync(
        HttpClient client,
        string accessToken,
        int order,
        IReadOnlyList<string> tagCodes)
    {
        var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/lessons/{ContentSeeder.DemoLessonId}/exercises",
            accessToken,
            new
            {
                order,
                type = "choice",
                prompt = "Вопрос",
                answerKeyJson = (string?)null,
                tagCodes,
                options = new[]
                {
                    new { order = 1, text = "A", isCorrect = true },
                    new { order = 2, text = "B", isCorrect = false }
                }
            });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return await ReadAsync<ExerciseAdmin>(response);
    }

    private static async Task<LessonAdminSummary> CreateLessonAsync(
        HttpClient client,
        string accessToken,
        Guid moduleId,
        string title,
        int order)
    {
        var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/modules/{moduleId}/lessons",
            accessToken,
            new { title, order, theory = string.Empty });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return await ReadAsync<LessonAdminSummary>(response);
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

    private static async Task<Guid> FindExerciseIdAsync(
        ApiFactory factory,
        Guid lessonId,
        int order)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await dbContext.Exercises
            .Where(exercise => exercise.LessonId == lessonId && exercise.Order == order)
            .Select(exercise => exercise.Id)
            .SingleAsync();
    }

    private static async Task AddAttemptAsync(
        ApiFactory factory,
        Guid userId,
        Guid exerciseId)
    {
        await WithDbContextAsync(factory, async dbContext =>
        {
            var now = DateTimeOffset.UtcNow;
            var lessonAttemptId = Guid.NewGuid();

            dbContext.LessonAttempts.Add(new LessonAttempt
            {
                Id = lessonAttemptId,
                UserId = userId,
                LessonId = ContentSeeder.DemoLessonId,
                StartedAtUtc = now.AddMinutes(-5),
                CompletedAtUtc = now,
                CorrectCount = 1,
                Score = 100,
                Passed = true
            });

            dbContext.ExerciseAttempts.Add(new ExerciseAttempt
            {
                Id = Guid.NewGuid(),
                LessonAttemptId = lessonAttemptId,
                ExerciseId = exerciseId,
                Order = 1,
                AnswerJson = "{\"optionId\":\"old\"}",
                IsCorrect = true,
                AnsweredAtUtc = now,
                XpEarned = 10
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
        var email = $"admin-lessons-{Guid.NewGuid():N}@example.com";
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
        var email = $"admin-lessons-{Guid.NewGuid():N}@example.com";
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
