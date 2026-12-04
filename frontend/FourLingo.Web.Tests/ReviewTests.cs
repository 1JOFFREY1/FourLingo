using System.Net;
using Bunit;
using FourLingo.Web.Components;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Personalization;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class ReviewTests : BunitContext
{
    private readonly FakeApiClient _api = new();

    public ReviewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IApiClient>(_api);
    }

    private static SrsCard Card(string prompt, string answer)
        => new(
            Guid.NewGuid(),
            "greetings",
            "Приветствия",
            prompt,
            answer,
            Ease: 2.5,
            IntervalDays: 1,
            Repetitions: 0,
            NextReviewAtUtc: DateTimeOffset.UtcNow,
            LastReviewedAtUtc: null);

    private static RecommendationItem Item(
        string tagCode = "greetings",
        string tagName = "Приветствия",
        int accuracy = 40,
        int answered = 5,
        string reason = "Точность ниже 60% — тема стоит повторения.")
        => new(tagCode, tagName, accuracy, answered, reason, SuggestedLessonId: null, SuggestedExerciseId: null);

    [Fact]
    public void Recommendations_Loading_ShowsStatus()
    {
        var pending = new TaskCompletionSource<object?>();
        _api.GetJsonAsyncHandler = _ => pending.Task;

        var section = Render<RecommendationsSection>();

        Assert.Contains("Загружаем рекомендации", section.Markup);

        pending.SetResult(new RecommendationsResponse([Item()], Message: null));

        section.WaitForAssertion(() => Assert.Contains("Приветствия", section.Markup));
    }

    [Fact]
    public void Recommendations_ShowsTopicsWithAccuracyAndCount()
    {
        _api.GetJsonHandler = _ => new RecommendationsResponse(
        [
            Item(tagCode: "greetings", tagName: "Приветствия", accuracy: 40, answered: 5),
            Item(tagCode: "polite_forms", tagName: "Вежливые формы", accuracy: 55, answered: 9)
        ],
        Message: null);

        var section = Render<RecommendationsSection>();

        section.WaitForAssertion(() =>
        {
            Assert.Contains("Приветствия", section.Markup);
            Assert.Contains("Вежливые формы", section.Markup);
            Assert.Contains("Точность 40%", section.Markup);
            Assert.Contains("5 ответов", section.Markup);
            Assert.Contains("9 ответов", section.Markup);
            Assert.Contains("Точность ниже 60%", section.Markup);
        });
    }

    [Fact]
    public void Recommendations_WithSuggestedLesson_ShowsLessonLink()
    {
        var lessonId = Guid.NewGuid();
        _api.GetJsonHandler = _ => new RecommendationsResponse(
            [Item(tagCode: "greetings", tagName: "Приветствия") with { SuggestedLessonId = lessonId }],
            Message: null);

        var section = Render<RecommendationsSection>();

        section.WaitForAssertion(() =>
        {
            Assert.Contains("Повторить тему", section.Markup);
            Assert.Contains($"/lessons/{lessonId}", section.Markup);
        });
    }

    [Fact]
    public void Recommendations_WithoutSuggestedLesson_HidesLessonLink()
    {
        _api.GetJsonHandler = _ => new RecommendationsResponse(
            [Item(tagCode: "greetings", tagName: "Приветствия")],
            Message: null);

        var section = Render<RecommendationsSection>();

        section.WaitForAssertion(() =>
        {
            Assert.Contains("Приветствия", section.Markup);
            Assert.DoesNotContain("Повторить тему", section.Markup);
        });
    }

    [Fact]
    public void Recommendations_Empty_ShowsDefaultEmptyState()
    {
        _api.GetJsonHandler = _ => new RecommendationsResponse([], Message: null);

        var section = Render<RecommendationsSection>();

        section.WaitForAssertion(() =>
        {
            Assert.Contains("Рекомендаций пока нет", section.Markup);
            Assert.Contains("Пройдите уроки", section.Markup);
            Assert.Contains("Открыть каталог", section.Markup);
        });
    }

    [Fact]
    public void Recommendations_Empty_UsesServerMessage()
    {
        _api.GetJsonHandler = _ => new RecommendationsResponse(
            [],
            Message: "Пройдите уроки — здесь появятся рекомендации");

        var section = Render<RecommendationsSection>();

        section.WaitForAssertion(() =>
            Assert.Contains("Пройдите уроки — здесь появятся рекомендации", section.Markup));
    }

    [Fact]
    public void Recommendations_Error_OffersRetry()
    {
        _api.GetJsonHandler = _ => throw new ApiException(
            "Сервер недоступен",
            HttpStatusCode.InternalServerError,
            new Dictionary<string, string[]>());

        var section = Render<RecommendationsSection>();

        section.WaitForAssertion(() =>
        {
            Assert.Contains("Не удалось загрузить рекомендации", section.Markup);
            Assert.Contains("Повторить", section.Markup);
        });

        _api.GetJsonHandler = _ => new RecommendationsResponse(
            [Item(tagName: "Вежливые формы")],
            Message: null);

        section.FindAll("button")
            .Single(button => button.TextContent.Trim() == "Повторить")
            .Click();

        section.WaitForAssertion(() => Assert.Contains("Вежливые формы", section.Markup));
    }

    [Fact]
    public void Recommendations_EmptyResponse_ShowsError()
    {
        _api.GetJsonHandler = _ => null;

        var section = Render<RecommendationsSection>();

        section.WaitForAssertion(() =>
            Assert.Contains("Сервер вернул пустой ответ", section.Markup));
    }

    [Fact]
    public void Srs_Queue_ShowsCountAndStartButton()
    {
        _api.GetJsonHandler = _ => new SrsDueResponse(
            2,
            [Card("good morning", "доброе утро"), Card("goodbye", "до свидания")]);

        var section = Render<SrsReviewSection>();

        section.WaitForAssertion(() =>
        {
            Assert.Contains("2 карточки к повторению", section.Markup);
            Assert.Contains("Начать повторение", section.Markup);
        });
    }

    [Fact]
    public void Srs_Empty_ShowsEmptyState()
    {
        _api.GetJsonHandler = _ => new SrsDueResponse(0, []);

        var section = Render<SrsReviewSection>();

        section.WaitForAssertion(() =>
        {
            Assert.Contains("Очередь на сегодня пуста", section.Markup);
            Assert.DoesNotContain("Начать повторение", section.Markup);
        });
    }

    [Fact]
    public void Srs_LoadError_OffersRetry()
    {
        _api.GetJsonHandler = _ => throw new HttpRequestException("network down");

        var section = Render<SrsReviewSection>();

        section.WaitForAssertion(() =>
        {
            Assert.Contains("Не удалось загрузить карточки", section.Markup);
            Assert.Contains("Не удалось связаться с сервером", section.Markup);
        });

        _api.GetJsonHandler = _ => new SrsDueResponse(1, [Card("goodbye", "до свидания")]);

        section.FindAll("button")
            .Single(button => button.TextContent.Trim() == "Повторить")
            .Click();

        section.WaitForAssertion(() => Assert.Contains("Начать повторение", section.Markup));
    }

    [Fact]
    public void Srs_Session_RevealsAnswersAndRatesAllCards()
    {
        var first = Card("good morning", "доброе утро");
        var second = Card("goodbye", "до свидания");
        _api.GetJsonHandler = _ => new SrsDueResponse(5, [first, second]);

        var grades = new List<(string Url, string Grade)>();
        _api.PostJsonHandler = (url, body) =>
        {
            grades.Add((url, ((SrsReviewRequest)body!).Grade));
            return Task.FromResult<object?>(Card("updated", "обновлено"));
        };

        var section = Render<SrsReviewSection>();
        section.WaitForAssertion(() => Assert.Contains("Начать повторение", section.Markup));

        Click(section, "Начать повторение");
        section.WaitForAssertion(() =>
        {
            Assert.Contains("Карточка 1 из 2", section.Markup);
            Assert.Contains("good morning", section.Markup);
            Assert.DoesNotContain("доброе утро", section.Markup);
        });

        Click(section, "Показать ответ");
        section.WaitForAssertion(() => Assert.Contains("доброе утро", section.Markup));

        Click(section, "Хорошо");
        section.WaitForAssertion(() =>
        {
            Assert.Contains("Карточка 2 из 2", section.Markup);
            Assert.Contains("goodbye", section.Markup);
        });

        Click(section, "Показать ответ");
        section.WaitForAssertion(() => Assert.Contains("до свидания", section.Markup));

        Click(section, "Забыл");
        section.WaitForAssertion(() =>
        {
            Assert.Contains("Карточки на сегодня повторены", section.Markup);
            Assert.Contains("2 карточки — готово", section.Markup);
            Assert.Contains("3 карточки ещё в очереди", section.Markup);
        });

        Assert.Equal(
            [
                ($"api/v1/srs/{first.Id}/review", "good"),
                ($"api/v1/srs/{second.Id}/review", "again")
            ],
            grades);
    }

    [Fact]
    public void Srs_RatingError_KeepsCardAndOffersReload()
    {
        _api.GetJsonHandler = _ => new SrsDueResponse(1, [Card("good morning", "доброе утро")]);
        _api.PostJsonHandler = (_, _) => throw new ApiException(
            "Ошибка сохранения",
            HttpStatusCode.InternalServerError,
            new Dictionary<string, string[]>());

        var section = Render<SrsReviewSection>();
        section.WaitForAssertion(() => Assert.Contains("Начать повторение", section.Markup));

        Click(section, "Начать повторение");
        section.WaitForAssertion(() => Assert.Contains("Показать ответ", section.Markup));

        Click(section, "Показать ответ");
        section.WaitForAssertion(() => Assert.Contains("доброе утро", section.Markup));

        Click(section, "Хорошо");
        section.WaitForAssertion(() =>
        {
            Assert.Contains("Не удалось сохранить оценку", section.Markup);
            Assert.Contains("Ошибка сохранения", section.Markup);
            Assert.Contains("Обновить очередь", section.Markup);
            Assert.Contains("доброе утро", section.Markup);
        });

        _api.PostJsonHandler = (_, _) => Task.FromResult<object?>(Card("updated", "обновлено"));

        Click(section, "Обновить очередь");
        section.WaitForAssertion(() =>
        {
            Assert.Contains("1 карточка к повторению", section.Markup);
            Assert.Contains("Начать повторение", section.Markup);
        });
    }

    private static void Click(IRenderedComponent<SrsReviewSection> section, string label)
        => section.FindAll("button")
            .Single(button => button.TextContent.Trim() == label)
            .Click();
}
