using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Application.Auth;
using FourLingo.Application.Content;
using FourLingo.Application.Srs;
using FourLingo.Domain.Srs;
using FourLingo.Infrastructure.Persistence;
using FourLingo.IntegrationTests.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FourLingo.IntegrationTests.Srs;

public sealed class SrsEndpointsTests
{
    private const string DueUrl = "/api/v1/srs/due";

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

    private static readonly string[] CardPropertyNames =
    [
        "id",
        "tagCode",
        "tagName",
        "prompt",
        "answer",
        "ease",
        "intervalDays",
        "repetitions",
        "nextReviewAtUtc",
        "lastReviewedAtUtc"
    ];

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task GuestCannotReadTheDueQueue()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(DueUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GuestCannotReviewACard()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            $"/api/v1/srs/{Guid.NewGuid()}/review",
            new { grade = "good" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task EmptyQueueIsAValidAnswer()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var due = await GetDueAsync(client, token);

        Assert.Equal(0, due.DueCount);
        Assert.Empty(due.Items);
    }

    [Fact]
    public async Task CompletionCreatesOneCardPerAnsweredExercise()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);
        await SubmitAsync(client, token, attempt, ChoiceExerciseId, new { optionId = CorrectChoiceOptionId });
        await SubmitAsync(client, token, attempt, TranslationExerciseId, new { text = "hello" });
        await SubmitAsync(client, token, attempt, MatchingExerciseId, new
        {
            pairs = new[]
            {
                new { left = "hello", right = "пока" },
                new { left = "goodbye", right = "привет" }
            }
        });
        await SubmitAsync(client, token, attempt, FillBlankExerciseId, new { text = "morning" });
        await SubmitAsync(client, token, attempt, AudioStubExerciseId, new { text = "hello" });

        var completed = await CompleteAsync(client, token, attempt);

        await WithDbContextAsync(factory, async dbContext =>
        {
            var cards = await dbContext.SrsCards
                .AsNoTracking()
                .Where(card => card.UserId == userId)
                .ToListAsync();

            Assert.Equal(5, cards.Count);
            Assert.All(cards, card =>
            {
                Assert.Equal("greetings", card.TagCode);
                Assert.Equal("Приветствия", card.TagName);
                Assert.Equal(1, card.IntervalDays);
                Assert.Equal(0, card.Repetitions);
                Assert.Equal(2.5m, card.Ease);
                Assert.Null(card.LastReviewedAtUtc);
                Assert.Equal(completed.CompletedAt, card.CreatedAtUtc);
            });

            var choice = cards.Single(card => card.SourceExerciseId == ChoiceExerciseId);
            Assert.Equal("Как поздороваться утром?", choice.Prompt);
            Assert.Equal("Good morning", choice.Answer);
            Assert.Equal(completed.CompletedAt.AddDays(1), choice.NextReviewAtUtc);

            var translation = cards.Single(card => card.SourceExerciseId == TranslationExerciseId);
            Assert.Equal("hello", translation.Answer);
            Assert.Equal(completed.CompletedAt.AddDays(1), translation.NextReviewAtUtc);

            var matching = cards.Single(card => card.SourceExerciseId == MatchingExerciseId);
            Assert.Equal("goodbye — пока; hello — привет", matching.Answer);
            Assert.Equal(completed.CompletedAt, matching.NextReviewAtUtc);

            var fillBlank = cards.Single(card => card.SourceExerciseId == FillBlankExerciseId);
            Assert.Equal("morning", fillBlank.Answer);
            Assert.Equal(completed.CompletedAt.AddDays(1), fillBlank.NextReviewAtUtc);

            var audio = cards.Single(card => card.SourceExerciseId == AudioStubExerciseId);
            Assert.Equal("пока", audio.Answer);
            Assert.Equal(completed.CompletedAt, audio.NextReviewAtUtc);
        });

        // Only the two wrong answers are due right away; the correct ones wait
        // until tomorrow.
        var due = await GetDueAsync(client, token);
        Assert.Equal(2, due.DueCount);

        await WithDbContextAsync(factory, async dbContext =>
        {
            var dueIds = due.Items.Select(item => item.Id).ToList();
            var sourceIds = await dbContext.SrsCards
                .AsNoTracking()
                .Where(card => card.UserId == userId && dueIds.Contains(card.Id))
                .Select(card => card.SourceExerciseId)
                .ToListAsync();

            Assert.Equal(2, sourceIds.Count);
            Assert.Contains(MatchingExerciseId, sourceIds);
            Assert.Contains(AudioStubExerciseId, sourceIds);
        });
    }

    [Fact]
    public async Task AttemptWithoutAnswersCreatesNoCards()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);
        await CompleteAsync(client, token, attempt);

        await WithDbContextAsync(factory, async dbContext =>
        {
            Assert.False(await dbContext.SrsCards
                .AsNoTracking()
                .AnyAsync(card => card.UserId == userId));
        });

        var due = await GetDueAsync(client, token);
        Assert.Equal(0, due.DueCount);
        Assert.Empty(due.Items);
    }

    [Fact]
    public async Task DueReturnsOnlyOwnCardsAndTheContractFields()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var attempt = await StartAttemptAsync(client, token);
        await SubmitAsync(
            client,
            token,
            attempt,
            ChoiceExerciseId,
            new { optionId = WrongChoiceOptionId });
        await CompleteAsync(client, token, attempt);

        var response = await GetAsync(client, token, DueUrl);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var raw = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(raw);
        var items = document.RootElement.GetProperty("items").EnumerateArray().ToList();
        var item = Assert.Single(items);
        Assert.Equal(
            CardPropertyNames,
            item.EnumerateObject().Select(property => property.Name));

        var due = JsonSerializer.Deserialize<SrsDueResponse>(raw, JsonOptions);
        Assert.NotNull(due);
        Assert.Equal(1, due.DueCount);
        Assert.Equal("greetings", due.Items[0].TagCode);
        Assert.Equal("Приветствия", due.Items[0].TagName);
        Assert.Equal("Как поздороваться утром?", due.Items[0].Prompt);
        Assert.Equal("Good morning", due.Items[0].Answer);
        Assert.Equal(2.5m, due.Items[0].Ease);
        Assert.Null(due.Items[0].LastReviewedAtUtc);

        var (_, otherToken) = await RegisterStudentAsync(factory, client);
        var foreign = await GetDueAsync(client, otherToken);
        Assert.Equal(0, foreign.DueCount);
        Assert.Empty(foreign.Items);
    }

    [Fact]
    public async Task DueCountIgnoresLimitWhileItemsAreTruncated()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var dueAt = DateTimeOffset.UtcNow.AddMinutes(-1);
        var ids = new[]
        {
            Guid.Parse("00000000-0000-4000-8000-000000000020"),
            Guid.Parse("00000000-0000-4000-8000-000000000021"),
            Guid.Parse("00000000-0000-4000-8000-000000000022"),
            Guid.Parse("00000000-0000-4000-8000-000000000023"),
            Guid.Parse("00000000-0000-4000-8000-000000000024")
        };

        foreach (var id in ids)
        {
            await InsertCardAsync(factory, userId, id, dueAt);
        }

        var due = await GetDueAsync(client, token, "?limit=2");

        Assert.Equal(5, due.DueCount);
        Assert.Equal([ids[0], ids[1]], due.Items.Select(item => item.Id));
    }

    [Fact]
    public async Task DueSortsByNextReviewAndThenId()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var now = DateTimeOffset.UtcNow;
        var first = Guid.Parse("00000000-0000-4000-8000-000000000030");
        var second = Guid.Parse("00000000-0000-4000-8000-000000000032");
        var third = Guid.Parse("00000000-0000-4000-8000-000000000031");
        var future = Guid.Parse("00000000-0000-4000-8000-000000000033");

        await InsertCardAsync(factory, userId, first, now.AddMinutes(-20));
        // Inserted out of id order on purpose: the tie-break must be the id.
        await InsertCardAsync(factory, userId, third, now.AddMinutes(-10));
        await InsertCardAsync(factory, userId, second, now.AddMinutes(-10));
        await InsertCardAsync(factory, userId, future, now.AddHours(1));

        var due = await GetDueAsync(client, token);

        Assert.Equal(3, due.DueCount);
        Assert.Equal([first, third, second], due.Items.Select(item => item.Id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(51)]
    public async Task LimitOutsideTheRangeReturnsValidationError(int limit)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var response = await GetAsync(client, token, $"{DueUrl}?limit={limit}");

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

        var response = await GetAsync(client, token, $"{DueUrl}?limit=abc");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            ContentErrorCodes.ValidationError,
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task ReviewGoodReschedulesTheCard()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var cardId = await CreateDueCardAsync(client, token);
        var before = DateTimeOffset.UtcNow;

        var response = await PostJsonAsync(
            client,
            token,
            $"/api/v1/srs/{cardId}/review",
            new { grade = "good" });

        var after = DateTimeOffset.UtcNow;
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var card = await response.Content.ReadFromJsonAsync<SrsCardDto>(JsonOptions);
        Assert.NotNull(card);
        Assert.Equal(cardId, card.Id);
        Assert.Equal(1, card.Repetitions);
        Assert.Equal(1, card.IntervalDays);
        Assert.Equal(2.5m, card.Ease);
        Assert.NotNull(card.LastReviewedAtUtc);
        Assert.InRange(
            card.NextReviewAtUtc,
            before.AddDays(1).AddMinutes(-1),
            after.AddDays(1).AddMinutes(1));

        await WithDbContextAsync(factory, async dbContext =>
        {
            var stored = await dbContext.SrsCards
                .AsNoTracking()
                .SingleAsync(item => item.Id == cardId);

            Assert.Equal(1, stored.Repetitions);
            Assert.Equal(1, stored.IntervalDays);
            Assert.Equal(2.5m, stored.Ease);
            Assert.Equal(card.NextReviewAtUtc, stored.NextReviewAtUtc);
            Assert.Equal(card.LastReviewedAtUtc, stored.LastReviewedAtUtc);
        });

        // The card was rescheduled into the future, so the queue is empty now.
        var due = await GetDueAsync(client, token);
        Assert.Equal(0, due.DueCount);
    }

    [Fact]
    public async Task ReviewAgainKeepsTheCardDueTomorrowAndLowersEase()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        var cardId = await CreateDueCardAsync(client, token);
        var before = DateTimeOffset.UtcNow;

        var response = await PostJsonAsync(
            client,
            token,
            $"/api/v1/srs/{cardId}/review",
            new { grade = "again" });

        var after = DateTimeOffset.UtcNow;
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var card = await response.Content.ReadFromJsonAsync<SrsCardDto>(JsonOptions);
        Assert.NotNull(card);
        Assert.Equal(0, card.Repetitions);
        Assert.Equal(1, card.IntervalDays);
        Assert.Equal(2.3m, card.Ease);
        Assert.InRange(
            card.NextReviewAtUtc,
            before.AddDays(1).AddMinutes(-1),
            after.AddDays(1).AddMinutes(1));
    }

    [Theory]
    [InlineData("perfect")]
    [InlineData("")]
    [InlineData("5")]
    public async Task UnknownGradeReturnsGradeInvalid(string grade)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var cardId = await CreateDueCardAsync(client, token);

        var response = await PostJsonAsync(
            client,
            token,
            $"/api/v1/srs/{cardId}/review",
            new { grade });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            SrsErrorCodes.GradeInvalid,
            await ReadErrorCodeAsync(response));

        // The rejected review leaves the card untouched.
        await WithDbContextAsync(factory, async dbContext =>
        {
            var stored = await dbContext.SrsCards
                .AsNoTracking()
                .SingleAsync(item => item.Id == cardId);

            Assert.Equal(0, stored.Repetitions);
            Assert.Null(stored.LastReviewedAtUtc);
        });
    }

    [Fact]
    public async Task MissingGradeReturnsGradeInvalid()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var cardId = await CreateDueCardAsync(client, token);

        var emptyObject = await PostJsonAsync(
            client,
            token,
            $"/api/v1/srs/{cardId}/review",
            new { });

        Assert.Equal(HttpStatusCode.BadRequest, emptyObject.StatusCode);
        Assert.Equal(
            SrsErrorCodes.GradeInvalid,
            await ReadErrorCodeAsync(emptyObject));

        // No body at all is a missing grade too, not a generic model-state error.
        var noBody = await PostAsync(
            client,
            token,
            $"/api/v1/srs/{cardId}/review");

        Assert.Equal(HttpStatusCode.BadRequest, noBody.StatusCode);
        Assert.Equal(
            SrsErrorCodes.GradeInvalid,
            await ReadErrorCodeAsync(noBody));
    }

    [Fact]
    public async Task ForeignOrMissingCardIsNotFound()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (_, token) = await RegisterStudentAsync(factory, client);

        var cardId = await CreateDueCardAsync(client, token);

        var (_, otherToken) = await RegisterStudentAsync(factory, client);

        var foreign = await PostJsonAsync(
            client,
            otherToken,
            $"/api/v1/srs/{cardId}/review",
            new { grade = "good" });

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(
            SrsErrorCodes.CardNotFound,
            await ReadErrorCodeAsync(foreign));

        var missing = await PostJsonAsync(
            client,
            token,
            $"/api/v1/srs/{Guid.NewGuid()}/review",
            new { grade = "good" });

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(
            SrsErrorCodes.CardNotFound,
            await ReadErrorCodeAsync(missing));

        // The foreign review must not change the owner's schedule.
        await WithDbContextAsync(factory, async dbContext =>
        {
            var stored = await dbContext.SrsCards
                .AsNoTracking()
                .SingleAsync(item => item.Id == cardId);

            Assert.Equal(0, stored.Repetitions);
            Assert.Null(stored.LastReviewedAtUtc);
        });
    }

    [Fact]
    public async Task RepeatedCompletionDoesNotDuplicateOrResetTheSchedule()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (userId, token) = await RegisterStudentAsync(factory, client);

        // First pass: one wrong answer creates a single, immediately due card.
        var firstAttempt = await StartAttemptAsync(client, token);
        await SubmitAsync(
            client,
            token,
            firstAttempt,
            ChoiceExerciseId,
            new { optionId = WrongChoiceOptionId });
        await CompleteAsync(client, token, firstAttempt);

        var cardId = (await GetDueAsync(client, token)).Items.Single().Id;

        // Two good reviews: 1 day, then the fixed 6-day interval.
        await ReviewAsync(client, token, cardId, "good");
        var rescheduled = await ReviewAsync(client, token, cardId, "good");
        Assert.Equal(6, rescheduled.IntervalDays);
        Assert.Equal(2, rescheduled.Repetitions);

        // Second pass of the same lesson, this time correctly answered.
        var secondAttempt = await StartAttemptAsync(client, token);
        await SubmitAsync(
            client,
            token,
            secondAttempt,
            ChoiceExerciseId,
            new { optionId = CorrectChoiceOptionId });
        await CompleteAsync(client, token, secondAttempt);

        await WithDbContextAsync(factory, async dbContext =>
        {
            var cards = await dbContext.SrsCards
                .AsNoTracking()
                .Where(card => card.UserId == userId)
                .ToListAsync();

            var card = Assert.Single(cards);
            Assert.Equal(cardId, card.Id);
            Assert.Equal(6, card.IntervalDays);
            Assert.Equal(2, card.Repetitions);
            Assert.Equal(rescheduled.NextReviewAtUtc, card.NextReviewAtUtc);
            Assert.Equal(rescheduled.LastReviewedAtUtc, card.LastReviewedAtUtc);
        });
    }

    private static async Task<Guid> CreateDueCardAsync(
        HttpClient client,
        string accessToken)
    {
        var attempt = await StartAttemptAsync(client, accessToken);
        await SubmitAsync(
            client,
            accessToken,
            attempt,
            ChoiceExerciseId,
            new { optionId = WrongChoiceOptionId });
        await CompleteAsync(client, accessToken, attempt);

        var due = await GetDueAsync(client, accessToken);
        Assert.Equal(1, due.DueCount);
        Assert.Single(due.Items);

        return due.Items[0].Id;
    }

    private static async Task InsertCardAsync(
        ApiFactory factory,
        Guid userId,
        Guid cardId,
        DateTimeOffset nextReviewAtUtc)
    {
        await WithDbContextAsync(factory, async dbContext =>
        {
            dbContext.SrsCards.Add(new SrsCard
            {
                Id = cardId,
                UserId = userId,
                SourceExerciseId = Guid.NewGuid(),
                TagCode = "greetings",
                TagName = "Приветствия",
                Prompt = "Как поздороваться утром?",
                Answer = "Good morning",
                Ease = 2.5m,
                IntervalDays = 1,
                Repetitions = 0,
                NextReviewAtUtc = nextReviewAtUtc,
                CreatedAtUtc = nextReviewAtUtc.AddDays(-1)
            });

            await dbContext.SaveChangesAsync();
        });
    }

    private static async Task<SrsCardDto> ReviewAsync(
        HttpClient client,
        string accessToken,
        Guid cardId,
        string grade)
    {
        var response = await PostJsonAsync(
            client,
            accessToken,
            $"/api/v1/srs/{cardId}/review",
            new { grade });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var card = await response.Content.ReadFromJsonAsync<SrsCardDto>(JsonOptions);
        Assert.NotNull(card);

        return card;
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

        var attempt = await response.Content.ReadFromJsonAsync<StartAttemptResponse>(JsonOptions);
        Assert.NotNull(attempt);

        return attempt;
    }

    private static Task<HttpResponseMessage> SubmitAsync(
        HttpClient client,
        string accessToken,
        StartAttemptResponse attempt,
        Guid exerciseId,
        object answer) =>
        PostJsonAsync(
            client,
            accessToken,
            $"/api/v1/content/attempts/{attempt.AttemptId}/answers",
            new { exerciseId, answer });

    private static async Task<CompleteAttemptResponse> CompleteAsync(
        HttpClient client,
        string accessToken,
        StartAttemptResponse attempt)
    {
        var response = await PostAsync(
            client,
            accessToken,
            $"/api/v1/content/attempts/{attempt.AttemptId}/complete");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var completed = await response.Content
            .ReadFromJsonAsync<CompleteAttemptResponse>(JsonOptions);
        Assert.NotNull(completed);

        return completed;
    }

    private static async Task<SrsDueResponse> GetDueAsync(
        HttpClient client,
        string accessToken,
        string query = "")
    {
        var response = await GetAsync(client, accessToken, $"{DueUrl}{query}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var due = await response.Content.ReadFromJsonAsync<SrsDueResponse>(JsonOptions);
        Assert.NotNull(due);

        return due;
    }

    private static Task<HttpResponseMessage> GetAsync(
        HttpClient client,
        string accessToken,
        string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        return client.SendAsync(request);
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
        var email = $"srs-{Guid.NewGuid():N}@example.com";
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