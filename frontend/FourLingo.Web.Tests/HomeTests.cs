using System.Net;
using Bunit;
using Bunit.TestDoubles;
using FourLingo.Web.Pages;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Content;
using FourLingo.Web.Services.Progress;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class HomeTests : BunitContext
{
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    private readonly FakeApiClient _api = new();
    private readonly List<string> _getUrls = new();

    public HomeTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IApiClient>(_api);
    }

    private void SetAuth(bool authenticated, string name = "Анна", bool admin = false)
    {
        var auth = this.AddAuthorization();
        if (!authenticated)
        {
            auth.SetNotAuthorized();
            return;
        }

        auth.SetAuthorized(name);
        auth.SetRoles(admin ? ["Admin"] : ["Student"]);
    }

    [Fact]
    public void Home_Guest_ShowsLandingAndDoesNotCallProtectedApis()
    {
        SetAuth(authenticated: false);

        var page = Render<Home>();

        Assert.Contains("Учите английский понятно, регулярно и с поддержкой ИИ", page.Markup);
        Assert.Contains("href=\"/register\"", page.Markup);
        Assert.Contains("href=\"/login\"", page.Markup);
        Assert.Contains("ИИ-собеседник", page.Markup);
        Assert.Contains("Как это работает", page.Markup);
        Assert.Empty(_getUrls);
    }

    [Fact]
    public void Home_Student_ShowsSummaryAndCourses()
    {
        SetAuth(authenticated: true, name: "Анна");
        _api.GetJsonHandler = url =>
        {
            _getUrls.Add(url);
            return url switch
            {
                "api/v1/progress/summary" => new ProgressSummary(
                    TotalXp: 1240,
                    Level: 5,
                    NextLevelXp: 1500,
                    LevelProgressPercent: 43,
                    Streak: new StreakInfo(Current: 7, Best: 12, FreezeCount: 0),
                    DailyGoal: new DailyGoalInfo(TargetXp: 50, TodayXp: 30, GoalMet: false),
                    LessonsCompletedCount: 4,
                    OverallAccuracyPercent: 79),
                "api/v1/content/courses" => new[]
                {
                    new CourseSummary(Guid.Parse("6d1f1a1e-0a8e-4a67-9f2e-5b1c0d7a2f10"), "Английский A1", "База", 1, 2, 12, 4, 33),
                    new CourseSummary(Guid.Parse("7e2f2b2f-1b9f-4b78-8f3f-6c2d1e8b3a21"), "Английский A2", "Дальше", 2, 1, 8, 0, 0)
                },
                _ => throw new InvalidOperationException($"Unexpected GET {url}")
            };
        };

        var page = Render<Home>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Привет, Анна!", page.Markup);
            Assert.Contains("Уровень 5", page.Markup);
            Assert.Contains("1240 XP всего", page.Markup);
            Assert.Contains("Рекомендуем продолжить", page.Markup);
            Assert.Contains("Английский A1", page.Markup);
        });

        Assert.Contains("api/v1/progress/summary", _getUrls);
        Assert.Contains("api/v1/content/courses", _getUrls);
    }

    [Fact]
    public void Home_ContinueCourse_PrefersInProgress_AndDoesNotDuplicateCard()
    {
        SetAuth(authenticated: true);
        var completedId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var inProgressId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var notStartedId = Guid.Parse("33333333-3333-3333-3333-333333333333");

        _api.GetJsonHandler = url =>
        {
            _getUrls.Add(url);
            return url switch
            {
                "api/v1/progress/summary" => new ProgressSummary(0, 1, 100, 0, new StreakInfo(0, 0, 0), new DailyGoalInfo(30, 0, false), 0, 0),
                "api/v1/content/courses" => new[]
                {
                    new CourseSummary(completedId, "Курс завершённый", "Done", 1, 1, 5, 5, 100),
                    new CourseSummary(inProgressId, "Курс в процессе", "Now", 1, 1, 5, 2, 40),
                    new CourseSummary(notStartedId, "Курс не начат", "Next", 1, 1, 5, 0, 0)
                },
                _ => throw new InvalidOperationException($"Unexpected GET {url}")
            };
        };

        var page = Render<Home>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Рекомендуем продолжить", page.Markup);
            Assert.Contains("Курс в процессе", page.Markup);
            // continue card + list should not duplicate the selected course title link context excessively
            Assert.Equal(1, CountOccurrences(page.Markup, $"href=\"/courses/{inProgressId}\""));
        });
    }

    [Fact]
    public void Home_SummaryError_DoesNotBreakCourses()
    {
        SetAuth(authenticated: true);
        _api.GetJsonHandler = url =>
        {
            _getUrls.Add(url);
            return url switch
            {
                "api/v1/progress/summary" => throw new ApiException("Сервер недоступен", HttpStatusCode.InternalServerError, NoErrors),
                "api/v1/content/courses" => new[]
                {
                    new CourseSummary(Guid.Parse("6d1f1a1e-0a8e-4a67-9f2e-5b1c0d7a2f10"), "Английский A1", "База", 1, 2, 12, 4, 33)
                },
                _ => throw new InvalidOperationException($"Unexpected GET {url}")
            };
        };

        var page = Render<Home>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Не удалось загрузить сводку", page.Markup);
            Assert.Contains("Английский A1", page.Markup);
            Assert.Contains("Повторить", page.Markup);
        });
    }

    [Fact]
    public void Home_CoursesError_DoesNotBreakSummary()
    {
        SetAuth(authenticated: true);
        _api.GetJsonHandler = url =>
        {
            _getUrls.Add(url);
            return url switch
            {
                "api/v1/progress/summary" => new ProgressSummary(100, 2, 200, 50, new StreakInfo(1, 2, 0), new DailyGoalInfo(30, 10, false), 1, 80),
                "api/v1/content/courses" => throw new ApiException("Сервер недоступен", HttpStatusCode.InternalServerError, NoErrors),
                _ => throw new InvalidOperationException($"Unexpected GET {url}")
            };
        };

        var page = Render<Home>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Уровень 2", page.Markup);
            Assert.Contains("Не удалось загрузить курсы", page.Markup);
            Assert.Contains("Повторить", page.Markup);
        });
    }

    [Fact]
    public void Home_EmptyCourses_ShowsEmptyState()
    {
        SetAuth(authenticated: true);
        _api.GetJsonHandler = url =>
        {
            _getUrls.Add(url);
            return url switch
            {
                "api/v1/progress/summary" => new ProgressSummary(0, 1, 100, 0, new StreakInfo(0, 0, 0), new DailyGoalInfo(30, 0, false), 0, 0),
                "api/v1/content/courses" => Array.Empty<CourseSummary>(),
                _ => throw new InvalidOperationException($"Unexpected GET {url}")
            };
        };

        var page = Render<Home>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Пока нет доступных курсов", page.Markup);
            Assert.DoesNotContain("Рекомендуем продолжить", page.Markup);
        });
    }

    [Fact]
    public void Home_Admin_ShowsAdminQuickLinks()
    {
        SetAuth(authenticated: true, admin: true);
        _api.GetJsonHandler = url =>
        {
            _getUrls.Add(url);
            return url switch
            {
                "api/v1/progress/summary" => new ProgressSummary(0, 1, 100, 0, new StreakInfo(0, 0, 0), new DailyGoalInfo(30, 0, false), 0, 0),
                "api/v1/content/courses" => Array.Empty<CourseSummary>(),
                _ => throw new InvalidOperationException($"Unexpected GET {url}")
            };
        };

        var page = Render<Home>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Админка: курсы", page.Markup);
            Assert.Contains("Админка: статистика", page.Markup);
        });
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }
}
