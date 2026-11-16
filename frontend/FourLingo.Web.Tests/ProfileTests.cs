using System.Net;
using Bunit;
using FourLingo.Web.Pages;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Auth;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class ProfileTests : BunitContext
{
    private static readonly string[] StudentRoles = { "student" };

    private readonly FakeAuthApiClient _authApi = new();
    private readonly FakeApiClient _api = new();

    public ProfileTests()
    {
        Services.AddSingleton<IAuthApiClient>(_authApi);
        Services.AddSingleton<IApiClient>(_api);
        Services.AddSingleton<TokenStore>();
        Services.AddSingleton<AuthStateProvider>();
    }

    private static UserProfile Profile(
        string displayName = "Анна",
        string? timeZone = "Europe/Minsk",
        int dailyGoalXp = 50,
        int level = 1)
        => new(
            Guid.NewGuid(),
            "anna@example.com",
            displayName,
            StudentRoles,
            timeZone,
            dailyGoalXp,
            level,
            EmailConfirmed: true,
            DateTimeOffset.UtcNow);

    private string CurrentUri => Services.GetRequiredService<NavigationManager>().Uri;

    [Fact]
    public void Load_ShowsProfileDataAndLevel()
    {
        _api.GetJsonHandler = _ => Profile();

        var page = Render<Profile>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("anna@example.com", page.Markup);
            Assert.Contains("A1 — начальный", page.Markup);
            Assert.Contains("Europe/Minsk", page.Markup);
        });
    }

    [Fact]
    public void Load_ErrorOffersRetry()
    {
        _api.GetJsonHandler = _ => throw new ApiException(
            "Сервер недоступен",
            HttpStatusCode.InternalServerError,
            new Dictionary<string, string[]>());

        var page = Render<Profile>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Не удалось загрузить профиль", page.Markup);
            Assert.Contains("Повторить", page.Markup);
        });
    }

    [Fact]
    public void Save_SendsOnlyChangedFields()
    {
        var profile = Profile();
        _api.GetJsonHandler = _ => profile;
        _api.PatchJsonHandler = (_, body) =>
        {
            var request = (UpdateProfileRequest)body!;
            return Task.FromResult<object?>(
                Profile(request.DisplayName ?? profile.DisplayName));
        };

        var page = Render<Profile>();
        page.WaitForAssertion(() => Assert.Contains("anna@example.com", page.Markup));

        page.Find("input").Input("Анна Х.");
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Изменения сохранены", page.Markup));

        var request = Assert.IsType<UpdateProfileRequest>(Assert.Single(_api.PatchedRequests));
        Assert.Equal("Анна Х.", request.DisplayName);
        Assert.Null(request.TimeZone);
        Assert.Null(request.DailyGoalXp);
        Assert.Null(request.Level);
    }

    [Fact]
    public void Save_WithoutChanges_DoesNotCallApi()
    {
        _api.GetJsonHandler = _ => Profile();

        var page = Render<Profile>();
        page.WaitForAssertion(() => Assert.Contains("anna@example.com", page.Markup));

        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Изменений нет", page.Markup));
        Assert.Empty(_api.PatchedRequests);
    }

    [Fact]
    public void SignOut_FinishesLogoutBeforeLeavingTheProtectedRoute()
    {
        _api.GetJsonHandler = _ => Profile();

        var page = Render<Profile>();
        page.WaitForAssertion(() => Assert.Contains("anna@example.com", page.Markup));

        var navigation = Services.GetRequiredService<NavigationManager>();
        var logoutFinishedBeforeNavigation = false;
        navigation.LocationChanged += (_, _) =>
            logoutFinishedBeforeNavigation = _authApi.LogoutCompleted;

        page.FindAll("button")
            .Single(button => button.TextContent.Trim() == "Выйти")
            .Click();

        page.WaitForAssertion(() =>
        {
            Assert.Equal(1, _authApi.LogoutCalls);
            Assert.True(logoutFinishedBeforeNavigation);
            Assert.Equal("http://localhost/", CurrentUri);
        });
    }
}
