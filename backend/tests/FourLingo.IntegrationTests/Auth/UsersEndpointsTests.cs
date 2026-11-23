using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Application.Auth;
using FourLingo.Application.Users;
using FourLingo.Domain.Users;
using FourLingo.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace FourLingo.IntegrationTests.Auth;

public sealed class UsersEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory = factory;
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task GuestCannotAccessProfile()
    {
        var response = await _client.GetAsync("/api/v1/users/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task StudentCanReadOwnProfile()
    {
        var (email, password) = await RegisterAndConfirmAsync();
        var accessToken = await LoginAsync(email, password);

        var response = await GetProfileAsync(accessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var profile = await response.Content.ReadFromJsonAsync<UserProfileResponse>();
        Assert.NotNull(profile);
        Assert.Equal(email, profile.Email);
        Assert.Equal("Анна", profile.DisplayName);
        Assert.Contains("Student", profile.Roles);
        // Default from AppUser.DailyGoalXp (docs/API_PROGRESS.md §6).
        Assert.Equal(50, profile.DailyGoalXp);
        Assert.Equal(1, profile.Level);
        Assert.True(profile.EmailConfirmed);
    }

    [Fact]
    public async Task PatchProfileUpdatesFields()
    {
        var (email, password) = await RegisterAndConfirmAsync();
        var accessToken = await LoginAsync(email, password);

        var patch = await PatchProfileAsync(
            accessToken,
            new
            {
                displayName = "Анна Х.",
                timeZone = "Europe/Minsk",
                dailyGoalXp = 80,
                level = 3
            });

        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);

        var updated = await patch.Content.ReadFromJsonAsync<UserProfileResponse>();
        Assert.NotNull(updated);
        Assert.Equal("Анна Х.", updated.DisplayName);
        Assert.Equal("Europe/Minsk", updated.TimeZone);
        Assert.Equal(80, updated.DailyGoalXp);
        Assert.Equal(3, updated.Level);

        var profile = await (await GetProfileAsync(accessToken))
            .Content.ReadFromJsonAsync<UserProfileResponse>();
        Assert.NotNull(profile);
        Assert.Equal("Анна Х.", profile.DisplayName);
        Assert.Equal(80, profile.DailyGoalXp);
        Assert.Equal(3, profile.Level);
    }

    [Fact]
    public async Task PatchWithoutFieldsReturnsValidationError()
    {
        var (email, password) = await RegisterAndConfirmAsync();
        var accessToken = await LoginAsync(email, password);

        var response = await PatchProfileAsync(accessToken, new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_error", await GetCodeAsync(response));
    }

    [Fact]
    public async Task PatchWithInvalidDailyGoalReturnsValidationError()
    {
        var (email, password) = await RegisterAndConfirmAsync();
        var accessToken = await LoginAsync(email, password);

        var response = await PatchProfileAsync(accessToken, new { dailyGoalXp = 75 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_error", await GetCodeAsync(response));
    }

    [Fact]
    public async Task PatchWithInvalidTimeZoneReturnsValidationError()
    {
        var (email, password) = await RegisterAndConfirmAsync();
        var accessToken = await LoginAsync(email, password);

        var response = await PatchProfileAsync(
            accessToken,
            new { timeZone = "Mars/Olympus" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_error", await GetCodeAsync(response));
    }

    [Fact]
    public async Task PatchWithInvalidLevelReturnsValidationError()
    {
        var (email, password) = await RegisterAndConfirmAsync();
        var accessToken = await LoginAsync(email, password);

        var response = await PatchProfileAsync(accessToken, new { level = 6 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_error", await GetCodeAsync(response));
    }

    [Fact]
    public async Task AdminCanAccessProfile()
    {
        var email = await CreateAdminAsync();
        var accessToken = await LoginAsync(email, "Passw0rd123");

        var response = await GetProfileAsync(accessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var profile = await response.Content.ReadFromJsonAsync<UserProfileResponse>();
        Assert.NotNull(profile);
        Assert.Contains("Admin", profile.Roles);
    }

    private async Task<(string Email, string Password)> RegisterAndConfirmAsync()
    {
        var email = NewEmail();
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

        return (email, password);
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email, password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(body);

        return body.AccessToken;
    }

    private Task<HttpResponseMessage> GetProfileAsync(string accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/users/me");
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            accessToken);

        return _client.SendAsync(request);
    }

    private Task<HttpResponseMessage> PatchProfileAsync(
        string accessToken,
        object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/users/me")
        {
            Content = JsonContent.Create(body)
        };

        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            accessToken);

        return _client.SendAsync(request);
    }

    private async Task<string> CreateAdminAsync()
    {
        var email = NewEmail();

        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

        var user = new AppUser
        {
            UserName = email,
            Email = email,
            DisplayName = "Админ",
            EmailConfirmed = true,
            LockoutEnabled = true
        };

        var created = await userManager.CreateAsync(user, "Passw0rd123");
        Assert.True(created.Succeeded);

        var role = await userManager.AddToRoleAsync(user, Roles.Admin);
        Assert.True(role.Succeeded);

        return email;
    }

    private static async Task<string?> GetCodeAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        return problem.RootElement.GetProperty("code").GetString();
    }

    private static string NewEmail() => $"student-{Guid.NewGuid():N}@example.com";
}
