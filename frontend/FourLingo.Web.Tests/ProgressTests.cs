using System.Globalization;
using System.Net;
using System.Security.Claims;
using Bunit;
using FourLingo.Web.Components;
using FourLingo.Web.Layout;
using FourLingo.Web.Pages;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Progress;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class ProgressTests : BunitContext
{
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    private static readonly Guid CourseId = Guid.Parse("6d1f1a1e-0a8e-4a67-9f2e-5b1c0d7a2f10");

    private readonly FakeApiClient _api = new();

    public ProgressTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IApiClient>(_api);
    }

    private static ProgressSummary Summary(
        int totalXp = 1240,
        int level = 5,
        int targetXp = 50,
        int todayXp = 30,
        bool goalMet = false)
        => new(
            totalXp,
            level,
            NextLevelXp: 1500,
            LevelProgressPercent: 43,
            new StreakInfo(Current: 7, Best: 12, FreezeCount: 0),
            new DailyGoalInfo(targetXp, todayXp, goalMet),
            LessonsCompletedCount: 4,
            OverallAccuracyPercent: 79);

    private static ProgressOverview Overview(params ProgressCourse[] courses)
        => new(1240, 5, 1500, new StreakInfo(7, 12, 0), new DailyGoalInfo(50, 30, false), courses);

    private static ProgressCourse Course(string title = "Английский A1", int percent = 33, int lessonCount = 12, int completed = 4)
        => new(CourseId, title, Level: 1, lessonCount, completed, percent);

    private static TopicAccuracy Topic(string name, int accuracy, int answered, bool weak)
        => new(name.ToLowerInvariant(), name, answered, answered * accuracy / 100, accuracy, weak);

    private void UseHappyPath(
        ProgressOverview? overview = null,
        TopicsResponse? topics = null,
        AchievementCatalogResponse? achievements = null)
    {
        _api.GetJsonHandler = url => url switch
        {
            var u when u.Contains("progress/summary", StringComparison.Ordinal) => Summary(),
            var u when u.Contains("progress/achievements", StringComparison.Ordinal)
                => achievements ?? new AchievementCatalogResponse([
                    new AchievementItem("first_lesson", "Первый урок", "Пройдите первый урок", Earned: true, new DateTimeOffset(2026, 11, 18, 9, 18, 42, TimeSpan.Zero)),
                    new AchievementItem("streak_30", "Месяц серии", "Не прерывайте серию 30 дней", Earned: false, null)]),
            var u when u.Contains("progress/topics", StringComparison.Ordinal)
                => topics ?? new TopicsResponse([
                    Topic("Вежливые формы", accuracy: 50, answered: 6, weak: true),
                    Topic("Приветствия", accuracy: 79, answered: 24, weak: false)]),
            var u when u.Contains("api/v1/progress", StringComparison.Ordinal)
                => overview ?? Overview(Course()),
            _ => throw new InvalidOperationException($"Неожиданный GET {url}")
        };
    }

    private static ApiException ServerError(string message = "Сервер недоступен")
        => new(message, HttpStatusCode.InternalServerError, NoErrors);

    [Fact]
    public void Progress_ShowsAllDashboardBlocks()
    {
        UseHappyPath();

        var page = Render<Progress>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("1240 XP", page.Markup);
            Assert.Contains("Английский A1", page.Markup);
            Assert.Contains("Вежливые формы", page.Markup);
            Assert.Contains("Первый урок", page.Markup);
            Assert.Contains("Месяц серии", page.Markup);
        });
    }

    [Fact]
    public void Progress_WeakTopicsBlockShowsOnlyServerMarkedTopics()
    {
        UseHappyPath();

        var page = Render<Progress>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Вежливые формы", page.Markup);
            Assert.DoesNotContain("Приветствия", page.Markup);
        });
    }

    [Fact]
    public void Progress_NoWeakTopics_ShowsEmptyState()
    {
        UseHappyPath(topics: new TopicsResponse([Topic("Приветствия", accuracy: 79, answered: 24, weak: false)]));

        var page = Render<Progress>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Слабых тем нет", page.Markup);
            Assert.DoesNotContain("Приветствия", page.Markup);
        });
    }

    [Fact]
    public void Progress_NoCoursesAndNoAchievements_ShowsEmptyStates()
    {
        UseHappyPath(
            overview: Overview(),
            achievements: new AchievementCatalogResponse([]));

        var page = Render<Progress>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Курсов пока нет", page.Markup);
            Assert.Contains("Достижений пока нет", page.Markup);
        });
    }

    [Fact]
    public void Progress_CoursesFail_KeepsOtherBlocksAndOffersRetry()
    {
        UseHappyPath();
        var original = _api.GetJsonHandler!;
        _api.GetJsonHandler = url => url.Contains("progress/summary", StringComparison.Ordinal)
            || url.Contains("progress/achievements", StringComparison.Ordinal)
            || url.Contains("progress/topics", StringComparison.Ordinal)
            ? original(url)
            : throw ServerError();

        var page = Render<Progress>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Не удалось загрузить прогресс по курсам", page.Markup);
            Assert.Contains("Первый урок", page.Markup);
            Assert.Contains("Вежливые формы", page.Markup);
        });

        UseHappyPath();
        page.FindAll("button")
            .First(button => button.TextContent.Trim() == "Повторить")
            .Click();

        page.WaitForAssertion(() =>
        {
            Assert.DoesNotContain("Не удалось загрузить прогресс по курсам", page.Markup);
            Assert.Contains("Английский A1", page.Markup);
        });
    }

    [Fact]
    public void Progress_EmptyServerResponse_ShowsErrorState()
    {
        UseHappyPath();
        var original = _api.GetJsonHandler!;
        _api.GetJsonHandler = url => url.Contains("progress/achievements", StringComparison.Ordinal)
            ? null
            : original(url);

        var page = Render<Progress>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Сервер вернул пустой ответ", page.Markup);
            Assert.Contains("Не удалось загрузить достижения", page.Markup);
            Assert.Contains("Английский A1", page.Markup);
        });
    }

    [Fact]
    public void AchievementsList_ShowsEarnedAndLockedStates()
    {
        var cut = Render<AchievementsList>(parameters => parameters.Add(
            component => component.Achievements,
            new AchievementItem[]
            {
                new("first_lesson", "Первый урок", "Пройдите первый урок", Earned: true, new DateTimeOffset(2026, 11, 18, 9, 18, 42, TimeSpan.Zero)),
                new("streak_30", "Месяц серии", "Не прерывайте серию 30 дней", Earned: false, null)
            }));

        var items = cut.FindAll("li");

        Assert.Equal(2, items.Count);
        Assert.Contains("fl-achievement--earned", items[0].ClassList);
        Assert.Contains("fl-achievement--locked", items[1].ClassList);
        Assert.Contains("Получено", items[0].TextContent);
        Assert.Contains("18.11.2026", items[0].TextContent);
        Assert.Contains("В процессе", items[1].TextContent);
        Assert.Contains("Ещё не получено", items[1].TextContent);
    }

    [Fact]
    public void DailyGoal_ChangesTargetThroughPut()
    {
        _api.PutJsonHandler = (_, _) => Task.FromResult<object?>(new DailyGoalResponse(120, TodayXp: 30, GoalMet: false));

        var editor = Render<DailyGoalEditor>(parameters => parameters.Add(component => component.TargetXp, 50));

        editor.Find("select").Change("120");
        editor.Find("form").Submit();

        editor.WaitForAssertion(() =>
        {
            Assert.Contains("Дневная цель обновлена", editor.Markup);
            Assert.Single(_api.PutUrls);
            Assert.Equal("api/v1/progress/daily-goal", _api.PutUrls[0]);
            Assert.Equal(new SetDailyGoalRequest(120), Assert.IsType<SetDailyGoalRequest>(_api.PutRequests[0]));
        });
    }

    [Theory]
    [InlineData("10")]
    [InlineData("500")]
    public void DailyGoal_AllowsBothEndsOfTheAcceptedRange(string value)
    {
        var target = int.Parse(value, CultureInfo.InvariantCulture);
        _api.PutJsonHandler = (_, _) => Task.FromResult<object?>(new DailyGoalResponse(target, TodayXp: 0, GoalMet: false));

        var editor = Render<DailyGoalEditor>(parameters => parameters.Add(component => component.TargetXp, 50));

        editor.Find("select").Change(value);
        editor.Find("form").Submit();

        editor.WaitForAssertion(() =>
        {
            Assert.Equal(new SetDailyGoalRequest(target), Assert.IsType<SetDailyGoalRequest>(_api.PutRequests[0]));
            Assert.Contains("Дневная цель обновлена", editor.Markup);
        });
    }

    [Fact]
    public void DailyGoal_ServerRejectsTarget_ShowsFieldErrorFromApi()
    {
        _api.PutJsonHandler = (_, _) => Task.FromException<object?>(new ApiException(
            "Дневная цель должна быть от 10 до 500 XP.",
            HttpStatusCode.BadRequest,
            NoErrors,
            code: "daily_goal_invalid"));

        var editor = Render<DailyGoalEditor>(parameters => parameters.Add(component => component.TargetXp, 50));

        editor.Find("select").Change("500");
        editor.Find("form").Submit();

        editor.WaitForAssertion(() =>
        {
            Assert.Single(_api.PutUrls);
            Assert.Contains("Дневная цель должна быть от 10 до 500 XP.", editor.Markup);
            Assert.DoesNotContain("Не удалось сохранить цель", editor.Markup);
        });
    }

    [Fact]
    public void DailyGoal_TransportFailure_ShowsRetryableError()
    {
        _api.PutJsonHandler = (_, _) => Task.FromException<object?>(new HttpRequestException("offline"));

        var editor = Render<DailyGoalEditor>(parameters => parameters.Add(component => component.TargetXp, 50));

        editor.Find("select").Change("90");
        editor.Find("form").Submit();

        editor.WaitForAssertion(() => Assert.Contains("Не удалось связаться с сервером", editor.Markup));

        _api.PutJsonHandler = (_, _) => Task.FromResult<object?>(new DailyGoalResponse(90, 30, false));
        editor.Find("form").Submit();

        editor.WaitForAssertion(() =>
        {
            Assert.Equal(2, _api.PutUrls.Count);
            Assert.Contains("Дневная цель обновлена", editor.Markup);
        });
    }

    [Fact]
    public void MainLayout_ShowsProgressNavForAuthorizedUser()
    {
        var layout = RenderLayout(isAuthenticated: true);

        Assert.Contains("Прогресс", layout.Markup);
        Assert.Contains("/progress", layout.Markup);
    }

    [Fact]
    public void MainLayout_HidesProgressNavForAnonymousUser()
    {
        var layout = RenderLayout(isAuthenticated: false);

        Assert.DoesNotContain("/progress", layout.Markup);
        Assert.Contains("Уроки", layout.Markup);
    }

    private IRenderedComponent<CascadingAuthenticationState> RenderLayout(bool isAuthenticated)
    {
        var identity = isAuthenticated
            ? new ClaimsIdentity([new Claim(ClaimTypes.Name, "Анна")], "test")
            : new ClaimsIdentity();

        var authState = new FixedAuthenticationStateProvider(new ClaimsPrincipal(identity));
        Services.AddSingleton<AuthenticationStateProvider>(authState);
        Services.AddSingleton<IAuthorizationService>(new AuthenticatedOnlyAuthorizationService());
        Services.AddSingleton<IAuthorizationPolicyProvider, DefaultAuthorizationPolicyProvider>();

        return Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<MainLayout>(layout =>
            layout.Add(
                component => component.Body,
                (RenderFragment)(builder => builder.AddContent(0, "Контент страницы")))));
    }

    private sealed class FixedAuthenticationStateProvider(ClaimsPrincipal user) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync()
            => Task.FromResult(new AuthenticationState(user));
    }

    private sealed class AuthenticatedOnlyAuthorizationService : IAuthorizationService
    {
        public Task<AuthorizationResult> AuthorizeAsync(
            ClaimsPrincipal user,
            object? resource,
            IEnumerable<IAuthorizationRequirement> requirements)
            => Task.FromResult(user.Identity?.IsAuthenticated == true
                ? AuthorizationResult.Success()
                : AuthorizationResult.Failed());

        public Task<AuthorizationResult> AuthorizeAsync(
            ClaimsPrincipal user,
            object? resource,
            string policyName)
            => Task.FromResult(user.Identity?.IsAuthenticated == true
                ? AuthorizationResult.Success()
                : AuthorizationResult.Failed());
    }
}
