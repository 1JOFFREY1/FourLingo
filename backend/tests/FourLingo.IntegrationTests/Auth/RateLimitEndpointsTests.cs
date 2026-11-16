using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Application.Auth;

namespace FourLingo.IntegrationTests.Auth;

public sealed class RateLimitEndpointsTests(RateLimitApiFactory factory)
    : IClassFixture<RateLimitApiFactory>
{
    private readonly RateLimitApiFactory _factory = factory;
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task LoginReturnsTooManyRequestsAfterPermitLimit()
    {
        var email = await RegisterAndConfirmAsync();

        var first = await LoginAsync(email);
        var second = await LoginAsync(email);
        var third = await LoginAsync(email);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);

        Assert.True(third.Headers.TryGetValues("Retry-After", out var values));
        Assert.True(int.Parse(values.Single(), System.Globalization.CultureInfo.InvariantCulture) >= 1);

        using var problem = JsonDocument.Parse(await third.Content.ReadAsStringAsync());
        Assert.Equal(
            "too_many_requests",
            problem.RootElement.GetProperty("code").GetString());
    }

    private async Task<string> RegisterAndConfirmAsync()
    {
        var email = $"student-{Guid.NewGuid():N}@example.com";
        const string password = "Passw0rd123";

        var register = await _client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email, password, displayName = "Анна" });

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

    private Task<HttpResponseMessage> LoginAsync(string email) =>
        _client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email, password = "Passw0rd123" });
}
