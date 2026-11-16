using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Application.Auth;

namespace FourLingo.IntegrationTests.Auth;

public sealed class AuthEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();
    private readonly ApiFactory _factory = factory;

    [Fact]
    public async Task RegisterWithValidPayloadReturnsCreatedAndSendsConfirmation()
    {
        var email = NewEmail();

        var response = await _client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email, password = "Passw0rd123", displayName = "Анна" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<RegisterResponse>();
        Assert.NotNull(body);
        Assert.Equal(email, body.Email);
        Assert.True(body.RequiresEmailConfirmation);
        Assert.Contains(
            _factory.EmailSender.Sent,
            message => message.Email == email && message.UserId == body.UserId);
    }

    [Fact]
    public async Task RegisterSendsConfirmationLinkOnConfiguredFrontendBaseUrl()
    {
        var email = NewEmail();

        var response = await _client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email, password = "Passw0rd123", displayName = "Анна" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<RegisterResponse>();
        Assert.NotNull(body);

        var message = _factory.EmailSender.Sent.Single(item => item.UserId == body.UserId);
        Assert.StartsWith("http://localhost:5251/confirm-email", message.Link);
        Assert.Contains("/confirm-email", message.Link);
    }

    [Fact]
    public async Task RegisterWithInvalidEmailReturnsValidationProblem()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email = "not-an-email", password = "Passw0rd123", displayName = "Анна" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("validation_error", problem.RootElement.GetProperty("code").GetString());
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("Email", out _));
    }

    [Fact]
    public async Task RegisterWithDuplicateEmailReturnsConflict()
    {
        var email = NewEmail();

        var first = await _client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email, password = "Passw0rd123", displayName = "Анна" });
        var second = await _client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email, password = "Passw0rd123", displayName = "Анна" });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);

        using var problem = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        Assert.Equal("email_taken", problem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task ConfirmEmailWithInvalidTokenReturnsInvalidToken()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v1/auth/confirm-email",
            new { userId = Guid.NewGuid(), token = "invalid-token" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("invalid_token", problem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task ConfirmEmailWithTokenFromEmailReturnsNoContent()
    {
        var email = NewEmail();
        var register = await _client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email, password = "Passw0rd123", displayName = "Анна" });
        var body = await register.Content.ReadFromJsonAsync<RegisterResponse>();
        Assert.NotNull(body);

        var message = _factory.EmailSender.Sent.Single(item => item.UserId == body.UserId);
        var response = await _client.PostAsJsonAsync(
            "/api/v1/auth/confirm-email",
            new { userId = message.UserId, token = message.Token });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task ResendConfirmationForUnknownEmailReturnsAccepted()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v1/auth/resend-confirmation",
            new { email = NewEmail() });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    [Fact]
    public async Task AuthEndpointsAreOnlyAvailableUnderApiV1()
    {
        var response = await _client.PostAsJsonAsync(
            "/auth/register",
            new { email = NewEmail(), password = "Passw0rd123", displayName = "Анна" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static string NewEmail() => $"student-{Guid.NewGuid():N}@example.com";
}
