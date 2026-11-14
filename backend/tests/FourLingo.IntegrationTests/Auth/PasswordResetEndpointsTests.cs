using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Application.Auth;

namespace FourLingo.IntegrationTests.Auth;

public sealed class PasswordResetEndpointsTests(ApiFactory factory)
    : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory = factory;
    private readonly HttpClient _client = factory.CreateClient();
    private readonly HttpClient _rawClient = factory.CreateClient(
        new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            HandleCookies = false
        });

    [Fact]
    public async Task ForgotPasswordSendsLinkAndResetRevokesOldSessions()
    {
        var email = await RegisterAndConfirmAsync();
        var login = await LoginAsync(email, "Passw0rd123");
        var oldRefreshToken = ExtractRefreshToken(login);

        var forgot = await _client.PostAsJsonAsync(
            "/api/v1/auth/forgot-password",
            new { email });

        Assert.Equal(HttpStatusCode.Accepted, forgot.StatusCode);

        var message = _factory.EmailSender.ResetSent
            .Single(item => item.Email == email);
        Assert.StartsWith("http://localhost:5251/reset-password", message.Link);
        Assert.Contains("/reset-password", message.Link);

        var reset = await _client.PostAsJsonAsync(
            "/api/v1/auth/reset-password",
            new
            {
                email,
                token = message.Token,
                newPassword = "NewPassw0rd"
            });

        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);

        var oldRefresh = await RefreshWithCookieAsync(
            _rawClient,
            oldRefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, oldRefresh.StatusCode);
        Assert.Equal("invalid_refresh_token", await GetCodeAsync(oldRefresh));

        var oldPassword = await LoginAsync(email, "Passw0rd123");
        Assert.Equal(HttpStatusCode.Unauthorized, oldPassword.StatusCode);

        var newPassword = await LoginAsync(email, "NewPassw0rd");
        Assert.Equal(HttpStatusCode.OK, newPassword.StatusCode);
    }

    [Fact]
    public async Task ForgotPasswordForUnknownEmailReturnsAccepted()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v1/auth/forgot-password",
            new { email = NewEmail() });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    [Fact]
    public async Task ResetPasswordWithWeakPasswordReturnsWeakPassword()
    {
        var email = await RegisterAndConfirmAsync();
        await _client.PostAsJsonAsync(
            "/api/v1/auth/forgot-password",
            new { email });

        var message = _factory.EmailSender.ResetSent
            .Single(item => item.Email == email);

        var response = await _client.PostAsJsonAsync(
            "/api/v1/auth/reset-password",
            new
            {
                email,
                token = message.Token,
                newPassword = "12345678"
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("weak_password", await GetCodeAsync(response));
    }

    [Fact]
    public async Task ResetPasswordWithInvalidTokenReturnsInvalidToken()
    {
        var email = await RegisterAndConfirmAsync();

        var response = await _client.PostAsJsonAsync(
            "/api/v1/auth/reset-password",
            new
            {
                email,
                token = "invalid-token",
                newPassword = "NewPassw0rd"
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_token", await GetCodeAsync(response));
    }

    [Fact]
    public async Task ResetPasswordWithExpiredTokenReturnsExpiredToken()
    {
        var email = await RegisterAndConfirmAsync();
        var expiredToken = PasswordResetToken.Wrap(
            "identity-token",
            DateTimeOffset.UtcNow.AddMinutes(-1));

        var response = await _client.PostAsJsonAsync(
            "/api/v1/auth/reset-password",
            new
            {
                email,
                token = expiredToken,
                newPassword = "NewPassw0rd"
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("expired_token", await GetCodeAsync(response));
    }

    private async Task<string> RegisterAndConfirmAsync()
    {
        var email = NewEmail();
        const string password = "Passw0rd123";

        var register = await _client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email, password, displayName = "Анна" });

        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var body = await register.Content.ReadFromJsonAsync<RegisterResponse>();
        Assert.NotNull(body);

        var message = _factory.EmailSender.Sent
            .Single(item => item.UserId == body.UserId);
        var confirm = await _client.PostAsJsonAsync(
            "/api/v1/auth/confirm-email",
            new { userId = message.UserId, token = message.Token });

        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);

        return email;
    }

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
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

    private static string ExtractRefreshToken(HttpResponseMessage response)
    {
        var cookie = response.Headers
            .GetValues("Set-Cookie")
            .Single(value => value.StartsWith(
                "refresh_token=",
                StringComparison.OrdinalIgnoreCase));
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
