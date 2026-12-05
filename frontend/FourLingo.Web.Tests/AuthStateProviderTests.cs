using System.Net;
using System.Security.Claims;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Auth;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class AuthStateProviderTests
{
    private static readonly string[] StudentRoles = { "student" };

    private readonly TokenStore _tokens = new();
    private readonly FakeAuthApiClient _authApi = new();
    private readonly FakeApiClient _api = new();

    public AuthStateProviderTests()
    {
        _api.GetJsonHandler = _ => Profile();
    }

    private static UserProfile Profile(string displayName = "Анна")
        => new(
            Guid.NewGuid(),
            "anna@example.com",
            displayName,
            StudentRoles,
            "Europe/Minsk",
            1,
            EmailConfirmed: true,
            DateTimeOffset.UtcNow);

    private static LoginResponse Login(string displayName = "Анна")
        => new(
            "access",
            "Bearer",
            900,
            new AuthUser(Guid.NewGuid(), "anna@example.com", displayName, StudentRoles, true));

    private AuthStateProvider Build() => new(_tokens, _authApi, _api);

    private static async Task<bool> IsAuthenticatedAsync(AuthStateProvider provider)
    {
        var state = await provider.GetAuthenticationStateAsync();
        return state.User.Identity?.IsAuthenticated == true;
    }

    [Fact]
    public async Task Initialize_RefreshSucceeds_AuthenticatesUser()
    {
        _authApi.RefreshHandler = _ => Task.FromResult<RefreshResponse?>(new RefreshResponse("access", "Bearer", 900));

        var provider = Build();
        await provider.InitializeAsync();

        Assert.True(await IsAuthenticatedAsync(provider));
        Assert.Equal("access", _tokens.AccessToken);
        var state = await provider.GetAuthenticationStateAsync();
        Assert.Equal("anna@example.com", state.User.FindFirst(ClaimTypes.Email)?.Value);
    }

    [Fact]
    public async Task Initialize_RefreshReturnsNull_StaysAnonymous()
    {
        _authApi.RefreshHandler = _ => Task.FromResult<RefreshResponse?>(null);

        var provider = Build();
        await provider.InitializeAsync();

        Assert.False(await IsAuthenticatedAsync(provider));
        Assert.Null(_tokens.AccessToken);
    }

    [Fact]
    public async Task Initialize_TransientApiException_KeepsTokenAndStaysAnonymous()
    {
        _tokens.Set("existing");
        _authApi.RefreshHandler = _ => Task.FromException<RefreshResponse?>(
            new ApiException("Сервер недоступен", HttpStatusCode.InternalServerError, new Dictionary<string, string[]>()));

        var provider = Build();
        await provider.InitializeAsync();

        Assert.False(await IsAuthenticatedAsync(provider));
        Assert.Equal("existing", _tokens.AccessToken);
    }

    [Fact]
    public async Task Initialize_NonTransientApiException_ClearsToken()
    {
        _tokens.Set("existing");
        _authApi.RefreshHandler = _ => Task.FromException<RefreshResponse?>(
            new ApiException("Неверный refresh", HttpStatusCode.Unauthorized, new Dictionary<string, string[]>()));

        var provider = Build();
        await provider.InitializeAsync();

        Assert.False(await IsAuthenticatedAsync(provider));
        Assert.Null(_tokens.AccessToken);
    }

    [Fact]
    public async Task Initialize_HttpRequestException_KeepsTokenAndStaysAnonymous()
    {
        _tokens.Set("existing");
        _authApi.RefreshHandler = _ => Task.FromException<RefreshResponse?>(new HttpRequestException("network down"));

        var provider = Build();
        await provider.InitializeAsync();

        Assert.False(await IsAuthenticatedAsync(provider));
        Assert.Equal("existing", _tokens.AccessToken);
    }

    [Fact]
    public async Task Initialize_ProfileFetchUnauthorized_ClearsToken()
    {
        _authApi.RefreshHandler = _ => Task.FromResult<RefreshResponse?>(new RefreshResponse("access", "Bearer", 900));
        _api.GetJsonHandler = _ => throw new ApiException(
            "Профиль недоступен",
            HttpStatusCode.Unauthorized,
            new Dictionary<string, string[]>());

        var provider = Build();
        await provider.InitializeAsync();

        Assert.False(await IsAuthenticatedAsync(provider));
        Assert.Null(_tokens.AccessToken);
    }

    [Fact]
    public async Task Initialize_ProfileFetchTransient_KeepsTokenAndStaysAnonymous()
    {
        _authApi.RefreshHandler = _ => Task.FromResult<RefreshResponse?>(new RefreshResponse("access", "Bearer", 900));
        _api.GetJsonHandler = _ => throw new ApiException(
            "Профиль недоступен",
            HttpStatusCode.InternalServerError,
            new Dictionary<string, string[]>());

        var provider = Build();
        await provider.InitializeAsync();

        Assert.False(await IsAuthenticatedAsync(provider));
        Assert.Equal("access", _tokens.AccessToken);
    }

    [Fact]
    public async Task UpdateDisplayName_WhenAuthenticated_ChangesNameClaim()
    {
        _authApi.LoginHandler = _ => Task.FromResult(Login("Анна"));

        var provider = Build();
        await provider.SignInAsync("anna@example.com", "secret-1");
        provider.UpdateDisplayName("Анна Х.");

        var state = await provider.GetAuthenticationStateAsync();
        Assert.Equal("Анна Х.", state.User.Identity.Name);
        Assert.Equal("anna@example.com", state.User.FindFirst(ClaimTypes.Email)?.Value);
        Assert.Contains(state.User.FindAll(ClaimTypes.Role), c => c.Value == "student");
    }

    [Fact]
    public async Task UpdateDisplayName_WhenAnonymous_DoesNothing()
    {
        var provider = Build();

        provider.UpdateDisplayName("Кто-то");

        var state = await provider.GetAuthenticationStateAsync();
        Assert.False(state.User.Identity!.IsAuthenticated);
    }

    [Fact]
    public async Task TokenClearedAfterSignIn_SwitchesToAnonymous()
    {
        _authApi.LoginHandler = _ => Task.FromResult(Login());

        var provider = Build();
        await provider.SignInAsync("anna@example.com", "secret-1");
        Assert.True(await IsAuthenticatedAsync(provider));

        _tokens.Set(null);

        Assert.False(await IsAuthenticatedAsync(provider));
    }
}