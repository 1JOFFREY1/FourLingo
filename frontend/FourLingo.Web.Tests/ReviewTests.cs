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

    private static SrsCard Card(string prompt, string answer, string? example = null)
        => new(Guid.NewGuid(), prompt, answer, example);

    private static RecommendationItem Item(
        string topicCode = "greetings",
        string topicName = "Приветствия",
        int accuracy = 40,
        int answered = 5,
        string reason = "Точность ниже 60% — тема стоит повторения.",
        params RecommendationLink[] links)
        => new(topicCode, topicName, accuracy, answered, reason, links);

    [Fact]
    public void Recommendations_Loading_ShowsStatus()
    {
        var pending = new TaskCompletionSource<object?>();
        _api.GetJsonAsyncHandler = _ => pending.Task;

        var section = Render<RecommendationsSection>();

        Assert.Contains("Загружаем рекомендации", section.Markup);

        pending.SetResult(new RecommendationsResponse([Item()]));

        section.WaitForAssertion(() => Assert.Contains("Приветствия", section.Markup));
    }

    [Fact]
    public void Recommendations_ShowsTopicsWithAccuracyAndCount()
    {
        _api.GetJsonHandler = _ => new RecommendationsResponse(
        [
            Item(topicCode: "greetings", topicName: "Приветствия", accuracy: 40, answered: 5),
            Item(topicCode: "polite", topicName: "Вежливые формы", accuracy: 55, answered: 9)
        ]);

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
    public void Recommendations_OnlyRendersSafeLinks()
    {
        _api.GetJsonHandler = _ => new RecommendationsResponse(
        [
            Item(links:
            [
                new RecommendationLink("Безопасная", "/courses/ok"),
                new RecommendationLink("Протокол-относительная", "//evil.example"),
                new RecommendationLink("Внешняя", "https://evil.example"),
                new RecommendationLink("Обратный слэш", "/courses\\evil")
            ])
        ]);

        var section = Render<RecommendationsSection>();

        section.WaitForAssertion(() => Assert.Contains("Безопасная", section.Markup));

        var hrefs = section.FindAll("a").Select(a => a.GetAttribute("href")).ToArray();
        Assert.Equal(["/courses/ok"], hrefs);
    }

    [Fact]
    public void Recommendations_Empty_ShowsEmptyState()
    {
        _api.GetJsonHandler = _ => new RecommendationsResponse([]);

        var section = Render<RecommendationsSection>();

        section.WaitForAssertion(() =>
        {
            Assert.Contains("Рекомендаций пока нет", section.Markup);
            Assert.Contains("Открыть каталог", section.Markup);
        });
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

        _api.GetJsonHandler = _ => new RecommendationsResponse([Item(topicName: "Вежливые формы")]);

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
        _api.GetJsonHandler = _ => new SrsDueResponse([Card("good morning", "доброе утро"), Card("goodbye", "до свидания")]);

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
        _api.GetJsonHandler = _ => new SrsDueResponse([]);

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

        _api.GetJsonHandler = _ => new SrsDueResponse([Card("goodbye", "до свидания")]);

        section.FindAll("button")
            .Single(button => button.TextContent.Trim() == "Повторить")
            .Click();

        section.WaitForAssertion(() => Assert.Contains("Начать повторение", section.Markup));
    }

    [Fact]
    public void Srs_Session_RevealsAnswersAndRatesAllCards()
    {
        var first = Card("good morning", "доброе утро", "Good morning!");
        var second = Card("goodbye", "до свидания");
        _api.GetJsonHandler = _ => new SrsDueResponse([first, second]);

        var posts = new List<(string Url, string Rating)>();
        _api.PostJsonHandler = (url, body) =>
        {
            posts.Add((url, ((SrsReviewRequest)body!).Rating));
            return Task.FromResult<object?>(ReviewResponse());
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
        section.WaitForAssertion(() =>
        {
            Assert.Contains("доброе утро", section.Markup);
            Assert.Contains("Good morning!", section.Markup);
        });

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
        });

        Assert.Equal(
            [
                ($"api/v1/srs/{first.CardId}/review", "good"),
                ($"api/v1/srs/{second.CardId}/review", "again")
            ],
            posts);
    }

    [Fact]
    public void Srs_RatingError_KeepsCardAndOffersReload()
    {
        _api.GetJsonHandler = _ => new SrsDueResponse([Card("good morning", "доброе утро")]);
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

        _api.PostJsonHandler = (_, _) => Task.FromResult<object?>(ReviewResponse());

        Click(section, "Обновить очередь");
        section.WaitForAssertion(() =>
        {
            Assert.Contains("1 карточка к повторению", section.Markup);
            Assert.Contains("Начать повторение", section.Markup);
        });
    }

    private static SrsReviewResponse ReviewResponse()
        => new(Guid.NewGuid(), "good", 1, 2.5, 1, DateTimeOffset.UtcNow.AddDays(1));

    private static void Click(IRenderedComponent<SrsReviewSection> section, string label)
        => section.FindAll("button")
            .Single(button => button.TextContent.Trim() == label)
            .Click();
}
