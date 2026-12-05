using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Application.Auth;
using FourLingo.Application.Content;
using FourLingo.Application.Progress;
using FourLingo.Application.Recommendations;
using FourLingo.Domain.Content;
using FourLingo.Infrastructure.Persistence;
using FourLingo.IntegrationTests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FourLingo.IntegrationTests.Recommendations;

public sealed class RecommendationsEndpointsTests
{
    private const string RecommendationsUrl = "/api/v1/recommendations";

    private const string EmptyMessage = "Пройдите уроки — здесь появятся рекомендации";

    private static readonly Guid UnpublishedCourseId =
        Guid.Parse("b1000000-0000-4000-8000-000000000001");

    private static readonly Guid UnpublishedModuleId =
        Guid.Parse("b1000000-0000-4000-8000-000000000002");

    private static readonly Guid UnpublishedLessonId =
        Guid.Parse("b1000000-0000-4000-8000-000000000003");

    private static readonly Guid[] UnpublishedExerciseIds =
    [
        Guid.Parse("b1000000-0000-4000-8000-000000000010"),
        Guid.Parse("b1000000-0000-4000-8000-000000000011"),
        Guid.Parse("b1000000-0000-4000-8000-000000000012"),
        Guid.Parse("b1000000-0000-4000-8000-000000000013"),
        Guid.Parse("b1000000-0000-4000-8000-000000000014")
    ];

    private static readonly Guid CourseId =
        Guid.Parse("b2000000-0000-4000-8000-000000000001");

    private static readonly Guid ModuleId =
        Guid.Parse("b2000000-0000-4000-8000-000000000002");

    private static readonly Guid PoliteLessonId =
        Guid.Parse("b2000000-0000-4000-8000-000000000003");

    private static readonly Guid PoliteNextLessonId =
        Guid.Parse("b2000000-0000-4000-8000-000000000004");

    private static readonly Guid TravelLessonId =
        Guid.Parse("b2000000-0000-4000-8000-000000000005");

    private static readonly Guid PoliteTagId =
        Guid.Parse("b2000000-0000-4000-8000-000000000030");

    private static readonly Guid TravelTagId =
        Guid.Parse("b2000000-0000-4000-8000-000000000031");

    private static readonly Guid[] PoliteExerciseIds =
    [
        Guid.Parse("b2000000-0000-4000-8000-000000000010"),
        Guid.Parse("b2000000-0000-4000-8000-000000000011"),
        Guid.Parse("b2000000-0000-4000-8000-000000000012"),
        Guid.Parse("b2000000-0000-4000-8000-000000000013"),
        Guid.Parse("b2000000-0000-4000-8000-000000000014")
    ];

    private static readonly Guid PoliteNextExerciseId =
        Guid.Parse("b2000000-0000-4000-8000-000000000015");

    private static readonly Guid[] TravelExerciseIds =
    [
        Guid.Parse("b2000000-0000-4000-8000-000000000020"),
        Guid.Parse("b2000000-0000-4000-8000-000000000021"),
        Guid.Parse("b2000000-0000-4000-8000-000000000022"),
        Guid.Parse("b2000000-0000-4000-8000-000000000023"),
        Guid.Parse("b2000000-0000-4000-8000-000000000024")
    ];

    private static readonly Guid[] DemoExerciseIds =
    [
        Guid.Parse("a1000000-0000-4000-8000-000000000010"),
        Guid.Parse("a1000000-0000-4000-8000-000000000011"),
        Guid.Parse("a1000000-0000-4000-8000-000000000012"),
        Guid.Parse("a1000000-0000-4000-8000-000000000013"),
        Guid.Parse("a1000000-0000-4000-8000-000000000014")
    ];

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task GuestCannotReadRecommendations()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(RecommendationsUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("21")]
    [InlineData("-1")]
    public async Task OutOfRangeLimitReturnsValidationError(string limit)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var response = await SendJsonAsync(
            client,
            token,
            HttpMethod.Get,
            $"{RecommendationsUrl}?limit={limit}",
            body: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            ContentErrorCodes.ValidationError,
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task NonNumericLimitReturnsValidationError()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var response = await SendJsonAsync(
            client,
            token,
            HttpMethod.Get,
            $"{RecommendationsUrl}?limit=abc",
            body: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            ContentErrorCodes.ValidationError,
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task NewUserGetsTheEmptyStateMessage()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var response = await SendJsonAsync(
            client,
            token,
            HttpMethod.Get,
            RecommendationsUrl,
            body: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        Assert.Equal(0, root.GetProperty("items").GetArrayLength());
        Assert.Equal(EmptyMessage, root.GetProperty("message").GetString());
    }

    [Fact]
    public async Task WeakTopicPointsAtTheFirstPublishedExercise()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);
        await SeedContentAsync(factory);

        // 2 of 5 correct = 40%, enough answers; the lesson stays in progress.
        await SeedAttemptAsync(
            factory,
            userId,
            PoliteLessonId,
            PoliteExerciseIds,
            correctCount: 2,
            completed: false);

        var response = await SendJsonAsync(
            client,
            token,
            HttpMethod.Get,
            RecommendationsUrl,
            body: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        var item = Assert.Single(root.GetProperty("items").EnumerateArray());

        Assert.Equal("polite_forms", item.GetProperty("tagCode").GetString());
        Assert.Equal("Вежливые формы", item.GetProperty("tagName").GetString());
        Assert.Equal(40, item.GetProperty("accuracyPercent").GetInt32());
        Assert.Equal(5, item.GetProperty("answeredCount").GetInt32());
        Assert.Equal(
            "Точность 40% по теме «Вежливые формы» — ниже порога 60%",
            item.GetProperty("reason").GetString());

        // The unpublished course has the same topic and sorts first, so a
        // suggestion that skips it proves the Course.IsPublished filter.
        Assert.Equal(PoliteLessonId, item.GetProperty("suggestedLessonId").GetGuid());
        Assert.Equal(PoliteExerciseIds[0], item.GetProperty("suggestedExerciseId").GetGuid());

        // §5.2: message is present only for an empty list.
        Assert.False(root.TryGetProperty("message", out _));
    }

    [Fact]
    public async Task BoundaryAndSmallSampleAreNotRecommended()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        await SeedContentAsync(factory);

        var (boundaryUserId, boundaryToken) = await RegisterStudentAsync(factory, client);
        // 3 of 5 = exactly 60%: the rule is strict "< 60".
        await SeedAttemptAsync(
            factory,
            boundaryUserId,
            PoliteLessonId,
            PoliteExerciseIds,
            correctCount: 3,
            completed: false);

        var (smallSampleUserId, smallSampleToken) = await RegisterStudentAsync(factory, client);
        // Four wrong answers are still a small sample.
        await SeedAttemptAsync(
            factory,
            smallSampleUserId,
            PoliteLessonId,
            PoliteExerciseIds[..4],
            correctCount: 0,
            completed: false);

        foreach (var token in new[] { boundaryToken, smallSampleToken })
        {
            var items = await GetRecommendationsAsync(client, token, RecommendationsUrl);

            Assert.Empty(items);
        }
    }

    [Fact]
    public async Task ItemsAreSortedByAccuracyThenCodeAndCutByLimit()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);
        await SeedContentAsync(factory);

        // greetings and travel both at 0%, polite_forms at 40%.
        await SeedAttemptAsync(
            factory,
            userId,
            ContentSeeder.DemoLessonId,
            DemoExerciseIds,
            correctCount: 0,
            completed: true);
        await SeedAttemptAsync(
            factory,
            userId,
            TravelLessonId,
            TravelExerciseIds,
            correctCount: 0,
            completed: true);
        await SeedAttemptAsync(
            factory,
            userId,
            PoliteLessonId,
            PoliteExerciseIds,
            correctCount: 2,
            completed: false);

        var all = await GetRecommendationsAsync(client, token, RecommendationsUrl);

        Assert.Equal(
            ["greetings", "travel", "polite_forms"],
            all.Select(item => item.TagCode));
        Assert.Equal([0, 0, 40], all.Select(item => item.AccuracyPercent));

        var two = await GetRecommendationsAsync(client, token, $"{RecommendationsUrl}?limit=2");

        Assert.Equal(["greetings", "travel"], two.Select(item => item.TagCode));

        var one = await GetRecommendationsAsync(client, token, $"{RecommendationsUrl}?limit=1");

        Assert.Equal(["greetings"], one.Select(item => item.TagCode));
    }

    [Fact]
    public async Task DefaultLimitIsFive()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);
        await SeedManyWeakTopicsAsync(factory, userId);

        var defaultLimit = await GetRecommendationsAsync(client, token, RecommendationsUrl);

        Assert.Equal(5, defaultLimit.Count);
        Assert.Equal(
            ["topic_1", "topic_2", "topic_3", "topic_4", "topic_5"],
            defaultLimit.Select(item => item.TagCode));

        // 20 is the upper bound of the accepted range and returns everything.
        var maximum = await GetRecommendationsAsync(client, token, $"{RecommendationsUrl}?limit=20");

        Assert.Equal(6, maximum.Count);
    }

    [Fact]
    public async Task SuggestionMovesToTheNextLessonAndThenDisappears()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);
        await SeedContentAsync(factory);

        // The first polite lesson is passed: the link moves to the next one.
        await SeedAttemptAsync(
            factory,
            userId,
            PoliteLessonId,
            PoliteExerciseIds,
            correctCount: 0,
            completed: true);

        var afterFirst = await GetRecommendationsAsync(client, token, RecommendationsUrl);
        var item = Assert.Single(afterFirst);

        Assert.Equal("polite_forms", item.TagCode);
        Assert.Equal(PoliteNextLessonId, item.SuggestedLessonId);
        Assert.Equal(PoliteNextExerciseId, item.SuggestedExerciseId);

        // All published polite lessons are passed now: the weak topic stays in
        // the list with null links (§8 п. 7).
        await SeedAttemptAsync(
            factory,
            userId,
            PoliteNextLessonId,
            [PoliteNextExerciseId],
            correctCount: 0,
            completed: true);

        var afterAll = await GetRecommendationsAsync(client, token, RecommendationsUrl);
        item = Assert.Single(afterAll);

        Assert.Equal(6, item.AnsweredCount);
        Assert.Null(item.SuggestedLessonId);
        Assert.Null(item.SuggestedExerciseId);
    }

    [Fact]
    public async Task RecommendationsAgreeWithProgressTopics()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);
        await SeedContentAsync(factory);

        // Two weak topics and one exactly at the 60% boundary.
        await SeedAttemptAsync(
            factory,
            userId,
            ContentSeeder.DemoLessonId,
            DemoExerciseIds,
            correctCount: 0,
            completed: true);
        await SeedAttemptAsync(
            factory,
            userId,
            TravelLessonId,
            TravelExerciseIds,
            correctCount: 0,
            completed: true);
        await SeedAttemptAsync(
            factory,
            userId,
            PoliteLessonId,
            PoliteExerciseIds,
            correctCount: 3,
            completed: false);

        var topics = await GetAsync<TopicsResponse>(
            client,
            token,
            "/api/v1/progress/topics");
        var recommendations = await GetRecommendationsAsync(client, token, RecommendationsUrl);

        var weakTopics = topics.Topics
            .Where(topic => topic.Weak)
            .ToList();

        Assert.Equal(["greetings", "travel"], weakTopics.Select(topic => topic.Code));
        Assert.Equal(weakTopics.Select(topic => topic.Code), recommendations.Select(item => item.TagCode));

        foreach (var (topic, item) in weakTopics.Zip(recommendations))
        {
            Assert.Equal(topic.AccuracyPercent, item.AccuracyPercent);
            Assert.Equal(topic.AnsweredCount, item.AnsweredCount);
        }

        // The 60% topic is neither weak in progress nor recommended.
        Assert.DoesNotContain(recommendations, item => item.TagCode == "polite_forms");
    }

    /// <summary>
    /// Published course with two lessons on <c>polite_forms</c> and one on
    /// <c>travel</c>, plus an unpublished course on <c>polite_forms</c> whose
    /// ids sort first — so ignoring it is observable.
    /// </summary>
    private static async Task SeedContentAsync(ApiFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var politeTag = new TopicTag
        {
            Id = PoliteTagId,
            Code = "polite_forms",
            Name = "Вежливые формы"
        };

        var travelTag = new TopicTag
        {
            Id = TravelTagId,
            Code = "travel",
            Name = "Путешествия"
        };

        var politeLesson = CreateLesson(
            PoliteLessonId,
            ModuleId,
            order: 1,
            "Вежливые формы",
            politeTag,
            PoliteExerciseIds);
        var politeNextLesson = CreateLesson(
            PoliteNextLessonId,
            ModuleId,
            order: 2,
            "Вежливые формы: повторение",
            politeTag,
            [PoliteNextExerciseId]);
        var travelLesson = CreateLesson(
            TravelLessonId,
            ModuleId,
            order: 3,
            "Путешествия",
            travelTag,
            TravelExerciseIds);

        var module = new Module
        {
            Id = ModuleId,
            CourseId = CourseId,
            Title = "Дополнительный модуль",
            Description = "Тестовый модуль рекомендаций",
            Order = 1,
            Lessons = [politeLesson, politeNextLesson, travelLesson]
        };

        var course = new Course
        {
            Id = CourseId,
            Title = "Дополнительный A1",
            Description = "Тестовый курс рекомендаций",
            Level = 1,
            IsPublished = true,
            Modules = [module]
        };

        var unpublishedLesson = CreateLesson(
            UnpublishedLessonId,
            UnpublishedModuleId,
            order: 1,
            "Черновик",
            politeTag,
            UnpublishedExerciseIds);
        var unpublishedModule = new Module
        {
            Id = UnpublishedModuleId,
            CourseId = UnpublishedCourseId,
            Title = "Черновик",
            Description = "Неопубликованный модуль",
            Order = 1,
            Lessons = [unpublishedLesson]
        };
        var unpublishedCourse = new Course
        {
            Id = UnpublishedCourseId,
            Title = "Черновик A1",
            Description = "Неопубликованный курс",
            Level = 1,
            IsPublished = false,
            Modules = [unpublishedModule]
        };

        dbContext.TopicTags.AddRange(politeTag, travelTag);
        dbContext.Courses.AddRange(course, unpublishedCourse);

        await dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Six published lessons, one topic each, with five wrong answers per
    /// topic: enough to check the default and maximum limits.
    /// </summary>
    private static async Task SeedManyWeakTopicsAsync(ApiFactory factory, Guid userId)
    {
        var seeded = new List<(Guid LessonId, List<Guid> ExerciseIds)>();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var courseId = Guid.NewGuid();
            var moduleId = Guid.NewGuid();
            var module = new Module
            {
                Id = moduleId,
                CourseId = courseId,
                Title = "Много тем",
                Description = "Тестовый модуль для лимитов",
                Order = 1
            };

            for (var topicIndex = 1; topicIndex <= 6; topicIndex++)
            {
                var tag = new TopicTag
                {
                    Id = Guid.NewGuid(),
                    Code = $"topic_{topicIndex}",
                    Name = $"Тема {topicIndex}"
                };
                var lessonId = Guid.NewGuid();
                var exercises = Enumerable.Range(1, 5)
                    .Select(index => new Exercise
                    {
                        Id = Guid.NewGuid(),
                        LessonId = lessonId,
                        Order = index,
                        Type = ExerciseType.Choice,
                        Prompt = $"Упражнение {index}"
                    })
                    .ToList();

                foreach (var exercise in exercises)
                {
                    exercise.Tags.Add(new ExerciseTag
                    {
                        ExerciseId = exercise.Id,
                        TopicTag = tag
                    });
                }

                module.Lessons.Add(new Lesson
                {
                    Id = lessonId,
                    ModuleId = moduleId,
                    Title = $"Урок {topicIndex}",
                    Order = topicIndex,
                    Theory = "Теория",
                    Exercises = exercises
                });

                seeded.Add((lessonId, exercises.Select(exercise => exercise.Id).ToList()));
            }

            dbContext.Courses.Add(new Course
            {
                Id = courseId,
                Title = "Много тем A1",
                Description = "Тестовый курс для лимитов",
                Level = 1,
                IsPublished = true,
                Modules = [module]
            });

            await dbContext.SaveChangesAsync();
        }

        foreach (var (lessonId, exerciseIds) in seeded)
        {
            await SeedAttemptAsync(
                factory,
                userId,
                lessonId,
                exerciseIds,
                correctCount: 0,
                completed: false);
        }
    }

    private static Lesson CreateLesson(
        Guid lessonId,
        Guid moduleId,
        int order,
        string title,
        TopicTag tag,
        IReadOnlyList<Guid> exerciseIds) =>
        new()
        {
            Id = lessonId,
            ModuleId = moduleId,
            Title = title,
            Order = order,
            Theory = "Теория",
            Exercises = exerciseIds
                .Select((exerciseId, index) => new Exercise
                {
                    Id = exerciseId,
                    LessonId = lessonId,
                    Order = index + 1,
                    Type = ExerciseType.Choice,
                    Prompt = $"Упражнение {index + 1}",
                    Tags =
                    [
                        new ExerciseTag
                        {
                            ExerciseId = exerciseId,
                            TopicTagId = tag.Id
                        }
                    ]
                })
                .ToList()
        };

    /// <summary>
    /// Seeds one lesson attempt directly: the first
    /// <paramref name="correctCount"/> exercises are correct, the rest wrong.
    /// </summary>
    private static async Task SeedAttemptAsync(
        ApiFactory factory,
        Guid userId,
        Guid lessonId,
        IReadOnlyList<Guid> exerciseIds,
        int correctCount,
        bool completed)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var attemptId = Guid.NewGuid();
        var answeredAt = DateTimeOffset.UtcNow;
        var score = correctCount * 100 / exerciseIds.Count;

        var attempt = new LessonAttempt
        {
            Id = attemptId,
            UserId = userId,
            LessonId = lessonId,
            StartedAtUtc = answeredAt.AddMinutes(-5),
            CompletedAtUtc = completed ? answeredAt : null,
            CorrectCount = completed ? correctCount : null,
            Score = completed ? score : null,
            Passed = completed ? score >= 80 : (bool?)null,
            XpEarned = 0
        };

        for (var index = 0; index < exerciseIds.Count; index++)
        {
            attempt.ExerciseAttempts.Add(new ExerciseAttempt
            {
                Id = Guid.NewGuid(),
                LessonAttemptId = attemptId,
                ExerciseId = exerciseIds[index],
                Order = index + 1,
                IsCorrect = index < correctCount,
                AnsweredAtUtc = answeredAt
            });
        }

        dbContext.LessonAttempts.Add(attempt);
        await dbContext.SaveChangesAsync();
    }

    private static async Task<IReadOnlyList<RecommendationItem>> GetRecommendationsAsync(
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

        var body = await response.Content.ReadFromJsonAsync<RecommendationsResponse>(JsonOptions);
        Assert.NotNull(body);

        return body.Items;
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
        var email = $"recommendations-api-{Guid.NewGuid():N}@example.com";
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
