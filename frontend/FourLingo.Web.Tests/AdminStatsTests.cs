using System.Net;
using Bunit;
using Bunit.TestDoubles;
using FourLingo.Web.Layout;
using FourLingo.Web.Pages;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class AdminStatsTests : BunitContext
{
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    private readonly FakeApiClient _api = new();

    public AdminStatsTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IApiClient>(_api);
    }

    private void SetupDefaultEndpoints(
        StatsOverview? overview = null,
        LessonStatsResponse? lessons = null,
        TopicErrorStatsResponse? errors = null)
    {
        _api.GetJsonAsyncHandler = url =>
        {
            if (url == "api/v1/admin/stats/overview")
            {
                return Task.FromResult<object?>(overview ?? new StatsOverview(120, 18, 64, 95, 42, 310, 1200));
            }

            if (url.StartsWith("api/v1/admin/stats/lessons", StringComparison.Ordinal))
            {
                return Task.FromResult<object?>(lessons ?? new LessonStatsResponse([]));
            }

            if (url.StartsWith("api/v1/admin/stats/errors", StringComparison.Ordinal))
            {
                return Task.FromResult<object?>(errors ?? new TopicErrorStatsResponse([]));
            }

            throw new InvalidOperationException($"Неожиданный URL: {url}");
        };
    }

    [Fact]
    public async Task MainLayout_ShowsStatsLinkOnlyForAdmin_AndPageHasAdminAuthorize()
    {
        var auth = this.AddAuthorization();
        auth.SetAuthorized("student@example.com");
        auth.SetRoles("Student");

        var studentLayout = Render<MainLayout>();
        Assert.DoesNotContain("/admin/stats", studentLayout.Markup);

        await DisposeComponentsAsync();

        auth.SetAuthorized("admin@example.com");
        auth.SetRoles("Admin");

        var adminLayout = Render<MainLayout>();
        Assert.Contains("/admin/stats", adminLayout.Markup);
        Assert.Contains("Статистика", adminLayout.Markup);

        var attr = Assert.IsType<AuthorizeAttribute>(
            Attribute.GetCustomAttribute(typeof(AdminStats), typeof(AuthorizeAttribute)));
        Assert.Equal("Admin", attr.Roles);
    }

    [Fact]
    public void AdminStats_RendersOverviewLessonsWithNullsAndUnpublishedBadge_AndWeakTopics()
    {
        var publishedLesson = new LessonStatsItem(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Hello!",
            "Английский A1",
            "Приветствие",
            CourseIsPublished: true,
            StartedCount: 40,
            CompletedCount: 35,
            PassedCount: 28,
            AverageScore: 74,
            LastCompletedAtUtc: new DateTimeOffset(2026, 11, 27, 18, 0, 0, TimeSpan.Zero));

        var draftLessonWithNulls = new LessonStatsItem(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Черновой урок",
            "Снятый курс",
            "Модуль 1",
            CourseIsPublished: false,
            StartedCount: 3,
            CompletedCount: 0,
            PassedCount: 0,
            AverageScore: null,
            LastCompletedAtUtc: null);

        var weakTopic = new TopicErrorStatsItem(
            "polite_forms",
            "Вежливые формы",
            AnsweredCount: 120,
            CorrectCount: 60,
            IncorrectCount: 60,
            AccuracyPercent: 50,
            Weak: true);

        var strongTopic = new TopicErrorStatsItem(
            "greetings",
            "Приветствия",
            AnsweredCount: 2,
            CorrectCount: 0,
            IncorrectCount: 2,
            AccuracyPercent: 0,
            Weak: false);

        SetupDefaultEndpoints(
            lessons: new LessonStatsResponse([publishedLesson, draftLessonWithNulls]),
            errors: new TopicErrorStatsResponse([weakTopic, strongTopic]));

        var page = Render<AdminStats>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("120", page.Markup);
            Assert.Contains("1200", page.Markup);

            Assert.Contains("Hello!", page.Markup);
            Assert.Contains("74%", page.Markup);
            Assert.Contains("Черновой урок", page.Markup);
            Assert.Contains("Черновик", page.Markup);
            Assert.Contains("—", page.Markup);

            Assert.Contains("Вежливые формы", page.Markup);
            Assert.Contains("Слабая тема", page.Markup);
            Assert.Contains("Приветствия", page.Markup);
        });
    }

    [Fact]
    public void AdminStats_EmptyResponses_ShowEmptyStatesWithoutCrash()
    {
        SetupDefaultEndpoints(
            overview: new StatsOverview(0, 0, 0, 0, 0, 0, 0),
            lessons: new LessonStatsResponse([]),
            errors: new TopicErrorStatsResponse([]));

        var page = Render<AdminStats>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Пока нет завершённых попыток", page.Markup);
            Assert.Contains("Ошибок нет", page.Markup);
        });
    }

    [Fact]
    public void AdminStats_LimitOutOfRange_ShowsFieldErrorWithoutCallingApi()
    {
        var lessonCalls = 0;
        var errorCalls = 0;

        _api.GetJsonAsyncHandler = url =>
        {
            if (url == "api/v1/admin/stats/overview")
            {
                return Task.FromResult<object?>(new StatsOverview(10, 2, 5, 8, 3, 10, 20));
            }

            if (url.StartsWith("api/v1/admin/stats/lessons", StringComparison.Ordinal))
            {
                lessonCalls++;
                return Task.FromResult<object?>(new LessonStatsResponse([]));
            }

            errorCalls++;
            return Task.FromResult<object?>(new TopicErrorStatsResponse([]));
        };

        var page = Render<AdminStats>();
        page.WaitForAssertion(() =>
        {
            Assert.Equal(1, lessonCalls);
            Assert.Equal(1, errorCalls);
        });

        page.Find("#lessons-limit-input").Input("0");
        page.FindAll("form")[0].Submit();

        page.Find("#errors-limit-input").Input("101");
        page.FindAll("form")[1].Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Укажите число от 1 до 100.", page.Markup);
            Assert.Equal(1, lessonCalls);
            Assert.Equal(1, errorCalls);
        });
    }

    [Fact]
    public void AdminStats_ErrorInOneSection_DoesNotBreakOtherSections_AndSupportsRetry()
    {
        var overviewAttempts = 0;

        _api.GetJsonAsyncHandler = url =>
        {
            if (url == "api/v1/admin/stats/overview")
            {
                overviewAttempts++;
                return overviewAttempts == 1
                    ? Task.FromException<object?>(new ApiException("Сервис недоступен", HttpStatusCode.ServiceUnavailable, NoErrors))
                    : Task.FromResult<object?>(new StatsOverview(55, 4, 12, 30, 9, 25, 80));
            }

            if (url.StartsWith("api/v1/admin/stats/lessons", StringComparison.Ordinal))
            {
                return Task.FromException<object?>(new HttpRequestException("Network failure"));
            }

            return Task.FromResult<object?>(new TopicErrorStatsResponse([]));
        };

        var page = Render<AdminStats>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Не удалось загрузить обзор статистики", page.Markup);
            Assert.Contains("Не удалось загрузить статистику уроков", page.Markup);
            Assert.Contains("Ошибок нет", page.Markup);
        });

        page.FindAll("button").First(b => b.TextContent.Contains("Повторить")).Click();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("55", page.Markup);
            Assert.Contains("80", page.Markup);
        });
    }
}
