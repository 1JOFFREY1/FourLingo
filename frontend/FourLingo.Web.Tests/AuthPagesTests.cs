using System.Net;
using Bunit;
using FourLingo.Web.Pages;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Auth;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class AuthPagesTests : BunitContext
{
    private static readonly string[] StudentRoles = { "student" };

    private static readonly IReadOnlyDictionary<string, string[]> PasswordValidationErrors =
        new Dictionary<string, string[]>
        {
            ["password"] = new[] { "Пароль слишком простой." }
        };

    private readonly FakeAuthApiClient _authApi = new();

    public AuthPagesTests()
    {
        Services.AddSingleton<IAuthApiClient>(_authApi);
        Services.AddSingleton<IApiClient>(new FakeApiClient());
        Services.AddSingleton<TokenStore>();
        Services.AddSingleton<AuthStateProvider>();
    }

    private static ApiException Problem(
        HttpStatusCode statusCode,
        string? code = null,
        TimeSpan? retryAfter = null,
        IReadOnlyDictionary<string, string[]>? errors = null)
        => new("Тестовая ошибка API", statusCode, errors ?? new Dictionary<string, string[]>(), code, retryAfter);

    private static LoginResponse SuccessfulLogin()
        => new(
            "access-token",
            "Bearer",
            900,
            new AuthUser(Guid.NewGuid(), "anna@example.com", "Анна", StudentRoles, true));

    private static void FillLogin(IRenderedComponent<Login> page, string email, string password)
    {
        var inputs = page.FindAll("input");
        inputs[0].Input(email);
        inputs[1].Input(password);
    }

    private static void FillRegistration(
        IRenderedComponent<Register> page,
        string email,
        string displayName,
        string password,
        string passwordConfirmation)
    {
        var inputs = page.FindAll("input");
        inputs[0].Input(email);
        inputs[1].Input(displayName);
        inputs[2].Input(password);
        inputs[3].Input(passwordConfirmation);
    }

    private string CurrentUri => Services.GetRequiredService<NavigationManager>().Uri;

    private void Navigate(string relativeUri)
        => Services.GetRequiredService<NavigationManager>().NavigateTo(relativeUri);

    [Fact]
    public void Login_InvalidEmail_ShowsFieldErrorWithoutCallingApi()
    {
        var page = Render<Login>();
        FillLogin(page, "not-an-email", "secret-1");

        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Некорректный email.", page.Markup);
            Assert.Equal(0, _authApi.LoginCalls);
        });
    }

    [Fact]
    public void Login_Unauthorized_ShowsCredentialsAlert()
    {
        _authApi.LoginHandler = _ => Task.FromException<LoginResponse>(Problem(HttpStatusCode.Unauthorized));

        var page = Render<Login>();
        FillLogin(page, "anna@example.com", "secret-1");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
            Assert.Contains("Неверный email или пароль.", page.Find(".fl-alert").TextContent));
    }

    [Fact]
    public void Login_EmailNotConfirmed_OffersResendAndUsesApiCodeNotStatus()
    {
        _authApi.LoginHandler = _ => Task.FromException<LoginResponse>(
            Problem(HttpStatusCode.Forbidden, code: "email_not_confirmed"));

        var page = Render<Login>();
        FillLogin(page, "anna@example.com", "secret-1");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Email не подтверждён. Проверьте почту.", page.Find(".fl-alert").TextContent);
            Assert.Contains("Отправить письмо ещё раз", page.Markup);
        });
    }

    [Fact]
    public void Login_ForbiddenWithoutCode_DoesNotOfferResend()
    {
        _authApi.LoginHandler = _ => Task.FromException<LoginResponse>(
            Problem(HttpStatusCode.Forbidden, code: "account_blocked"));

        var page = Render<Login>();
        FillLogin(page, "anna@example.com", "secret-1");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.DoesNotContain("Email не подтверждён", page.Find(".fl-alert").TextContent);
            Assert.DoesNotContain("Отправить письмо ещё раз", page.Markup);
        });
    }

    [Fact]
    public void Login_RateLimited_ShowsRetryAfterSeconds()
    {
        _authApi.LoginHandler = _ => Task.FromException<LoginResponse>(
            Problem(HttpStatusCode.TooManyRequests, retryAfter: TimeSpan.FromSeconds(30)));

        var page = Render<Login>();
        FillLogin(page, "anna@example.com", "secret-1");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
            Assert.Contains(
                "Слишком много запросов. Повторите через 30 с.",
                page.Find(".fl-alert").TextContent));
    }

    [Fact]
    public void Login_ValidationProblem_ShowsFieldErrorWithoutDuplicateAlert()
    {
        _authApi.LoginHandler = _ => Task.FromException<LoginResponse>(
            Problem(HttpStatusCode.BadRequest, errors: PasswordValidationErrors));

        var page = Render<Login>();
        FillLogin(page, "anna@example.com", "secret-1");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Пароль слишком простой.", page.Markup);
            Assert.Empty(page.FindAll(".fl-alert"));
        });
    }

    [Fact]
    public void Login_Success_NavigatesToReturnUrl()
    {
        _authApi.LoginHandler = _ => Task.FromResult(SuccessfulLogin());

        Navigate($"/login?ReturnUrl={Uri.EscapeDataString("/profile")}");
        var page = Render<Login>();
        FillLogin(page, "anna@example.com", "secret-1");
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.EndsWith("/profile", CurrentUri));
    }

    [Fact]
    public void Register_MismatchedPasswords_ShowsConfirmationErrorWithoutCallingApi()
    {
        var page = Render<Register>();
        FillRegistration(page, "anna@example.com", "Анна", "secret-1", "secret-2");

        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Пароли не совпадают.", page.Markup);
            Assert.Equal(0, _authApi.RegisterCalls);
        });
    }

    [Fact]
    public void Register_Conflict_ShowsDuplicateEmailAlert()
    {
        _authApi.RegisterHandler = _ => Task.FromException<RegisterResponse>(Problem(HttpStatusCode.Conflict));

        var page = Render<Register>();
        FillRegistration(page, "anna@example.com", "Анна", "secret-1", "secret-1");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
            Assert.Contains("Пользователь с таким email уже существует.", page.Find(".fl-alert").TextContent));
    }

    [Fact]
    public void Register_Success_ShowsConfirmationHint()
    {
        _authApi.RegisterHandler = _ => Task.FromResult(
            new RegisterResponse(Guid.NewGuid(), "anna@example.com", RequiresEmailConfirmation: true));

        var page = Render<Register>();
        FillRegistration(page, "anna@example.com", "Анна", "secret-1", "secret-1");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Аккаунт создан", page.Markup);
            Assert.Contains("anna@example.com", page.Markup);
        });
    }

    [Fact]
    public void ConfirmEmail_InvalidToken_ShowsErrorAndResendForm()
    {
        _authApi.ConfirmEmailHandler = _ => Task.FromException(
            Problem(HttpStatusCode.BadRequest, code: "invalid_token"));

        Navigate($"/confirm-email?UserId={Guid.NewGuid()}&Token=stale-token");
        var page = Render<ConfirmEmail>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Ссылка недействительна. Запросите новое письмо.", page.Markup);
            Assert.Contains("Отправить письмо ещё раз", page.Markup);
        });
    }

    [Fact]
    public void ConfirmEmail_Success_RemovesTokenFromUrl()
    {
        _authApi.ConfirmEmailHandler = _ => Task.CompletedTask;

        Navigate($"/confirm-email?UserId={Guid.NewGuid()}&Token=valid-token");
        var page = Render<ConfirmEmail>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Email подтверждён", page.Markup);
            Assert.Equal("http://localhost/confirm-email", CurrentUri);
        });
    }

    [Fact]
    public void ResetPassword_Success_RemovesTokenFromUrl()
    {
        _authApi.ResetPasswordHandler = _ => Task.CompletedTask;

        Navigate("/reset-password?Email=anna%40example.com&Token=valid-token");
        var page = Render<ResetPassword>();

        var inputs = page.FindAll("input");
        inputs[0].Input("secret-1");
        inputs[1].Input("secret-1");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Пароль изменён", page.Markup);
            Assert.Equal("http://localhost/reset-password", CurrentUri);
        });
    }

    [Fact]
    public void RateLimitMessage_RoundsRetryAfterUpToWholeSeconds()
    {
        var exception = Problem(HttpStatusCode.TooManyRequests, retryAfter: TimeSpan.FromSeconds(12.2));

        Assert.Equal("Слишком много запросов. Повторите через 13 с.", exception.ToRateLimitMessage());
    }
}
