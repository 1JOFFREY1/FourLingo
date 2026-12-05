using System.Net;
using System.Security.Claims;
using Bunit;
using FourLingo.Web.Components;
using FourLingo.Web.Pages;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class AuthorizeStubsAndRateLimitTests : BunitContext
{
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    public AuthorizeStubsAndRateLimitTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData("/chat", typeof(Chat))]
    [InlineData("/review", typeof(Review))]
    public void ProtectedPages_HaveAuthorizeAttribute_AndRedirectAnonymousToLogin(string path, Type pageType)
    {
        Assert.NotNull(Attribute.GetCustomAttribute(pageType, typeof(AuthorizeAttribute)));

        var authStateProvider = new AuthStateProvider(new TokenStore(), new FakeAuthApiClient(), new FakeApiClient());
        Services.AddSingleton(authStateProvider);
        Services.AddSingleton<AuthenticationStateProvider>(authStateProvider);
        Services.AddSingleton<IAuthorizationService>(new DenyAllAuthorizationService());
        Services.AddSingleton<IAuthorizationPolicyProvider, DefaultAuthorizationPolicyProvider>();

        var nav = Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo($"http://localhost{path}");

        var routeData = new RouteData(pageType, new Dictionary<string, object?>());

        Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<AuthorizeRouteView>(view => view
            .Add(v => v.RouteData, routeData)
            .Add(v => v.NotAuthorized, (RenderFragment<AuthenticationState>)(_ => builder =>
            {
                builder.OpenComponent<RedirectToLogin>(0);
                builder.CloseComponent();
            }))));

        Assert.Contains("/login?returnUrl=", nav.Uri);
        Assert.Contains(Uri.EscapeDataString(path), nav.Uri);
    }

    [Fact]
    public void RedirectToLogin_AuthenticatedUserWithoutRole_ShowsForbiddenInsteadOfLogin()
    {
        var authStateProvider = new AuthStateProvider(new TokenStore(), new FakeAuthApiClient(), new FakeApiClient());
        Services.AddSingleton(authStateProvider);

        var nav = Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("http://localhost/admin/courses");

        var student = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Role, "Student")],
            authenticationType: "FourLingo"));

        var page = Render<RedirectToLogin>(parameters => parameters
            .Add(component => component.User, student));

        Assert.Contains("Недостаточно прав", page.Markup);
        Assert.DoesNotContain("/login", nav.Uri);
    }

    [Fact]
    public void ForgotPassword_On429_UsesApiExceptionExtensionsRateLimitMessage()
    {
        var retryAfter = TimeSpan.FromSeconds(42);
        var expectedException = new ApiException(
            "Too many requests",
            HttpStatusCode.TooManyRequests,
            NoErrors,
            retryAfter: retryAfter);

        var fakeAuthApi = new FakeAuthApiClient
        {
            ForgotPasswordHandler = (_, _) => Task.FromException(expectedException)
        };
        Services.AddSingleton<IAuthApiClient>(fakeAuthApi);

        var page = Render<ForgotPassword>();
        page.Find("input[type='email']").Input("student@fourlingo.local");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains(expectedException.ToRateLimitMessage(), page.Markup);
            Assert.DoesNotContain("Слишком много запросов. Попробуйте позже.", page.Markup);
        });
    }

    [Fact]
    public void ConfirmEmail_ResendOn429_UsesApiExceptionExtensionsRateLimitMessage()
    {
        var retryAfter = TimeSpan.FromSeconds(55);
        var expectedException = new ApiException(
            "Too many requests",
            HttpStatusCode.TooManyRequests,
            NoErrors,
            retryAfter: retryAfter);

        var fakeAuthApi = new FakeAuthApiClient
        {
            ResendConfirmationHandler = (_, _) => Task.FromException(expectedException)
        };
        Services.AddSingleton<IAuthApiClient>(fakeAuthApi);

        var page = Render<ConfirmEmail>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("input[type='email']")));

        page.Find("input[type='email']").Input("student@fourlingo.local");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains(expectedException.ToRateLimitMessage(), page.Markup);
            Assert.DoesNotContain("Слишком много запросов. Попробуйте позже.", page.Markup);
        });
    }

    private sealed class DenyAllAuthorizationService : IAuthorizationService
    {
        public Task<AuthorizationResult> AuthorizeAsync(
            ClaimsPrincipal user,
            object? resource,
            IEnumerable<IAuthorizationRequirement> requirements)
            => Task.FromResult(AuthorizationResult.Failed());

        public Task<AuthorizationResult> AuthorizeAsync(
            ClaimsPrincipal user,
            object? resource,
            string policyName)
            => Task.FromResult(AuthorizationResult.Failed());
    }

    private sealed class FakeAuthApiClient : IAuthApiClient
    {
        public Func<ForgotPasswordRequest, CancellationToken, Task>? ForgotPasswordHandler { get; init; }

        public Func<ResendConfirmationRequest, CancellationToken, Task>? ResendConfirmationHandler { get; init; }

        public Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default)
            => ForgotPasswordHandler is not null ? ForgotPasswordHandler(request, cancellationToken) : Task.CompletedTask;

        public Task ResendConfirmationAsync(ResendConfirmationRequest request, CancellationToken cancellationToken = default)
            => ResendConfirmationHandler is not null ? ResendConfirmationHandler(request, cancellationToken) : Task.CompletedTask;

        public Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task<RegisterResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<RefreshResponse?> TryRefreshAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<RefreshResponse?>(null);

        public Task LogoutAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}

