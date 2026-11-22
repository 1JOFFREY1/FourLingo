using System.Net;
using Bunit;
using FourLingo.Web.Pages;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Content;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class CatalogTests : BunitContext
{
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    private readonly FakeApiClient _api = new();

    public CatalogTests()
    {
        Services.AddSingleton<IApiClient>(_api);
    }

    private static CourseSummary Summary(
        string title = "Английский A1",
        int moduleCount = 3,
        int lessonCount = 12,
        int completedLessonCount = 4,
        int progressPercent = 33)
        => new(
            Guid.NewGuid(),
            title,
            "Базовый курс для начинающих",
            1,
            moduleCount,
            lessonCount,
            completedLessonCount,
            progressPercent);

    private static CourseDetail Detail()
    {
        LessonSummary[] lessons =
        [
            new(Guid.NewGuid(), "Hello!", 1, 5, Completed: true, BestScore: 100, AttemptCount: 2),
            new(Guid.NewGuid(), "Good morning", 2, 4, Completed: false, BestScore: null, AttemptCount: 0)
        ];

        return new CourseDetail(
            Guid.NewGuid(),
            "Английский A1",
            "Базовый курс для начинающих",
            1,
            ProgressPercent: 50,
            [new CourseModule(Guid.NewGuid(), "Приветствие", "Первые фразы", 1, 50, lessons)]);
    }

    [Fact]
    public void Courses_EmptyCatalog_ShowsEmptyState()
    {
        _api.GetJsonHandler = _ => Array.Empty<CourseSummary>();

        var page = Render<Courses>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Каталог пока пуст", page.Markup);
            Assert.DoesNotContain("Не удалось загрузить каталог", page.Markup);
        });
    }

    [Fact]
    public void Courses_Error_OffersRetryAndRecovers()
    {
        var calls = 0;
        _api.GetJsonHandler = _ =>
        {
            calls++;
            return calls == 1
                ? throw new ApiException("Сервер недоступен", HttpStatusCode.InternalServerError, NoErrors)
                : new[] { Summary() };
        };

        var page = Render<Courses>();

        page.WaitForAssertion(() => Assert.Contains("Не удалось загрузить каталог", page.Markup));

        page.FindAll("button").First(button => button.TextContent.Contains("Повторить")).Click();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Английский A1", page.Markup);
            Assert.Equal(2, calls);
        });
    }

    [Fact]
    public void Courses_ShowsServerProgressAndCourseLink()
    {
        var course = Summary(progressPercent: 33, moduleCount: 3);
        _api.GetJsonHandler = _ => new[] { course };

        var page = Render<Courses>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Английский A1", page.Markup);
            Assert.Contains("Базовый курс для начинающих", page.Markup);
            Assert.Contains("33%", page.Markup);
            Assert.Contains("пройдено 4", page.Markup);

            var link = page.Find($"a[href='courses/{course.Id}']");
            Assert.Contains("Открыть курс", link.TextContent);
        });
    }

    [Fact]
    public void Course_ShowsModulesLessonsAndProgress()
    {
        var course = Detail();
        _api.GetJsonHandler = _ => course;

        var page = Render<Course>(parameters =>
            parameters.Add(component => component.CourseId, course.Id));

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Приветствие", page.Markup);
            Assert.Contains("Hello!", page.Markup);
            Assert.Contains("Пройден", page.Markup);
            Assert.Contains("Лучший: 100%", page.Markup);
            Assert.Contains("Не пройден", page.Markup);
            Assert.Contains("50%", page.Markup);
        });
    }

    [Fact]
    public void Course_WithoutModules_ShowsEmptyState()
    {
        _api.GetJsonHandler = _ => new CourseDetail(
            Guid.NewGuid(),
            "Пустой курс",
            "Материалов пока нет",
            1,
            ProgressPercent: 0,
            []);

        var page = Render<Course>(parameters =>
            parameters.Add(component => component.CourseId, Guid.NewGuid()));

        page.WaitForAssertion(() =>
        {
            Assert.Contains("В курсе пока нет уроков", page.Markup);
            Assert.DoesNotContain("Не удалось загрузить курс", page.Markup);
        });
    }

    [Fact]
    public void Course_NotFound_OffersCatalogLink()
    {
        _api.GetJsonHandler = _ => throw new ApiException(
            "Курс не найден",
            HttpStatusCode.NotFound,
            NoErrors,
            code: "course_not_found");

        var page = Render<Course>(parameters =>
            parameters.Add(component => component.CourseId, Guid.NewGuid()));

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Курс недоступен", page.Markup);
            Assert.Contains("Вернуться в каталог", page.Markup);
            Assert.DoesNotContain("Не удалось загрузить курс", page.Markup);
        });
    }

    [Fact]
    public void Course_Error_OffersRetry()
    {
        _api.GetJsonHandler = _ => throw new ApiException(
            "Сервер недоступен",
            HttpStatusCode.InternalServerError,
            NoErrors);

        var page = Render<Course>(parameters =>
            parameters.Add(component => component.CourseId, Guid.NewGuid()));

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Не удалось загрузить курс", page.Markup);
            Assert.Contains("Повторить", page.Markup);
        });
    }
}
