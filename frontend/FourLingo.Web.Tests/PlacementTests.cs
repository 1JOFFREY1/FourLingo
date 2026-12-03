using System.Net;
using Bunit;
using FourLingo.Web.Pages;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Personalization;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class PlacementTests : BunitContext
{
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    private readonly FakeApiClient _api = new();

    public PlacementTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IApiClient>(_api);
    }

    private static PlacementQuestionDto Question(
        string id,
        string prompt,
        params string[] options)
        => new(
            id,
            Level: 1,
            prompt,
            options
                .Select((text, index) => new PlacementOptionDto(((char)('a' + index)).ToString(), text))
                .ToList());

    private static PlacementQuestionsResponse Questions()
        => new(
            QuestionCount: 3,
            EstimatedMinutes: 7,
            Questions:
            [
                Question("pt-a1-1", "Как поздороваться утром?", "Good morning", "Good night", "Goodbye", "Please"),
                Question("pt-a1-2", "Как попрощаться?", "Goodbye", "Good morning", "Hello", "Thanks"),
                Question("pt-a1-3", "Как поблагодарить?", "Please", "Sorry", "Thank you", "Hello")
            ]);

    private static PlacementTestResponse Result(
        bool levelRaised,
        Guid? startModuleId = null)
        => new(
            Level: 2,
            LevelCode: "A2",
            PreviousLevel: 1,
            LevelRaised: levelRaised,
            CorrectCount: 7,
            QuestionCount: 15,
            PerLevel:
            [
                new PlacementLevelResultDto(1, 3, Passed: true),
                new PlacementLevelResultDto(2, 2, Passed: true),
                new PlacementLevelResultDto(3, 1, Passed: false),
                new PlacementLevelResultDto(4, 1, Passed: false),
                new PlacementLevelResultDto(5, 0, Passed: false)
            ],
            StartModuleId: startModuleId,
            TakenAtUtc: DateTimeOffset.UtcNow);

    [Fact]
    public void Loading_ShowsStatusUntilQuestionsArrive()
    {
        var pending = new TaskCompletionSource<object?>();
        _api.PostAsyncHandler = _ => pending.Task;

        var page = Render<Placement>();

        Assert.Contains("Загружаем вопросы", page.Markup);

        pending.SetResult(Questions());

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Входной тест", page.Markup);
            Assert.Contains("3 вопроса · примерно 7 минут", page.Markup);
            Assert.Contains("Начать тест", page.Markup);
        });
    }

    [Fact]
    public void LoadError_OffersRetry()
    {
        _api.PostAsyncHandler = _ => throw new HttpRequestException("network down");

        var page = Render<Placement>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Не удалось загрузить входной тест", page.Markup);
            Assert.Contains("Не удалось связаться с сервером", page.Markup);
            Assert.Contains("Повторить", page.Markup);
        });

        _api.PostAsyncHandler = _ => Task.FromResult<object?>(Questions());

        Click(page, "Повторить");

        page.WaitForAssertion(() => Assert.Contains("Начать тест", page.Markup));
    }

    [Fact]
    public void EmptyQuestionBank_ShowsEmptyState()
    {
        _api.PostAsyncHandler = _ => Task.FromResult<object?>(
            new PlacementQuestionsResponse(0, 7, []));

        var page = Render<Placement>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Вопросы теста недоступны", page.Markup);
            Assert.DoesNotContain("Начать тест", page.Markup);
        });
    }

    [Fact]
    public void PartialAnswers_AreSubmittedTogetherAtTheEnd()
    {
        _api.PostAsyncHandler = _ => Task.FromResult<object?>(Questions());

        PlacementTestRequest? submitted = null;
        _api.PostJsonHandler = (_, body) =>
        {
            submitted = (PlacementTestRequest)body!;
            return Task.FromResult<object?>(Result(levelRaised: true));
        };

        var page = OpenQuestions();

        ClickOption(page, "Good morning");
        Click(page, "Далее");
        page.WaitForAssertion(() => Assert.Contains("Вопрос 2 из 3", page.Markup));

        Click(page, "Пропустить вопрос");
        page.WaitForAssertion(() => Assert.Contains("Вопрос 3 из 3", page.Markup));

        ClickOption(page, "Thank you");
        Click(page, "Завершить тест");

        page.WaitForAssertion(() => Assert.Contains("Ваш уровень — A2", page.Markup));

        Assert.NotNull(submitted);
        Assert.Equal(
            new[]
            {
                new PlacementAnswerDto("pt-a1-1", "a"),
                new PlacementAnswerDto("pt-a1-3", "c")
            },
            submitted.Answers);
        Assert.Contains("api/v1/placement-test", _api.PostedUrls);
    }

    [Fact]
    public void Result_LevelRaised_ShowsNewLevelAndStartModuleButton()
    {
        _api.PostAsyncHandler = _ => Task.FromResult<object?>(Questions());
        _api.PostJsonHandler = (_, _) => Task.FromResult<object?>(Result(
            levelRaised: true,
            startModuleId: Guid.NewGuid()));

        var page = OpenQuestions();
        CompleteTest(page);

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Ваш уровень — A2", page.Markup);
            Assert.Contains("Уровень повышен: A1 → A2", page.Markup);
            Assert.Contains("Верно 7 из 15", page.Markup);
            Assert.Contains("Разбивка по уровням", page.Markup);
            Assert.Contains("3 из 3", page.Markup);
            Assert.Contains("Пройден", page.Markup);
            Assert.Contains("Не пройден", page.Markup);
            Assert.Contains("К стартовому модулю", page.Markup);
            Assert.DoesNotContain("К каталогу", page.Markup);
        });
    }

    [Fact]
    public void Result_LevelNotRaised_ShowsUnchangedLevel()
    {
        _api.PostAsyncHandler = _ => Task.FromResult<object?>(Questions());
        _api.PostJsonHandler = (_, _) => Task.FromResult<object?>(Result(
            levelRaised: false,
            startModuleId: Guid.NewGuid()));

        var page = OpenQuestions();
        CompleteTest(page);

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Ваш уровень — A2", page.Markup);
            Assert.Contains("Уровень без изменений: A2", page.Markup);
            Assert.DoesNotContain("Уровень повышен", page.Markup);
        });
    }

    [Fact]
    public void Result_NoStartModule_ShowsCatalogLinkAndExplanation()
    {
        _api.PostAsyncHandler = _ => Task.FromResult<object?>(Questions());
        _api.PostJsonHandler = (_, _) => Task.FromResult<object?>(Result(
            levelRaised: true,
            startModuleId: null));

        var page = OpenQuestions();
        CompleteTest(page);

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Стартового модуля пока нет", page.Markup);
            Assert.Contains("Контента для уровня A2 пока нет", page.Markup);
            Assert.Contains("К каталогу", page.Markup);
            Assert.DoesNotContain("К стартовому модулю", page.Markup);
        });
    }

    [Fact]
    public void Result_Retake_StartsFromFirstQuestionAgain()
    {
        _api.PostAsyncHandler = _ => Task.FromResult<object?>(Questions());
        _api.PostJsonHandler = (_, _) => Task.FromResult<object?>(Result(levelRaised: true));

        var page = OpenQuestions();
        CompleteTest(page);
        page.WaitForAssertion(() => Assert.Contains("Ваш уровень — A2", page.Markup));

        Click(page, "Пройти ещё раз");

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Вопрос 1 из 3", page.Markup);
            Assert.Contains("Как поздороваться утром?", page.Markup);
            Assert.All(
                page.FindAll("button[role=radio]"),
                button => Assert.Equal("false", button.GetAttribute("aria-checked")));
        });
    }

    [Fact]
    public void Submit_PlacementAnswersInvalid_ShowsMappedError()
    {
        _api.PostAsyncHandler = _ => Task.FromResult<object?>(Questions());
        _api.PostJsonHandler = (_, _) => throw new ApiException(
            "Bad request",
            HttpStatusCode.BadRequest,
            NoErrors,
            code: "placement_answers_invalid");

        var page = OpenQuestions();
        CompleteTest(page);

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Не удалось отправить ответы", page.Markup);
            Assert.Contains("Сервер не принял ответы", page.Markup);
            Assert.Contains("Вопрос 3 из 3", page.Markup);
            Assert.DoesNotContain("Ваш уровень", page.Markup);
        });
    }

    private IRenderedComponent<Placement> OpenQuestions()
    {
        var page = Render<Placement>();
        page.WaitForAssertion(() => Assert.Contains("Начать тест", page.Markup));

        Click(page, "Начать тест");
        page.WaitForAssertion(() => Assert.Contains("Вопрос 1 из 3", page.Markup));
        return page;
    }

    private static void CompleteTest(IRenderedComponent<Placement> page)
    {
        for (var number = 1; number <= 3; number++)
        {
            ClickOption(page, page.FindAll("button[role=radio]")[0].TextContent.Trim());

            if (number < 3)
            {
                Click(page, "Далее");
                var next = number + 1;
                page.WaitForAssertion(() => Assert.Contains($"Вопрос {next} из 3", page.Markup));
            }
            else
            {
                Click(page, "Завершить тест");
            }
        }
    }

    private static void ClickOption(IRenderedComponent<Placement> page, string text)
        => page.FindAll("button[role=radio]")
            .Single(button => button.TextContent.Trim() == text)
            .Click();

    private static void Click(IRenderedComponent<Placement> page, string label)
        => page.FindAll("button")
            .Single(button => button.TextContent.Trim() == label)
            .Click();
}
