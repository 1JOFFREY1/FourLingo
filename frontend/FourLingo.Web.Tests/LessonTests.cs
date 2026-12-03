using System.Net;
using Bunit;
using FourLingo.UI.Models;
using FourLingo.Web.Pages;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Content;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class LessonTests : BunitContext
{
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    private readonly Guid _lessonId = Guid.NewGuid();
    private readonly Guid _courseId = Guid.NewGuid();
    private readonly FakeApiClient _api = new();

    public LessonTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IApiClient>(_api);
    }

    private static LessonExercise Choice(
        string prompt,
        string[] texts,
        int order = 1,
        ExerciseType type = ExerciseType.Choice)
        => new(
            Guid.NewGuid(),
            order,
            type,
            prompt,
            ["greetings"],
            [.. texts.Select((text, index) => new ExerciseOption(Guid.NewGuid(), text))],
            []);

    private static LessonExercise Matching(string prompt, int order = 1)
        => new(
            Guid.NewGuid(),
            order,
            ExerciseType.Matching,
            prompt,
            ["greetings"],
            [],
            [
                new MatchingPair { Left = "Hello", Right = "Привет" },
                new MatchingPair { Left = "Goodbye", Right = "Пока" }
            ]);

    private LessonDetail BuildLesson(params LessonExercise[] exercises)
        => new(
            _lessonId,
            Guid.NewGuid(),
            _courseId,
            "Hello!",
            1,
            "Фраза Hello используется при приветствии.\nВечером говорят Good evening.",
            exercises.Length,
            exercises);

    private StartAttemptResponse Attempt(int exerciseCount, params Guid[] exerciseIds)
        => new(Guid.NewGuid(), _lessonId, DateTimeOffset.UtcNow, exerciseCount, exerciseIds);

    private IRenderedComponent<Lesson> RenderPage()
        => Render<Lesson>(parameters => parameters.Add(component => component.LessonId, _lessonId));

    private IRenderedComponent<Lesson> RenderStarted(params LessonExercise[] exercises)
    {
        _api.GetJsonHandler = _ => BuildLesson(exercises);
        _api.PostAsyncHandler = url => url.EndsWith("/attempts", StringComparison.Ordinal)
            ? Task.FromResult<object?>(Attempt(exercises.Length, [.. exercises.Select(exercise => exercise.Id)]))
            : throw new InvalidOperationException($"Неожиданный POST {url}");

        var page = RenderPage();
        WaitFor(page, "Начать урок");
        Click(page, "Начать урок");

        return page;
    }

    private static void WaitFor(IRenderedComponent<Lesson> page, string text)
        => page.WaitForAssertion(() => Assert.Contains(text, page.Markup));

    private static int Occurrences(string markup, string value)
        => markup.Split(value, StringSplitOptions.None).Length - 1;

    private static void Click(IRenderedComponent<Lesson> page, string label)
    {
        var button = page.FindAll("button").FirstOrDefault(button => button.TextContent.Trim() == label);
        if (button is not null)
        {
            button.Click();
            return;
        }

        // Варианты выбора в ChoiceExercise — это нативные radio внутри label:
        // кнопки с таким текстом нет, поэтому выбираем соответствующий переключатель.
        var optionLabel = page.FindAll("label").FirstOrDefault(l => l.TextContent.Trim() == label);
        if (optionLabel is not null)
        {
            optionLabel.QuerySelector("input[type=radio]")!.Change();
            return;
        }

        throw new InvalidOperationException($"Не найдена кнопка или вариант выбора с текстом '{label}'");
    }

    [Fact]
    public void Lesson_Loading_ShowsStatus()
    {
        var pending = new TaskCompletionSource<object?>();
        _api.GetJsonAsyncHandler = _ => pending.Task;

        var page = RenderPage();

        Assert.Contains("Загружаем урок", page.Markup);

        pending.SetResult(BuildLesson(Choice("Как поздороваться?", ["Good morning", "Good night"])));

        WaitFor(page, "Начать урок");
    }

    [Fact]
    public void Lesson_ShowsTheoryAndExerciseCount()
    {
        _api.GetJsonHandler = _ => BuildLesson(Choice("Как поздороваться?", ["Good morning"]));

        var page = RenderPage();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Hello!", page.Markup);
            Assert.Contains("Фраза Hello используется при приветствии.", page.Markup);
            Assert.Contains("Вечером говорят Good evening.", page.Markup);
            Assert.Contains("1 упражнение", page.Markup);
            Assert.Contains("Урок 1", page.Markup);

            // Порог сервер не отдаёт — он зафиксирован в LessonRules и должен совпадать с Content:PassingScore.
            Assert.Contains("порог прохождения — 60%", page.Markup);
        });
    }

    [Fact]
    public void Lesson_WithoutTheory_ExplainsThatThereIsNone()
    {
        _api.GetJsonHandler = _ => BuildLesson(Choice("Как поздороваться?", ["Good morning"])) with { Theory = null };

        var page = RenderPage();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Теории в этом уроке нет", page.Markup);
            Assert.DoesNotContain("Good morning", page.Markup);
        });
    }

    [Fact]
    public void Lesson_WithoutExercises_ShowsEmptyState()
    {
        _api.GetJsonHandler = _ => BuildLesson();

        var page = RenderPage();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("В уроке пока нет упражнений", page.Markup);
            Assert.DoesNotContain("Начать урок", page.Markup);
        });
    }

    [Fact]
    public void Lesson_Missing_OffersCatalog()
    {
        _api.GetJsonHandler = _ => throw new ApiException(
            "Урок не найден",
            HttpStatusCode.NotFound,
            NoErrors,
            "lesson_not_found");

        var page = RenderPage();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Урок недоступен", page.Markup);
            Assert.NotNull(page.Find("a[href='/courses']"));
        });
    }

    [Fact]
    public void Lesson_LoadError_OffersRetryAndRecovers()
    {
        var calls = 0;
        _api.GetJsonAsyncHandler = _ =>
        {
            calls++;
            return calls == 1
                ? Task.FromException<object?>(new ApiException("Сервер недоступен", HttpStatusCode.InternalServerError, NoErrors))
                : Task.FromResult<object?>(BuildLesson(Choice("Как поздороваться?", ["Good morning"])));
        };

        var page = RenderPage();

        WaitFor(page, "Не удалось загрузить урок");

        Click(page, "Повторить");

        WaitFor(page, "Начать урок");
        Assert.Equal(2, calls);
    }

    [Fact]
    public void Lesson_Start_CreatesAttemptAndShowsFirstExercise()
    {
        var page = RenderStarted(Choice("Как поздороваться?", ["Good morning", "Good night"]));

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Упражнение 1 из 1", page.Markup);
            Assert.Contains("Good morning", page.Markup);
            Assert.Contains("Выбор варианта", page.Markup);

            // Текст задания выводит сам компонент упражнения, карточка его не повторяет.
            Assert.Equal(1, Occurrences(page.Markup, "Как поздороваться?"));
        });

        Assert.Contains($"api/v1/content/lessons/{_lessonId}/attempts", _api.PostedUrls);
    }

    [Fact]
    public void Lesson_SelfLabelledExercise_ShowsNoExtraCardHeading()
    {
        var page = RenderStarted(Choice("Переведите: Здравствуйте", [], type: ExerciseType.Translation));

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Переведите предложение", page.Markup);
            Assert.DoesNotContain("Выбор варианта", page.Markup);
            Assert.Equal(1, Occurrences(page.Markup, "Переведите: Здравствуйте"));
        });
    }

    [Fact]
    public void Lesson_StartUsesAttemptOrderOfExercises()
    {
        var first = Choice("Как поздороваться?", ["Good morning"], order: 1);
        var second = Choice("Что говорят вечером?", ["Good evening"], order: 2);
        _api.GetJsonHandler = _ => BuildLesson(second, first);
        _api.PostAsyncHandler = _ => Task.FromResult<object?>(Attempt(2, second.Id, first.Id));

        var page = RenderPage();
        WaitFor(page, "Начать урок");
        Click(page, "Начать урок");

        WaitFor(page, "Упражнение 1 из 2");
        Assert.Contains("Что говорят вечером?", page.Markup);
        Assert.DoesNotContain("Как поздороваться?", page.Markup);
    }

    [Fact]
    public void Lesson_StartError_KeepsTheoryAndOffersRetry()
    {
        var exercise = Choice("Как поздороваться?", ["Good morning"]);
        _api.GetJsonHandler = _ => BuildLesson(exercise);

        var calls = 0;
        _api.PostAsyncHandler = _ =>
        {
            calls++;
            return calls == 1
                ? Task.FromException<object?>(new ApiException("Сервер недоступен", HttpStatusCode.InternalServerError, NoErrors))
                : Task.FromResult<object?>(Attempt(1, exercise.Id));
        };

        var page = RenderPage();
        WaitFor(page, "Начать урок");

        Click(page, "Начать урок");
        WaitFor(page, "Не удалось начать урок");

        Click(page, "Начать урок");
        WaitFor(page, "Упражнение 1 из 1");
        Assert.Equal(2, calls);
    }

    [Fact]
    public void Lesson_ChoiceAnswer_PostsOptionIdAndShowsServerVerdict()
    {
        var exercise = Choice("Как поздороваться?", ["Good morning", "Good night"]);
        var page = RenderStarted(exercise);
        WaitFor(page, "Good morning");

        _api.PostJsonHandler = (_, _) => Task.FromResult<object?>(
            new SubmitAnswerResponse(exercise.Id, IsCorrect: true, AnsweredCount: 1, ExerciseCount: 1));

        Click(page, "Good morning");
        Click(page, "Ответить");

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Верно", page.Markup);
            Assert.Contains("Показать результат", page.Markup);
        });

        var request = Assert.IsType<SubmitAnswerRequest>(Assert.Single(_api.PostedRequests));
        Assert.Equal(exercise.Id, request.ExerciseId);
        Assert.Equal(exercise.Options![0].Id, request.Answer.OptionId);
        Assert.Null(request.Answer.Text);
        Assert.Contains(_api.PostedUrls, url => url.EndsWith("/answers", StringComparison.Ordinal));
    }

    [Fact]
    public void Lesson_RepeatedClick_DoesNotSendAnswerTwice()
    {
        var exercise = Choice("Как поздороваться?", ["Good morning"]);
        var page = RenderStarted(exercise);
        WaitFor(page, "Good morning");

        var pending = new TaskCompletionSource<object?>();
        _api.PostJsonHandler = (_, _) => pending.Task;

        Click(page, "Good morning");
        Click(page, "Ответить");
        Click(page, "Ответить");

        Assert.Single(_api.PostedUrls, url => url.EndsWith("/answers", StringComparison.Ordinal));

        pending.SetResult(new SubmitAnswerResponse(exercise.Id, IsCorrect: false, AnsweredCount: 1, ExerciseCount: 1));

        WaitFor(page, "Неверно");
    }

    [Fact]
    public void Lesson_NetworkError_AllowsToFixAndResubmit()
    {
        var exercise = Choice("Как поздороваться?", ["Good morning"]);
        var page = RenderStarted(exercise);
        WaitFor(page, "Good morning");

        var calls = 0;
        _api.PostJsonHandler = (_, _) =>
        {
            calls++;
            return calls == 1
                ? Task.FromException<object?>(new HttpRequestException("offline"))
                : Task.FromResult<object?>(new SubmitAnswerResponse(
                    exercise.Id,
                    IsCorrect: true,
                    AnsweredCount: 1,
                    ExerciseCount: 1));
        };

        Click(page, "Good morning");
        Click(page, "Ответить");
        WaitFor(page, "Ответ не принят");

        Click(page, "Исправить ответ");
        WaitFor(page, "Good morning");
        Assert.DoesNotContain("Ответ не принят", page.Markup);

        Click(page, "Ответить");
        WaitFor(page, "Верно");
        Assert.Equal(2, calls);
    }

    [Fact]
    public void Lesson_AnswerAlreadySubmitted_ContinuesWithoutCrash()
    {
        var exercise = Choice("Как поздороваться?", ["Good morning"]);
        var page = RenderStarted(exercise);
        WaitFor(page, "Good morning");

        _api.PostJsonHandler = (_, _) => Task.FromException<object?>(new ApiException(
            "На это упражнение уже ответили",
            HttpStatusCode.Conflict,
            NoErrors,
            "answer_already_submitted"));

        Click(page, "Good morning");
        Click(page, "Ответить");

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Ответ уже был засчитан", page.Markup);
            Assert.DoesNotContain("Ответ не принят", page.Markup);
        });
    }

    [Fact]
    public void Lesson_AttemptAlreadyCompleted_OffersRestartInsteadOfCrash()
    {
        var exercise = Choice("Как поздороваться?", ["Good morning"]);
        var page = RenderStarted(exercise);
        WaitFor(page, "Good morning");

        _api.PostJsonHandler = (_, _) => Task.FromException<object?>(new ApiException(
            "Попытка уже завершена",
            HttpStatusCode.Conflict,
            NoErrors,
            "attempt_already_completed"));

        Click(page, "Good morning");
        Click(page, "Ответить");

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Попытка уже закрыта", page.Markup);
            Assert.Contains("Пройти урок заново", page.Markup);
        });

        Click(page, "Пройти урок заново");
        WaitFor(page, "Начать урок");
    }

    [Fact]
    public void Lesson_NextExercise_GetsFreshComponentWithoutOldAnswer()
    {
        var first = Choice("Как поздороваться?", ["Good morning", "Good night"], order: 1);
        var second = Choice("Что говорят вечером?", ["Good evening", "Goodbye"], order: 2);
        var page = RenderStarted(first, second);
        WaitFor(page, "Good morning");

        _api.PostJsonHandler = (_, body) => Task.FromResult<object?>(new SubmitAnswerResponse(
            ((SubmitAnswerRequest)body!).ExerciseId,
            IsCorrect: true,
            AnsweredCount: 1,
            ExerciseCount: 2));

        Click(page, "Good morning");
        Click(page, "Ответить");
        WaitFor(page, "Верно");

        Click(page, "Дальше");

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Упражнение 2 из 2", page.Markup);
            Assert.Contains("Good evening", page.Markup);
            Assert.DoesNotContain("Good morning", page.Markup);
        });

        Assert.True(
            page.FindAll("button").First(button => button.TextContent.Trim() == "Ответить").HasAttribute("disabled"));
    }

    [Fact]
    public void Lesson_Matching_PostsPairsFromComponent()
    {
        var exercise = Matching("Сопоставьте фразы и перевод");
        var page = RenderStarted(exercise);
        WaitFor(page, "Hello");

        _api.PostJsonHandler = (_, _) => Task.FromResult<object?>(new SubmitAnswerResponse(
            exercise.Id,
            IsCorrect: true,
            AnsweredCount: 1,
            ExerciseCount: 1));

        Click(page, "Hello");
        Click(page, "Привет");
        Click(page, "Goodbye");
        Click(page, "Пока");

        page.WaitForAssertion(() => Assert.False(
            page.FindAll("button").First(button => button.TextContent.Trim() == "Ответить").HasAttribute("disabled")));

        Click(page, "Ответить");

        WaitFor(page, "Верно");

        var request = Assert.IsType<SubmitAnswerRequest>(Assert.Single(_api.PostedRequests));
        Assert.Equal(2, request.Answer.Pairs!.Count);
        Assert.Contains(new AnswerPair("Hello", "Привет"), request.Answer.Pairs);
        Assert.Null(request.Answer.OptionId);
    }

    [Fact]
    public void Lesson_Complete_ShowsResultFromServerAndBreakdown()
    {
        var first = Choice("Как поздороваться?", ["Good morning"], order: 1);
        var second = Choice("Что говорят вечером?", ["Good evening"], order: 2);
        var page = RenderStarted(first, second);
        WaitFor(page, "Good morning");

        _api.PostJsonHandler = (_, body) => Task.FromResult<object?>(new SubmitAnswerResponse(
            ((SubmitAnswerRequest)body!).ExerciseId,
            IsCorrect: true,
            AnsweredCount: 1,
            ExerciseCount: 2));

        // Сервер считает оценку сам: 1 верный из 3, хотя в этой попытке отвечено на два упражнения.
        _api.PostAsyncHandler = url => url.EndsWith("/complete", StringComparison.Ordinal)
            ? Task.FromResult<object?>(new AttemptResult(
                Guid.NewGuid(),
                _lessonId,
                DateTimeOffset.UtcNow,
                CorrectCount: 1,
                ExerciseCount: 3,
                Score: 33,
                Passed: false,
                [
                    new ExerciseResult(first.Id, IsCorrect: true, Answered: true),
                    new ExerciseResult(second.Id, IsCorrect: false, Answered: true),
                    new ExerciseResult(Guid.NewGuid(), IsCorrect: false, Answered: false)
                ]))
            : throw new InvalidOperationException($"Неожиданный POST {url}");

        Click(page, "Good morning");
        Click(page, "Ответить");
        WaitFor(page, "Дальше");

        Click(page, "Дальше");
        Click(page, "Good evening");
        Click(page, "Ответить");
        WaitFor(page, "Показать результат");

        Click(page, "Показать результат");

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Оценка 33%", page.Markup);
            Assert.Contains("Урок не пройден", page.Markup);
            Assert.Contains("верный ответ", page.Markup);
            Assert.Contains("из 3", page.Markup);
            Assert.Contains("Разбор по упражнениям", page.Markup);
            Assert.Contains("Как поздороваться?", page.Markup);
            Assert.Contains("Нет ответа", page.Markup);
            Assert.Contains("Пройти снова", page.Markup);
            Assert.NotNull(page.Find("a[href='/courses']"));
        });
    }

    [Fact]
    public void Lesson_PassedResult_HighlightsSuccess()
    {
        var exercise = Choice("Как поздороваться?", ["Good morning"]);
        var page = RenderStarted(exercise);
        WaitFor(page, "Good morning");

        _api.PostJsonHandler = (_, _) => Task.FromResult<object?>(new SubmitAnswerResponse(
            exercise.Id,
            IsCorrect: true,
            AnsweredCount: 1,
            ExerciseCount: 1));

        _api.PostAsyncHandler = url => url.EndsWith("/complete", StringComparison.Ordinal)
            ? Task.FromResult<object?>(new AttemptResult(
                Guid.NewGuid(),
                _lessonId,
                DateTimeOffset.UtcNow,
                CorrectCount: 1,
                ExerciseCount: 1,
                Score: 100,
                Passed: true,
                [new ExerciseResult(exercise.Id, IsCorrect: true, Answered: true)]))
            : throw new InvalidOperationException($"Неожиданный POST {url}");

        Click(page, "Good morning");
        Click(page, "Ответить");
        WaitFor(page, "Показать результат");

        Click(page, "Показать результат");

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Урок пройден", page.Markup);
            Assert.Contains("Отлично, оценка 100%", page.Markup);
            Assert.DoesNotContain("Урок не пройден", page.Markup);
        });
    }

    [Fact]
    public void Lesson_CompleteFails_KeepsResultButton()
    {
        var exercise = Choice("Как поздороваться?", ["Good morning"]);
        var page = RenderStarted(exercise);
        WaitFor(page, "Good morning");

        _api.PostJsonHandler = (_, _) => Task.FromResult<object?>(new SubmitAnswerResponse(
            exercise.Id,
            IsCorrect: true,
            AnsweredCount: 1,
            ExerciseCount: 1));

        _api.PostAsyncHandler = url => url.EndsWith("/complete", StringComparison.Ordinal)
            ? Task.FromException<object?>(new ApiException("Сервер недоступен", HttpStatusCode.InternalServerError, NoErrors))
            : throw new InvalidOperationException($"Неожиданный POST {url}");

        Click(page, "Good morning");
        Click(page, "Ответить");
        WaitFor(page, "Показать результат");

        Click(page, "Показать результат");

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Не удалось показать результат", page.Markup);

            // Ошибка завершения — не ошибка ответа: отвеченное упражнение остаётся закрытым.
            Assert.DoesNotContain("Ответ не принят", page.Markup);
            Assert.DoesNotContain("Исправить ответ", page.Markup);
            Assert.Contains("Показать результат", page.Markup);
            Assert.True(page.FindAll("button")
                .First(button => button.TextContent.Trim() == "Ответить").HasAttribute("disabled"));
        });

        var before = CompleteCalls();
        Click(page, "Повторить");

        page.WaitForAssertion(() => Assert.Equal(before + 1, CompleteCalls()));
    }

    private int CompleteCalls()
        => _api.PostedUrls.Count(url => url.EndsWith("/complete", StringComparison.Ordinal));

    [Fact]
    public void CoursePage_LessonRows_LinkToPlayer()
    {
        var lesson = new LessonSummary(Guid.NewGuid(), "Hello!", 1, 5, Completed: false, BestScore: null, AttemptCount: 0);
        var repeat = new LessonSummary(Guid.NewGuid(), "Good morning", 2, 4, Completed: true, BestScore: 80, AttemptCount: 1);

        _api.GetJsonHandler = _ => new CourseDetail(
            _courseId,
            "Английский A1",
            "Базовый курс",
            1,
            ProgressPercent: 50,
            [new CourseModule(Guid.NewGuid(), "Приветствие", "Первые фразы", 1, 50, [lesson, repeat])]);

        var page = Render<FourLingo.Web.Pages.Course>(parameters =>
            parameters.Add(component => component.CourseId, _courseId));

        page.WaitForAssertion(() =>
        {
            Assert.NotNull(page.Find($"a[href='/lessons/{lesson.Id}']"));
            Assert.Contains("Начать", page.Markup);
            Assert.Contains("Пройти снова", page.Markup);
        });
    }
}
