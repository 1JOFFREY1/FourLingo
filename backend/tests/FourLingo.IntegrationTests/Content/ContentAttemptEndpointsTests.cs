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
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FourLingo.IntegrationTests.Content;

public sealed class ContentAttemptEndpointsTests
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

    private static readonly Guid[] ExpectedExerciseIds =
    [
        ChoiceExerciseId,
        TranslationExerciseId,
        MatchingExerciseId,
        FillBlankExerciseId,
        AudioStubExerciseId
    ];

    private static readonly string[] ExerciseResultPropertyNames =
        ["exerciseId", "isCorrect", "answered"];

    [Fact]
    public async Task GuestCannotStartAttempt()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsync(
            $"/api/v1/content/lessons/{ContentSeeder.DemoLessonId}/attempts",
            content: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task StartAttemptSnapshotsExerciseOrder()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);

        Assert.NotEqual(Guid.Empty, attempt.AttemptId);
        Assert.Equal(ContentSeeder.DemoLessonId, attempt.LessonId);
        Assert.Equal(5, attempt.ExerciseCount);
        Assert.Equal(ExpectedExerciseIds, attempt.ExerciseIds);
    }

    [Fact]
    public async Task StartAttemptOnUnknownLessonReturnsLessonNotFound()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var response = await PostAsync(
            client,
            token,
            $"/api/v1/content/lessons/{Guid.NewGuid()}/attempts");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ContentErrorCodes.LessonNotFound, await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task StartAttemptOnUnpublishedCourseReturnsCourseNotPublished()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        await WithDbContextAsync(factory, UnpublishDemoCourseAsync);

        var response = await PostAsync(
            client,
            token,
            $"/api/v1/content/lessons/{ContentSeeder.DemoLessonId}/attempts");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(
            ContentErrorCodes.CourseNotPublished,
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task ChoiceAnswerIsGradedOnTheServer()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var correct = await AnswerOnceAsync(
            client,
            token,
            ChoiceExerciseId,
            new { optionId = CorrectChoiceOptionId });
        Assert.True(correct.IsCorrect);
        Assert.Equal(1, correct.AnsweredCount);
        Assert.Equal(5, correct.ExerciseCount);

        var wrong = await AnswerOnceAsync(
            client,
            token,
            ChoiceExerciseId,
            new { optionId = WrongChoiceOptionId });
        Assert.False(wrong.IsCorrect);
    }

    [Fact]
    public async Task TranslationAnswerIgnoresCaseAndPadding()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var result = await AnswerOnceAsync(
            client,
            token,
            TranslationExerciseId,
            new { text = "  Hello  " });

        Assert.True(result.IsCorrect);
    }

    [Fact]
    public async Task FillBlankAnswerAcceptsExactWord()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var result = await AnswerOnceAsync(
            client,
            token,
            FillBlankExerciseId,
            new { text = "Morning" });

        Assert.True(result.IsCorrect);
    }

    [Fact]
    public async Task AudioStubAnswerAcceptsAnyTranslation()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var result = await AnswerOnceAsync(
            client,
            token,
            AudioStubExerciseId,
            new { text = "до свидания" });

        Assert.True(result.IsCorrect);
    }

    [Fact]
    public async Task MatchingAnswerRequiresAllPairs()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var correct = await AnswerOnceAsync(
            client,
            token,
            MatchingExerciseId,
            new
            {
                pairs = new[]
                {
                    new { left = "goodbye", right = "Пока" },
                    new { left = "Hello", right = "привет" }
                }
            });
        Assert.True(correct.IsCorrect);

        var wrong = await AnswerOnceAsync(
            client,
            token,
            MatchingExerciseId,
            new
            {
                pairs = new[]
                {
                    new { left = "hello", right = "привет" }
                }
            });
        Assert.False(wrong.IsCorrect);
    }

    [Fact]
    public async Task WrongAnswerShapeIsRejectedBeforeGrading()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);

        // A text answer for a choice exercise does not match the type shape.
        var invalid = await PostJsonAsync(
            client,
            token,
            $"/api/v1/content/attempts/{attempt.AttemptId}/answers",
            new { exerciseId = ChoiceExerciseId, answer = new { text = "Good morning" } });

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(
            ContentErrorCodes.InvalidAnswer,
            await ReadErrorCodeAsync(invalid));

        var empty = await PostJsonAsync(
            client,
            token,
            $"/api/v1/content/attempts/{attempt.AttemptId}/answers",
            new { exerciseId = ChoiceExerciseId, answer = new { } });

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(
            ContentErrorCodes.ValidationError,
            await ReadErrorCodeAsync(empty));
    }

    [Fact]
    public async Task DuplicateAnswerReturnsConflict()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);
        var first = await PostJsonAsync(
            client,
            token,
            $"/api/v1/content/attempts/{attempt.AttemptId}/answers",
            new { exerciseId = ChoiceExerciseId, answer = new { optionId = CorrectChoiceOptionId } });

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var second = await PostJsonAsync(
            client,
            token,
            $"/api/v1/content/attempts/{attempt.AttemptId}/answers",
            new { exerciseId = ChoiceExerciseId, answer = new { optionId = WrongChoiceOptionId } });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(
            ContentErrorCodes.AnswerAlreadySubmitted,
            await ReadErrorCodeAsync(second));
    }

    [Fact]
    public async Task ForeignAttemptIsIndistinguishableFromMissingOne()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, ownerToken) = await RegisterStudentAsync(factory, client);
        var (_, otherToken) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, ownerToken);

        var foreign = await PostJsonAsync(
            client,
            otherToken,
            $"/api/v1/content/attempts/{attempt.AttemptId}/answers",
            new { exerciseId = ChoiceExerciseId, answer = new { optionId = CorrectChoiceOptionId } });

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(ContentErrorCodes.AttemptNotFound, await ReadErrorCodeAsync(foreign));

        var missing = await PostJsonAsync(
            client,
            otherToken,
            $"/api/v1/content/attempts/{Guid.NewGuid()}/answers",
            new { exerciseId = ChoiceExerciseId, answer = new { optionId = CorrectChoiceOptionId } });

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(ContentErrorCodes.AttemptNotFound, await ReadErrorCodeAsync(missing));

        var foreignComplete = await PostAsync(
            client,
            otherToken,
            $"/api/v1/content/attempts/{attempt.AttemptId}/complete");

        Assert.Equal(HttpStatusCode.NotFound, foreignComplete.StatusCode);
        Assert.Equal(
            ContentErrorCodes.AttemptNotFound,
            await ReadErrorCodeAsync(foreignComplete));
    }

    [Fact]
    public async Task AnswerForExerciseOutsideAttemptReturnsExerciseNotFound()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);

        var response = await PostJsonAsync(
            client,
            token,
            $"/api/v1/content/attempts/{attempt.AttemptId}/answers",
            new { exerciseId = Guid.NewGuid(), answer = new { text = "hello" } });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(
            ContentErrorCodes.ExerciseNotFound,
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task SubmittingAnswerToCompletedAttemptReturnsConflict()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);
        var complete = await PostAsync(
            client,
            token,
            $"/api/v1/content/attempts/{attempt.AttemptId}/complete");
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);

        var response = await PostJsonAsync(
            client,
            token,
            $"/api/v1/content/attempts/{attempt.AttemptId}/answers",
            new { exerciseId = ChoiceExerciseId, answer = new { optionId = CorrectChoiceOptionId } });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(
            ContentErrorCodes.AttemptAlreadyCompleted,
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task CompleteCountsUnansweredExercisesAsIncorrect()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);
        await SubmitCorrectAsync(client, token, attempt.AttemptId, ChoiceExerciseId);

        var response = await PostAsync(
            client,
            token,
            $"/api/v1/content/attempts/{attempt.AttemptId}/complete");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await ReadAsync<CompleteAttemptResponse>(response);
        Assert.Equal(5, result.ExerciseCount);
        Assert.Equal(1, result.CorrectCount);
        Assert.Equal(20, result.Score);
        Assert.False(result.Passed);
        Assert.Equal(5, result.Exercises.Count);
        Assert.True(result.Exercises[0].IsCorrect);
        Assert.True(result.Exercises[0].Answered);
        Assert.All(
            result.Exercises.Skip(1),
            exercise =>
            {
                Assert.False(exercise.IsCorrect);
                Assert.False(exercise.Answered);
            });
    }

    [Fact]
    public async Task FullyCorrectAttemptScoresOneHundredAndIsIdempotentByResult()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);
        await SubmitCorrectAsync(client, token, attempt.AttemptId, ChoiceExerciseId);
        await SubmitCorrectAsync(client, token, attempt.AttemptId, TranslationExerciseId);
        await SubmitCorrectAsync(client, token, attempt.AttemptId, MatchingExerciseId);
        await SubmitCorrectAsync(client, token, attempt.AttemptId, FillBlankExerciseId);
        await SubmitCorrectAsync(client, token, attempt.AttemptId, AudioStubExerciseId);

        var response = await PostAsync(
            client,
            token,
            $"/api/v1/content/attempts/{attempt.AttemptId}/complete");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await ReadAsync<CompleteAttemptResponse>(response);
        Assert.Equal(5, result.CorrectCount);
        Assert.Equal(5, result.ExerciseCount);
        Assert.Equal(100, result.Score);
        Assert.True(result.Passed);
        Assert.All(result.Exercises, exercise =>
        {
            Assert.True(exercise.IsCorrect);
            Assert.True(exercise.Answered);
        });

        var repeat = await PostAsync(
            client,
            token,
            $"/api/v1/content/attempts/{attempt.AttemptId}/complete");

        Assert.Equal(HttpStatusCode.Conflict, repeat.StatusCode);
        Assert.Equal(
            ContentErrorCodes.AttemptAlreadyCompleted,
            await ReadErrorCodeAsync(repeat));

        // The stored result is unchanged after the rejected repeat.
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await dbContext.LessonAttempts.FindAsync(attempt.AttemptId);
        Assert.NotNull(stored);
        Assert.Equal(100, stored.Score);
        Assert.True(stored.Passed);
        Assert.Equal(userId, stored.UserId);
        Assert.NotNull(stored.CompletedAtUtc);
    }

    [Fact]
    public async Task AttemptResponsesNeverExposeAnswerKeys()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);

        var answerResponse = await PostJsonAsync(
            client,
            token,
            $"/api/v1/content/attempts/{attempt.AttemptId}/answers",
            new { exerciseId = TranslationExerciseId, answer = new { text = "hello" } });

        Assert.Equal(HttpStatusCode.OK, answerResponse.StatusCode);
        var answerRaw = await answerResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("answerKey", answerRaw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("correctOption", answerRaw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("acceptedTexts", answerRaw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("good morning", answerRaw, StringComparison.OrdinalIgnoreCase);

        var completeResponse = await PostAsync(
            client,
            token,
            $"/api/v1/content/attempts/{attempt.AttemptId}/complete");

        Assert.Equal(HttpStatusCode.OK, completeResponse.StatusCode);
        var completeRaw = await completeResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("answerKey", completeRaw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("correctOption", completeRaw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("good morning", completeRaw, StringComparison.OrdinalIgnoreCase);

        using var document = JsonDocument.Parse(completeRaw);
        var exercises = document.RootElement.GetProperty("exercises").EnumerateArray().ToList();
        Assert.Equal(5, exercises.Count);
        Assert.All(exercises, exercise =>
        {
            Assert.Equal(
                ExerciseResultPropertyNames,
                exercise.EnumerateObject().Select(property => property.Name));
        });
    }

    [Fact]
    public async Task AdminCanStartAttempt()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var token = await CreateAdminAndLoginAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);

        Assert.Equal(5, attempt.ExerciseCount);
    }

    [Fact]
    public async Task ParallelAnswersSubmitTheExerciseExactlyOnce()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);
        var url = $"/api/v1/content/attempts/{attempt.AttemptId}/answers";

        // Both requests pass the "is the exercise unanswered" read; only the
        // conditional write may decide which one is accepted.
        var responses = await Task.WhenAll(
            PostJsonAsync(
                client,
                token,
                url,
                new { exerciseId = ChoiceExerciseId, answer = new { optionId = CorrectChoiceOptionId } }),
            PostJsonAsync(
                client,
                token,
                url,
                new { exerciseId = ChoiceExerciseId, answer = new { optionId = WrongChoiceOptionId } }));

        Assert.Equal(1, responses.Count(item => item.StatusCode == HttpStatusCode.OK));

        var conflict = Assert.Single(
            responses,
            item => item.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(
            ContentErrorCodes.AnswerAlreadySubmitted,
            await ReadErrorCodeAsync(conflict));

        var accepted = Assert.Single(
            responses,
            item => item.StatusCode == HttpStatusCode.OK);
        var acceptedBody = await ReadAsync<SubmitAnswerResponse>(accepted);

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await dbContext.ExerciseAttempts
            .AsNoTracking()
            .SingleAsync(item =>
                item.LessonAttemptId == attempt.AttemptId &&
                item.ExerciseId == ChoiceExerciseId);

        // The single stored answer is the one the accepted request graded.
        Assert.NotNull(stored.AnsweredAtUtc);
        Assert.Equal(acceptedBody.IsCorrect, stored.IsCorrect);
    }

    [Fact]
    public async Task ParallelCompletesCompleteTheAttemptExactlyOnce()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);
        var url = $"/api/v1/content/attempts/{attempt.AttemptId}/complete";

        var responses = await Task.WhenAll(
            PostAsync(client, token, url),
            PostAsync(client, token, url));

        Assert.Equal(1, responses.Count(item => item.StatusCode == HttpStatusCode.OK));

        var conflict = Assert.Single(
            responses,
            item => item.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(
            ContentErrorCodes.AttemptAlreadyCompleted,
            await ReadErrorCodeAsync(conflict));

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await dbContext.LessonAttempts
            .AsNoTracking()
            .SingleAsync(item => item.Id == attempt.AttemptId);

        Assert.NotNull(stored.CompletedAtUtc);
        // No answers were submitted, so the failed attempt pays no XP: the
        // accrual rules of §3.2 give 0 for zero correct answers.
        Assert.Equal(0, stored.XpEarned);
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

        return await ReadAsync<StartAttemptResponse>(response);
    }

    private static async Task<SubmitAnswerResponse> AnswerOnceAsync(
        HttpClient client,
        string accessToken,
        Guid exerciseId,
        object answer)
    {
        var attempt = await StartAttemptAsync(client, accessToken);

        var response = await PostJsonAsync(
            client,
            accessToken,
            $"/api/v1/content/attempts/{attempt.AttemptId}/answers",
            new { exerciseId, answer });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await ReadAsync<SubmitAnswerResponse>(response);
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

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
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

    private static async Task UnpublishDemoCourseAsync(AppDbContext dbContext)
    {
        var course = await dbContext.Courses.FindAsync(ContentSeeder.DemoCourseId);
        Assert.NotNull(course);
        course.IsPublished = false;
        await dbContext.SaveChangesAsync();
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
        var email = $"attempt-{Guid.NewGuid():N}@example.com";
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
}
