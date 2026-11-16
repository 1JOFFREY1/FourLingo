using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Application.Auth;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FourLingo.IntegrationTests.Auth;

public sealed class LoginEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory = factory;
    private readonly HttpClient _client = factory.CreateClient();
    private readonly HttpClient _rawClient = factory.CreateClient(
        new WebApplicationFactoryClientOptions { HandleCookies = false });

    [Fact]
    public async Task LoginWithConfirmedEmailReturnsAccessTokenAndRefreshCookie()
    {
        var email = await RegisterAndConfirmAsync();

        var response = await LoginAsync(email);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(body);
        Assert.False(string.IsNullOrWhiteSpace(body.AccessToken));
        Assert.Equal("Bearer", body.TokenType);
        Assert.Equal(900, body.ExpiresIn);
        Assert.Equal(email, body.User.Email);
        Assert.Contains("Student", body.User.Roles);

        var cookie = GetRefreshCookieHeader(response);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/v1/auth", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(body.AccessToken);
        Assert.Equal(email, jwt.Claims.Single(claim => claim.Type == "email").Value);
        Assert.Contains(jwt.Claims, claim => claim.Type == "role" && claim.Value == "Student");
    }

    [Fact]
    public async Task LoginWithUnconfirmedEmailReturnsForbidden()
    {
        var email = NewEmail();
        var register = await _client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email, password = "Passw0rd123", displayName = "Анна" });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var response = await LoginAsync(email);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("email_not_confirmed", await GetCodeAsync(response));
    }

    [Fact]
    public async Task LoginWithWrongPasswordReturnsUnauthorized()
    {
        var email = await RegisterAndConfirmAsync();

        var response = await LoginAsync(email, "WrongPassw0rd");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("invalid_credentials", await GetCodeAsync(response));
    }

    [Fact]
    public async Task RefreshRotatesRefreshToken()
    {
        var email = await RegisterAndConfirmAsync();
        var login = await LoginAsync(email);
        var firstRefreshToken = ExtractRefreshToken(login);

        var response = await _client.PostAsync("/api/v1/auth/refresh", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<RefreshResponse>();
        Assert.NotNull(body);
        Assert.False(string.IsNullOrWhiteSpace(body.AccessToken));

        var secondRefreshToken = ExtractRefreshToken(response);
        Assert.NotEqual(firstRefreshToken, secondRefreshToken);
    }

    [Fact]
    public async Task ReusingRefreshTokenRevokesWholeChain()
    {
        var email = await RegisterAndConfirmAsync();
        var login = await LoginAsync(email);
        var firstRefreshToken = ExtractRefreshToken(login);

        var refresh = await _client.PostAsync("/api/v1/auth/refresh", null);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var secondRefreshToken = ExtractRefreshToken(refresh);

        var reuse = await RefreshWithCookieAsync(_rawClient, firstRefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        Assert.Equal("refresh_token_reused", await GetCodeAsync(reuse));

        var afterReuse = await RefreshWithCookieAsync(_rawClient, secondRefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);
        Assert.Equal("invalid_refresh_token", await GetCodeAsync(afterReuse));
    }

    [Fact]
    public async Task LogoutRevokesRefreshToken()
    {
        var email = await RegisterAndConfirmAsync();
        var login = await LoginAsync(email);
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        var refreshToken = ExtractRefreshToken(login);
        Assert.NotNull(body);

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            body.AccessToken);

        var logout = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        var clearedCookie = logout.Headers
            .GetValues("Set-Cookie")
            .Single(value => value.StartsWith(
                "refresh_token=",
                StringComparison.OrdinalIgnoreCase));
        Assert.StartsWith("refresh_token=;", clearedCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("expires=Thu, 01 Jan 1970", clearedCookie, StringComparison.OrdinalIgnoreCase);

        var refresh = await RefreshWithCookieAsync(_rawClient, refreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        Assert.Equal("invalid_refresh_token", await GetCodeAsync(refresh));
    }

    [Fact]
    public async Task FiveFailedLoginsLockAccount()
    {
        var email = await RegisterAndConfirmAsync();

        for (var attempt = 0; attempt < 4; attempt++)
        {
            var failed = await LoginAsync(email, "WrongPassw0rd");
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        var locked = await LoginAsync(email, "WrongPassw0rd");
        Assert.Equal(HttpStatusCode.Locked, locked.StatusCode);
        Assert.Equal("account_locked", await GetCodeAsync(locked));

        var correctPassword = await LoginAsync(email);
        Assert.Equal(HttpStatusCode.Locked, correctPassword.StatusCode);
    }

    [Fact]
    public async Task LogoutWithoutAccessTokenReturnsUnauthorized()
    {
        var response = await _client.PostAsync("/api/v1/auth/logout", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<string> RegisterAndConfirmAsync()
    {
        var email = NewEmail();
        var register = await _client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email, password = "Passw0rd123", displayName = "Анна" });

        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var body = await register.Content.ReadFromJsonAsync<RegisterResponse>();
        Assert.NotNull(body);

        var message = _factory.EmailSender.Sent.Single(item => item.UserId == body.UserId);
        var confirm = await _client.PostAsJsonAsync(
            "/api/v1/auth/confirm-email",
            new { userId = message.UserId, token = message.Token });

        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);

        return email;
    }

    private Task<HttpResponseMessage> LoginAsync(
        string email,
        string password = "Passw0rd123") =>
        _client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email, password });

    private static Task<HttpResponseMessage> RefreshWithCookieAsync(
        HttpClient client,
        string refreshToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        request.Headers.Add("Cookie", $"refresh_token={refreshToken}");

        return client.SendAsync(request);
    }

    private static string GetRefreshCookieHeader(HttpResponseMessage response)
    {
        var values = response.Headers.TryGetValues("Set-Cookie", out var setCookies)
            ? setCookies
            : [];

        return values.Single(value =>
            value.StartsWith("refresh_token=", StringComparison.OrdinalIgnoreCase));
    }

    private static string ExtractRefreshToken(HttpResponseMessage response)
    {
        var cookie = GetRefreshCookieHeader(response);
        var value = cookie["refresh_token=".Length..];
        var separator = value.IndexOf(';');

        return separator < 0 ? value : value[..separator];
    }

    private static async Task<string?> GetCodeAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        return problem.RootElement.GetProperty("code").GetString();
    }

    private static string NewEmail() => $"student-{Guid.NewGuid():N}@example.com";
}
