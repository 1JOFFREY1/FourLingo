using System.Net;
using AngleSharp.Dom;
using Bunit;
using FourLingo.Web.Pages;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Auth;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class ForgotPasswordTests : BunitContext
{
    private readonly FakeAuthApiClient _authApi = new();

    public ForgotPasswordTests()
    {
        Services.AddSingleton<IAuthApiClient>(_authApi);
        Services.AddSingleton<IApiClient>(new FakeApiClient());
        Services.AddSingleton<TokenStore>();
        Services.AddSingleton<AuthStateProvider>();
    }

    private static ApiException Problem(HttpStatusCode statusCode)
        => new("Тестовая ошибка API", statusCode, new Dictionary<string, string[]>());

    private static IElement EmailInput<T>(IRenderedComponent<T> page)
        where T : IComponent
    {
        var label = page.FindAll("label")
            .First(candidate => candidate.TextContent.TrimStart().StartsWith("Email", StringComparison.Ordinal));
        return page.Find($"#{label.GetAttribute("for")}");
    }

    [Fact]
    public void Submit_ValidEmail_ShowsConfirmationAndCallsApiOnce()
    {
        _authApi.ForgotPasswordHandler = _ => Task.CompletedTask;

        var page = Render<ForgotPassword>();
        EmailInput(page).Input("anna@example.com");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Проверьте почту", page.Markup);
            Assert.Equal(1, _authApi.ForgotPasswordCalls);
        });
    }

    [Fact]
    public void Submit_InvalidEmail_ShowsFieldErrorWithoutCallingApi()
    {
        var page = Render<ForgotPassword>();
        EmailInput(page).Input("not-an-email");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Некорректный email.", page.Markup);
            Assert.Equal(0, _authApi.ForgotPasswordCalls);
        });
    }

    [Fact]
    public void Submit_RateLimited_ShowsRetryLaterMessage()
    {
        _authApi.ForgotPasswordHandler = _ => Task.FromException(Problem(HttpStatusCode.TooManyRequests));

        var page = Render<ForgotPassword>();
        EmailInput(page).Input("anna@example.com");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
            Assert.Contains("Слишком много запросов. Попробуйте позже.", page.Find(".fl-alert").TextContent));
    }

    [Fact]
    public void Submit_HttpRequestException_ShowsServerUnavailable()
    {
        _authApi.ForgotPasswordHandler = _ => Task.FromException(new HttpRequestException("network down"));

        var page = Render<ForgotPassword>();
        EmailInput(page).Input("anna@example.com");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
            Assert.Contains("Не удалось связаться с сервером", page.Find(".fl-alert").TextContent));
    }
}