using System.Security.Claims;
using FourLingo.Web.Services;
using Microsoft.AspNetCore.Components.Authorization;

namespace FourLingo.Web.Services.Auth;

public sealed class AuthStateProvider : AuthenticationStateProvider
{
    private static readonly AuthenticationState AnonymousState =
        new(new ClaimsPrincipal(new ClaimsIdentity()));

    private readonly TokenStore _tokens;
    private readonly IAuthApiClient _authApi;
    private readonly IApiClient _api;
    private AuthenticationState _state = AnonymousState;

    public AuthStateProvider(TokenStore tokens, IAuthApiClient authApi, IApiClient api)
    {
        _tokens = tokens;
        _authApi = authApi;
        _api = api;
        _tokens.Changed += OnTokenChanged;
    }

    public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(_state);

    /// <summary>Признак выхода: в это время защищённые страницы не должны уводить на /login.</summary>
    public bool IsSigningOut { get; private set; }

    public void BeginSignOut() => IsSigningOut = true;

    public void CompleteSignOut() => IsSigningOut = false;

    /// <summary>Пробует восстановить сессию по refresh-cookie при старте приложения.</summary>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var refreshed = await _authApi.TryRefreshAsync(cancellationToken);
            if (refreshed is null)
            {
                return;
            }

            _tokens.Set(refreshed.AccessToken);
            var profile = await _api.GetJsonAsync<UserProfile>("api/v1/users/me", cancellationToken);
            if (profile is null)
            {
                _tokens.Set(null);
                return;
            }

            Authenticate(profile.Id, profile.Email, profile.DisplayName, profile.Roles);
        }
        catch (ApiException ex) when (ex.IsTransient())
        {
            // Временный сбой сервера при восстановлении сессии — не разлогиниваем:
            // токен остаётся, при следующем обращении повторим refresh.
        }
        catch (ApiException)
        {
            _tokens.Set(null);
        }
        catch (HttpRequestException)
        {
            // API недоступен — работаем как гость, страницы покажут свои ошибки
        }
        catch (OperationCanceledException)
        {
        }
    }

    public async Task SignInAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var response = await _authApi.LoginAsync(new LoginRequest(email, password), cancellationToken);
        _tokens.Set(response.AccessToken);
        Authenticate(response.User.Id, response.User.Email, response.User.DisplayName, response.User.Roles);
    }

    public async Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _authApi.LogoutAsync(cancellationToken);
        }
        catch (ApiException)
        {
        }
        catch (HttpRequestException)
        {
        }
        finally
        {
            _tokens.Set(null);
        }
    }

    /// <summary>Обновляет имя в текущей сессии без повторного входа.</summary>
    public void UpdateDisplayName(string displayName)
    {
        if (_state.User.Identity is not ClaimsIdentity { IsAuthenticated: true } identity)
        {
            return;
        }

        var claims = identity.Claims
            .Where(claim => claim.Type != ClaimTypes.Name)
            .Append(new Claim(ClaimTypes.Name, displayName));

        _state = new AuthenticationState(new ClaimsPrincipal(
            new ClaimsIdentity(claims, authenticationType: "FourLingo")));
        NotifyAuthenticationStateChanged(Task.FromResult(_state));
    }

    private void OnTokenChanged()
    {
        if (_tokens.AccessToken is null && _state.User.Identity?.IsAuthenticated == true)
        {
            SetAnonymous();
        }
    }

    private void Authenticate(Guid id, string email, string displayName, IReadOnlyList<string> roles)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, id.ToString()),
            new(ClaimTypes.Name, displayName),
            new(ClaimTypes.Email, email)
        };

        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var identity = new ClaimsIdentity(claims, authenticationType: "FourLingo");
        _state = new AuthenticationState(new ClaimsPrincipal(identity));
        NotifyAuthenticationStateChanged(Task.FromResult(_state));
    }

    private void SetAnonymous()
    {
        _state = AnonymousState;
        NotifyAuthenticationStateChanged(Task.FromResult(_state));
    }
}
