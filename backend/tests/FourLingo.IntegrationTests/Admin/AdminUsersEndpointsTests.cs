using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Application.Admin;
using FourLingo.Application.Auth;
using FourLingo.Domain.Users;
using FourLingo.Infrastructure.Identity;
using FourLingo.IntegrationTests.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace FourLingo.IntegrationTests.Admin;

public sealed class AdminUsersEndpointsTests
{
    private const string Password = "Passw0rd123";

    private static readonly DateTimeOffset BaseTime =
        new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private static readonly string[] AdminUserFields =
    [
        "createdAtUtc",
        "displayName",
        "email",
        "id",
        "level",
        "role",
        "timeZoneId"
    ];

    private static readonly string[] IdentityFields =
    [
        "passwordHash",
        "securityStamp",
        "concurrencyStamp",
        "refreshToken",
        "normalizedEmail",
        "normalizedUserName"
    ];

    [Fact]
    public async Task GuestGetsUnauthorizedOnEveryEndpoint()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var userId = Guid.NewGuid();

        var list = await client.GetAsync("/api/v1/admin/users");
        var detail = await client.GetAsync($"/api/v1/admin/users/{userId}");
        var patch = await client.PatchAsJsonAsync(
            $"/api/v1/admin/users/{userId}/role",
            new { role = "Admin" });

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, detail.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, patch.StatusCode);
    }

    [Fact]
    public async Task StudentGetsForbiddenProblemDetailsOnEveryEndpoint()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var (studentId, _, accessToken) = await RegisterStudentAsync(factory, client);

        var list = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/admin/users",
            accessToken);
        var detail = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/admin/users/{studentId}",
            accessToken);
        var patch = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/admin/users/{studentId}/role",
            accessToken,
            new { role = "Admin" });

        foreach (var response in new[] { list, detail, patch })
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal(
                "application/problem+json",
                response.Content.Headers.ContentType?.MediaType);
            Assert.Equal(AdminErrorCodes.Forbidden, await ReadErrorCodeAsync(response));
        }
    }

    [Fact]
    public async Task ListReturnsUsersInContractOrderWithPaging()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var admin = await CreateUserAsync(
            factory,
            Roles.Admin,
            BaseTime,
            "Админ");
        var newest = await CreateUserAsync(
            factory,
            Roles.Student,
            BaseTime.AddMinutes(2),
            "Новый",
            "Europe/Moscow",
            3);
        var middle = await CreateUserAsync(
            factory,
            Roles.Student,
            BaseTime.AddMinutes(1));
        var oldest = await CreateUserAsync(factory, Roles.Student, BaseTime);

        var accessToken = await LoginAsync(client, admin.Email);

        var first = await GetPageAsync(client, accessToken, "page=1&pageSize=2");

        Assert.Equal(1, first.Page);
        Assert.Equal(2, first.PageSize);
        Assert.Equal(4, first.TotalCount);
        Assert.Equal(
            new[] { newest.Id, middle.Id },
            first.Items.Select(item => item.Id));

        var newestItem = first.Items[0];
        Assert.Equal(newest.Email, newestItem.Email);
        Assert.Equal("Новый", newestItem.DisplayName);
        Assert.Equal(3, newestItem.Level);
        Assert.Equal(Roles.Student, newestItem.Role);
        Assert.Equal(BaseTime.AddMinutes(2), newestItem.CreatedAtUtc);
        Assert.Equal("Europe/Moscow", newestItem.TimeZoneId);

        // Equal createdAtUtc falls back to id ascending (§1.1).
        var second = await GetPageAsync(client, accessToken, "page=2&pageSize=2");

        var tiedIds = new[] { admin.Id, oldest.Id }.OrderBy(id => id).ToArray();
        Assert.Equal(
            tiedIds,
            second.Items.Select(item => item.Id));
        Assert.Equal(
            Roles.Admin,
            second.Items.Single(item => item.Id == admin.Id).Role);
        Assert.Equal(
            Roles.Student,
            second.Items.Single(item => item.Id == oldest.Id).Role);

        var beyondLast = await GetPageAsync(
            client,
            accessToken,
            "page=3&pageSize=2");

        Assert.Empty(beyondLast.Items);
        Assert.Equal(3, beyondLast.Page);
        Assert.Equal(4, beyondLast.TotalCount);
    }

    [Fact]
    public async Task PageBeyondLastReturnsEmptyItemsAndRealTotalCount()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var admin = await CreateUserAsync(factory, Roles.Admin, BaseTime);
        await CreateUserAsync(factory, Roles.Student, BaseTime.AddMinutes(1));

        var accessToken = await LoginAsync(client, admin.Email);
        var page = await GetPageAsync(client, accessToken, "page=99&pageSize=20");

        Assert.Empty(page.Items);
        Assert.Equal(99, page.Page);
        Assert.Equal(20, page.PageSize);
        Assert.Equal(2, page.TotalCount);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("page=-1")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    public async Task InvalidPaginationReturnsValidationError(string query)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var admin = await CreateUserAsync(factory, Roles.Admin, BaseTime);
        var accessToken = await LoginAsync(client, admin.Email);

        var response = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/admin/users?{query}",
            accessToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "validation_error",
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task DetailReturnsExactlyTheContractFields()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var admin = await CreateUserAsync(factory, Roles.Admin, BaseTime);
        var user = await CreateUserAsync(
            factory,
            Roles.Student,
            BaseTime.AddMinutes(5),
            level: 4);

        var accessToken = await LoginAsync(client, admin.Email);
        var response = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/admin/users/{user.Id}",
            accessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var raw = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(raw);
        var fields = document.RootElement
            .EnumerateObject()
            .Select(property => property.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            AdminUserFields,
            fields);
        Assert.Equal(
            JsonValueKind.Null,
            document.RootElement.GetProperty("displayName").ValueKind);
        Assert.Equal(
            JsonValueKind.Null,
            document.RootElement.GetProperty("timeZoneId").ValueKind);
        Assert.Equal(4, document.RootElement.GetProperty("level").GetInt32());
        Assert.Equal(
            Roles.Student,
            document.RootElement.GetProperty("role").GetString());
    }

    [Fact]
    public async Task ListAndDetailNeverExposeIdentityInternals()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var admin = await CreateUserAsync(factory, Roles.Admin, BaseTime);
        await CreateUserAsync(factory, Roles.Student, BaseTime.AddMinutes(1));

        var accessToken = await LoginAsync(client, admin.Email);
        var list = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/admin/users",
            accessToken);
        var detail = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/admin/users/{admin.Id}",
            accessToken);

        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);

        foreach (var response in new[] { list, detail })
        {
            var raw = await response.Content.ReadAsStringAsync();

            foreach (var field in IdentityFields)
            {
                Assert.DoesNotContain(
                    field,
                    raw,
                    StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public async Task UnknownUserReturnsUserNotFound()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var admin = await CreateUserAsync(factory, Roles.Admin, BaseTime);
        var accessToken = await LoginAsync(client, admin.Email);
        var unknownId = Guid.NewGuid();

        var detail = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/admin/users/{unknownId}",
            accessToken);
        var patch = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/admin/users/{unknownId}/role",
            accessToken,
            new { role = "Admin" });

        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
        Assert.Equal(
            AdminErrorCodes.UserNotFound,
            await ReadErrorCodeAsync(detail));
        Assert.Equal(HttpStatusCode.NotFound, patch.StatusCode);
        Assert.Equal(
            AdminErrorCodes.UserNotFound,
            await ReadErrorCodeAsync(patch));
    }

    [Fact]
    public async Task PromotingStudentTakesEffectOnTheNextLogin()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var admin = await CreateUserAsync(factory, Roles.Admin, BaseTime);
        var (studentId, studentEmail, studentToken) =
            await RegisterStudentAsync(factory, client);
        var adminToken = await LoginAsync(client, admin.Email);

        var before = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/admin/users",
            studentToken);
        Assert.Equal(HttpStatusCode.Forbidden, before.StatusCode);

        var response = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/admin/users/{studentId}/role",
            adminToken,
            new { role = "Admin" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updated = await ReadAsync<AdminUser>(response);
        Assert.Equal(studentId, updated.Id);
        Assert.Equal(studentEmail, updated.Email);
        Assert.Equal(Roles.Admin, updated.Role);
        Assert.Equal(
            new[] { Roles.Admin },
            await GetRolesAsync(factory, studentId));

        // §8.3: the already issued token keeps the old claim until it expires.
        var withOldToken = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/admin/users",
            studentToken);
        Assert.Equal(HttpStatusCode.Forbidden, withOldToken.StatusCode);

        var newToken = await LoginAsync(client, studentEmail);
        var withNewToken = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/admin/users",
            newToken);
        Assert.Equal(HttpStatusCode.OK, withNewToken.StatusCode);
    }

    [Fact]
    public async Task DemotingAdminToStudentTakesEffectOnTheNextLogin()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var keeper = await CreateUserAsync(factory, Roles.Admin, BaseTime);
        var target = await CreateUserAsync(
            factory,
            Roles.Admin,
            BaseTime.AddMinutes(1));
        var keeperToken = await LoginAsync(client, keeper.Email);
        var targetToken = await LoginAsync(client, target.Email);

        var response = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/admin/users/{target.Id}/role",
            keeperToken,
            new { role = "Student" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updated = await ReadAsync<AdminUser>(response);
        Assert.Equal(Roles.Student, updated.Role);
        Assert.Equal(
            new[] { Roles.Student },
            await GetRolesAsync(factory, target.Id));

        var newToken = await LoginAsync(client, target.Email);
        var withNewToken = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/admin/users",
            newToken);
        Assert.Equal(HttpStatusCode.Forbidden, withNewToken.StatusCode);

        var withOldToken = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/admin/users",
            targetToken);
        Assert.Equal(HttpStatusCode.OK, withOldToken.StatusCode);
    }

    [Fact]
    public async Task RepeatingTheSameRoleIsIdempotent()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var admin = await CreateUserAsync(factory, Roles.Admin, BaseTime);
        var (studentId, _, _) = await RegisterStudentAsync(factory, client);
        var accessToken = await LoginAsync(client, admin.Email);

        foreach (var role in new[] { Roles.Student, Roles.Student })
        {
            var response = await SendAsync(
                client,
                HttpMethod.Patch,
                $"/api/v1/admin/users/{studentId}/role",
                accessToken,
                new { role });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var updated = await ReadAsync<AdminUser>(response);
            Assert.Equal(studentId, updated.Id);
            Assert.Equal(Roles.Student, updated.Role);
        }

        var roles = await GetRolesAsync(factory, studentId);
        Assert.Equal(new[] { Roles.Student }, roles);

        var selfRepeat = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/admin/users/{admin.Id}/role",
            accessToken,
            new { role = Roles.Admin });
        Assert.Equal(HttpStatusCode.OK, selfRepeat.StatusCode);
        Assert.Equal(
            new[] { Roles.Admin },
            await GetRolesAsync(factory, admin.Id));
    }

    [Theory]
    [InlineData("Moderator")]
    [InlineData("admin")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task InvalidRoleReturnsRoleInvalid(string? role)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var admin = await CreateUserAsync(factory, Roles.Admin, BaseTime);
        var (studentId, _, _) = await RegisterStudentAsync(factory, client);
        var accessToken = await LoginAsync(client, admin.Email);

        var response = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/admin/users/{studentId}/role",
            accessToken,
            new Dictionary<string, string?> { ["role"] = role });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            AdminErrorCodes.RoleInvalid,
            await ReadErrorCodeAsync(response));
        Assert.Equal(
            new[] { Roles.Student },
            await GetRolesAsync(factory, studentId));
    }

    [Fact]
    public async Task MissingRoleFieldReturnsRoleInvalid()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var admin = await CreateUserAsync(factory, Roles.Admin, BaseTime);
        var accessToken = await LoginAsync(client, admin.Email);

        var response = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/admin/users/{admin.Id}/role",
            accessToken,
            new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            AdminErrorCodes.RoleInvalid,
            await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task LastAdminCannotBeDemoted()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var admin = await CreateUserAsync(factory, Roles.Admin, BaseTime);
        var accessToken = await LoginAsync(client, admin.Email);

        var response = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/admin/users/{admin.Id}/role",
            accessToken,
            new { role = Roles.Student });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(
            AdminErrorCodes.LastAdmin,
            await ReadErrorCodeAsync(response));
        Assert.Equal(
            new[] { Roles.Admin },
            await GetRolesAsync(factory, admin.Id));
        Assert.Equal(1, await CountAdminsAsync(factory));
    }

    [Fact]
    public async Task DemotionIsAllowedOnceAnotherAdminExists()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var first = await CreateUserAsync(factory, Roles.Admin, BaseTime);
        var second = await CreateUserAsync(
            factory,
            Roles.Admin,
            BaseTime.AddMinutes(1));
        var accessToken = await LoginAsync(client, first.Email);

        var response = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/admin/users/{first.Id}/role",
            accessToken,
            new { role = Roles.Student });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updated = await ReadAsync<AdminUser>(response);
        Assert.Equal(Roles.Student, updated.Role);
        Assert.Equal(
            new[] { Roles.Student },
            await GetRolesAsync(factory, first.Id));
        Assert.Equal(
            new[] { Roles.Admin },
            await GetRolesAsync(factory, second.Id));
        Assert.Equal(1, await CountAdminsAsync(factory));
    }

    [Fact]
    public async Task AdminCanChangeOwnRoleWhenAnotherAdminExists()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var first = await CreateUserAsync(factory, Roles.Admin, BaseTime);
        await CreateUserAsync(factory, Roles.Admin, BaseTime.AddMinutes(1));
        var accessToken = await LoginAsync(client, first.Email);

        var response = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/admin/users/{first.Id}/role",
            accessToken,
            new { role = Roles.Student });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updated = await ReadAsync<AdminUser>(response);
        Assert.Equal(first.Id, updated.Id);
        Assert.Equal(Roles.Student, updated.Role);
    }

    [Fact]
    public async Task LearnerProfileIsUnchangedByAdminUsersSlice()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var admin = await CreateUserAsync(factory, Roles.Admin, BaseTime);
        var (studentId, studentEmail, studentToken) =
            await RegisterStudentAsync(factory, client);

        var profile = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/users/me",
            studentToken);

        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);

        using var document = JsonDocument.Parse(
            await profile.Content.ReadAsStringAsync());
        Assert.Equal(
            studentId,
            document.RootElement.GetProperty("id").GetGuid());
        Assert.Equal(
            studentEmail,
            document.RootElement.GetProperty("email").GetString());
        Assert.Equal(
            new[] { Roles.Student },
            document.RootElement
                .GetProperty("roles")
                .EnumerateArray()
                .Select(role => role.GetString())
                .ToArray());

        // A promoted learner sees the new role in the profile after re-login.
        var adminToken = await LoginAsync(client, admin.Email);
        var promote = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/admin/users/{studentId}/role",
            adminToken,
            new { role = Roles.Admin });
        Assert.Equal(HttpStatusCode.OK, promote.StatusCode);

        var promotedToken = await LoginAsync(client, studentEmail);
        var promotedProfile = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/v1/users/me",
            promotedToken);

        Assert.Equal(HttpStatusCode.OK, promotedProfile.StatusCode);

        using var promotedDocument = JsonDocument.Parse(
            await promotedProfile.Content.ReadAsStringAsync());
        Assert.Equal(
            new[] { Roles.Admin },
            promotedDocument.RootElement
                .GetProperty("roles")
                .EnumerateArray()
                .Select(role => role.GetString())
                .ToArray());
    }

    private static async Task<AdminUserPage> GetPageAsync(
        HttpClient client,
        string accessToken,
        string query)
    {
        var response = await SendAsync(
            client,
            HttpMethod.Get,
            $"/api/v1/admin/users?{query}",
            accessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await ReadAsync<AdminUserPage>(response);
    }

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string url,
        string accessToken,
        object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            accessToken);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return client.SendAsync(request);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
        where T : class
    {
        var value = await response.Content.ReadFromJsonAsync<T>(JsonOptions);
        Assert.NotNull(value);

        return value;
    }

    private static async Task<(Guid Id, string Email)> CreateUserAsync(
        ApiFactory factory,
        string role,
        DateTimeOffset createdAt,
        string? displayName = null,
        string? timeZoneId = null,
        int level = 1)
    {
        var email = $"admin-users-{Guid.NewGuid():N}@example.com";

        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<AppUser>>();

        var user = new AppUser
        {
            UserName = email,
            Email = email,
            DisplayName = displayName,
            TimeZoneId = timeZoneId,
            Level = level,
            EmailConfirmed = true,
            LockoutEnabled = true,
            CreatedAtUtc = createdAt
        };

        var created = await userManager.CreateAsync(user, Password);
        Assert.True(created.Succeeded);

        var added = await userManager.AddToRoleAsync(user, role);
        Assert.True(added.Succeeded);

        return (user.Id, email);
    }

    private static async Task<(Guid UserId, string Email, string AccessToken)>
        RegisterStudentAsync(ApiFactory factory, HttpClient client)
    {
        var email = $"admin-users-{Guid.NewGuid():N}@example.com";

        var register = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email, password = Password, displayName = "Студент" });

        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var body = await register.Content.ReadFromJsonAsync<RegisterResponse>();
        Assert.NotNull(body);

        var message = factory.EmailSender.Sent.Single(item => item.UserId == body.UserId);
        var confirm = await client.PostAsJsonAsync(
            "/api/v1/auth/confirm-email",
            new { userId = message.UserId, token = message.Token });

        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);

        return (body.UserId, email, await LoginAsync(client, email));
    }

    private static async Task<string> LoginAsync(HttpClient client, string email)
    {
        var login = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email, password = Password });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(body);

        return body.AccessToken;
    }

    private static async Task<IReadOnlyList<string>> GetRolesAsync(
        ApiFactory factory,
        Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<AppUser>>();

        var user = await userManager.FindByIdAsync(userId.ToString());
        Assert.NotNull(user);

        return (await userManager.GetRolesAsync(user)).ToArray();
    }

    private static async Task<int> CountAdminsAsync(ApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<AppUser>>();

        return (await userManager.GetUsersInRoleAsync(Roles.Admin)).Count;
    }

    private static async Task<string?> ReadErrorCodeAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        return problem.RootElement.GetProperty("code").GetString();
    }
}
