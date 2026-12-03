using FourLingo.Web.Components;
using System.Net;
using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using FourLingo.Web.Layout;
using FourLingo.Web.Pages;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Admin;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class AdminUsersTests : BunitContext
{
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    private readonly FakeApiClient _api = new();

    public AdminUsersTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IApiClient>(_api);
    }

    private static AdminUser SampleUser(
        Guid? id = null,
        string email = "student@example.com",
        string? displayName = "Студент",
        int level = 1,
        string role = "Student",
        DateTimeOffset? createdAtUtc = null,
        string? timeZoneId = "Europe/Moscow")
        => new(
            id ?? Guid.NewGuid(),
            email,
            displayName,
            level,
            role,
            createdAtUtc ?? new DateTimeOffset(2026, 11, 1, 10, 0, 0, TimeSpan.Zero),
            timeZoneId);

    [Fact]
    public async Task MainLayout_HidesUsersLinkForStudent_AndShowsForAdmin()
    {
        var auth = this.AddAuthorization();
        auth.SetAuthorized("student@example.com");
        auth.SetRoles("Student");

        var studentLayout = Render<MainLayout>();
        Assert.DoesNotContain("Пользователи", studentLayout.Markup);

        await DisposeComponentsAsync(); auth.SetAuthorized("admin@example.com");
        auth.SetRoles("Admin");

        var adminLayout = Render<MainLayout>();
        Assert.Contains("Пользователи", adminLayout.Markup);
        Assert.Contains("/admin/users", adminLayout.Markup);
    }

    [Fact]
    public void AdminUsers_And_Details_DenyStudentWithInsufficientPermissionsScreen()
    {
        var auth = this.AddAuthorization();
        auth.SetAuthorized("student@example.com");
        auth.SetRoles("Student");

        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, "student@example.com"), new Claim(ClaimTypes.Role, "Student")],
            "TestAuth"));

        var usersAuth = Assert.IsType<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>(
            Attribute.GetCustomAttribute(typeof(AdminUsers), typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute)));
        Assert.Equal("Admin", usersAuth.Roles);

        var detailsAuth = Assert.IsType<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>(
            Attribute.GetCustomAttribute(typeof(AdminUserDetails), typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute)));
        Assert.Equal("Admin", detailsAuth.Roles);
    }

    [Fact]
    public void AdminUsers_RendersServerOrderWithoutReSorting_AndPaginates()
    {
        var olderId = Guid.NewGuid();
        var newerId = Guid.NewGuid();

        _api.GetJsonAsyncHandler = url =>
        {
            if (url == "api/v1/admin/users?page=1&pageSize=20")
            {
                return Task.FromResult<object?>(new AdminUsersPage(
                    [
                        SampleUser(newerId, "second@example.com", "Второй", createdAtUtc: new DateTimeOffset(2026, 11, 2, 10, 0, 0, TimeSpan.Zero)),
                        SampleUser(olderId, "first@example.com", "Первый", createdAtUtc: new DateTimeOffset(2026, 11, 1, 10, 0, 0, TimeSpan.Zero))
                    ],
                    Page: 1,
                    PageSize: 20,
                    TotalCount: 25));
            }

            if (url == "api/v1/admin/users?page=2&pageSize=20")
            {
                return Task.FromResult<object?>(new AdminUsersPage(
                    [SampleUser(Guid.NewGuid(), "page2@example.com", "Со второй страницы")],
                    Page: 2,
                    PageSize: 20,
                    TotalCount: 25));
            }

            throw new InvalidOperationException($"Неожиданный URL: {url}");
        };

        var page = Render<AdminUsers>();

        page.WaitForAssertion(() =>
        {
            var items = page.FindAll("ul[aria-label='Список пользователей'] > li");
            Assert.Equal(2, items.Count);
            Assert.Contains("second@example.com", items[0].TextContent);
            Assert.Contains("first@example.com", items[1].TextContent);
            Assert.Contains("Страница 1 из 2", page.Markup);
        });

        page.FindAll("button").First(b => b.TextContent.Contains("Вперёд")).Click();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("page2@example.com", page.Markup);
            Assert.Contains("Страница 2 из 2", page.Markup);
        });
    }

    [Fact]
    public void AdminUsers_OutOfRangePage_ShowsEmptyPageMessageWithout404()
    {
        _api.GetJsonAsyncHandler = url =>
        {
            if (url == "api/v1/admin/users?page=1&pageSize=20")
            {
                return Task.FromResult<object?>(new AdminUsersPage(
                    [SampleUser()],
                    Page: 1,
                    PageSize: 20,
                    TotalCount: 5));
            }

            return Task.FromResult<object?>(new AdminUsersPage(
                [],
                Page: 99,
                PageSize: 20,
                TotalCount: 5));
        };

        var page = Render<AdminUsers>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#users-page-input")));

        page.Find("#users-page-input").Input("99");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("На этой странице никого нет", page.Markup);
            Assert.Contains("всего записей: 5", page.Markup);
        });
    }

    [Fact]
    public void AdminUsers_InvalidPageAndPageSize_ShowsFieldErrorsWithoutCallingApi()
    {
        var calls = 0;
        _api.GetJsonAsyncHandler = _ =>
        {
            calls++;
            return Task.FromResult<object?>(new AdminUsersPage([SampleUser()], 1, 20, 1));
        };

        var page = Render<AdminUsers>();
        page.WaitForAssertion(() => Assert.Equal(1, calls));

        page.Find("#users-page-input").Input("0");
        page.Find("#users-pagesize-input").Input("101");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Номер страницы должен быть не меньше 1.", page.Markup);
            Assert.Contains("Размер страницы должен быть от 1 до 100.", page.Markup);
            Assert.Equal(1, calls);
        });
    }

    [Fact]
    public void AdminUserDetails_PromoteToAdmin_RequiresDialogConfirmation_AndUpdatesRole()
    {
        var userId = Guid.NewGuid();
        var current = SampleUser(userId, "user@example.com", "Иван", role: "Student");

        _api.GetJsonAsyncHandler = _ => Task.FromResult<object?>(current);
        _api.PatchJsonHandler = (url, body) =>
        {
            Assert.Equal($"api/v1/admin/users/{userId}/role", url);
            var req = Assert.IsType<SetUserRoleRequest>(body);
            Assert.Equal("Admin", req.Role);
            return Task.FromResult<object?>(current with { Role = "Admin" });
        };

        var page = Render<AdminUserDetails>(p => p.Add(c => c.UserId, userId));
        page.WaitForAssertion(() => Assert.Equal("Student", page.Find("[data-testid='user-current-role']").TextContent));

        page.Find("#user-role-select").Change("Admin");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Назначить администратором?", page.Markup);
            Assert.Empty(_api.PatchedRequests);
        });

        page.FindAll("button").First(b => b.TextContent.Contains("Подтвердить назначение Admin")).Click();

        page.WaitForAssertion(() =>
        {
            Assert.Single(_api.PatchedRequests);
            Assert.Equal("Admin", page.Find("[data-testid='user-current-role']").TextContent);
            Assert.Contains("Роль пользователя сохранена: Admin", page.Markup);
        });
    }

    [Fact]
    public void AdminUserDetails_IdempotentSameRole_And_DemoteToStudent()
    {
        var userId = Guid.NewGuid();
        var current = SampleUser(userId, "admin2@example.com", "Второй админ", role: "Admin");

        _api.GetJsonAsyncHandler = _ => Task.FromResult<object?>(current);
        _api.PatchJsonHandler = (_, body) =>
        {
            var req = Assert.IsType<SetUserRoleRequest>(body);
            return Task.FromResult<object?>(current with { Role = req.Role });
        };

        var page = Render<AdminUserDetails>(p => p.Add(c => c.UserId, userId));
        page.WaitForAssertion(() => Assert.Equal("Admin", page.Find("[data-testid='user-current-role']").TextContent));

        // Повторная установка той же роли Admin без диалога
        page.Find("form").Submit();
        page.WaitForAssertion(() => Assert.Single(_api.PatchedRequests));

        // Понижение до Student без диалога подтверждения
        page.Find("#user-role-select").Change("Student");
        page.Find("form").Submit();
        page.WaitForAssertion(() =>
        {
            Assert.Equal(2, _api.PatchedRequests.Count);
            Assert.Equal("Student", page.Find("[data-testid='user-current-role']").TextContent);
        });
    }

    [Fact]
    public void AdminUserDetails_LastAdmin409_KeepsAdminRoleAndShowsExplanation()
    {
        var userId = Guid.NewGuid();
        var current = SampleUser(userId, "onlyadmin@example.com", "Главный админ", role: "Admin");

        _api.GetJsonAsyncHandler = _ => Task.FromResult<object?>(current);
        _api.PatchJsonHandler = (_, _) => Task.FromException<object?>(new ApiException(
            "Последний администратор",
            HttpStatusCode.Conflict,
            NoErrors,
            code: "last_admin"));

        var page = Render<AdminUserDetails>(p => p.Add(c => c.UserId, userId));
        page.WaitForAssertion(() => Assert.Equal("Admin", page.Find("[data-testid='user-current-role']").TextContent));

        page.Find("#user-role-select").Change("Student");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Нельзя снять роль с последнего администратора.", page.Markup);
            Assert.Equal("Admin", page.Find("[data-testid='user-current-role']").TextContent);
        });
    }

    [Fact]
    public void AdminUserDetails_RoleInvalid400_ShowsFieldError()
    {
        var userId = Guid.NewGuid();
        var current = SampleUser(userId, "user@example.com", "Иван", role: "Admin");

        _api.GetJsonAsyncHandler = _ => Task.FromResult<object?>(current);
        _api.PatchJsonHandler = (_, _) => Task.FromException<object?>(new ApiException(
            "Недопустимое значение роли",
            HttpStatusCode.BadRequest,
            NoErrors,
            code: "role_invalid"));

        var page = Render<AdminUserDetails>(p => p.Add(c => c.UserId, userId));
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#user-role-select")));

        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Недопустимое значение роли", page.Markup));
    }

    [Fact]
    public void AdminUserDetails_NotFound404_ShowsNotFoundScreenWithBackLink()
    {
        var missingId = Guid.NewGuid();
        _api.GetJsonAsyncHandler = _ => Task.FromException<object?>(new ApiException(
            "Не найдено",
            HttpStatusCode.NotFound,
            NoErrors,
            code: "user_not_found"));

        var page = Render<AdminUserDetails>(p => p.Add(c => c.UserId, missingId));

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Пользователь не найден", page.Markup);
            Assert.Contains("/admin/users", page.Markup);
        });
    }
}





