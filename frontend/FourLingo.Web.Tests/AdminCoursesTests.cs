using System.Net;
using System.Security.Claims;
using Bunit;
using FourLingo.Web.Layout;
using FourLingo.Web.Pages;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class AdminCoursesTests : BunitContext
{
    private static readonly Guid FirstCourseId = Guid.Parse("6d1f1a1e-0a8e-4a67-9f2e-5b1c0d7a2f10");
    private static readonly Guid SecondCourseId = Guid.Parse("7e2f2b2f-1b9f-4b78-8f3f-6c2d1e8b3a21");
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    private readonly FakeApiClient _api = new();
    private CourseAdminSummary[] _catalog = [];

    public AdminCoursesTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IApiClient>(_api);
        _api.GetJsonHandler = _ => _catalog;
    }

    [Fact]
    public void AdminCoursesPage_RequiresAdminRole()
    {
        var authorize = Assert.IsType<AuthorizeAttribute>(
            Attribute.GetCustomAttribute(typeof(AdminCourses), typeof(AuthorizeAttribute)));

        Assert.Equal("Admin", authorize.Roles);
    }

    [Fact]
    public void AdminCourses_ListsCoursesWithPublicationState()
    {
        UseCatalog(
            Course(FirstCourseId, "Английский A1", isPublished: true),
            Course(SecondCourseId, "Английский A2", isPublished: false, level: 2, modules: 0, lessons: 0));

        var page = Render<AdminCourses>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Английский A1", page.Markup);
            Assert.Contains("Английский A2", page.Markup);
            Assert.Contains("Опубликован", page.Markup);
            Assert.Contains("Черновик", page.Markup);
            Assert.Contains("2 модуля", page.Markup);
            Assert.Contains("8 уроков", page.Markup);
            Assert.Contains("0 модулей", page.Markup);
            Assert.Contains($"href=\"/admin/courses/{FirstCourseId}\"", page.Markup);
            Assert.Contains($"href=\"/courses/{FirstCourseId}\"", page.Markup);
            Assert.DoesNotContain($"href=\"/courses/{SecondCourseId}\"", page.Markup);
        });
    }

    [Fact]
    public void AdminCourses_EmptyCatalog_ShowsEmptyState()
    {
        UseCatalog();

        var page = Render<AdminCourses>();

        page.WaitForAssertion(() => Assert.Contains("Курсов ещё нет", page.Markup));
    }

    [Fact]
    public void AdminCourses_LoadFailure_ShowsRetry()
    {
        _api.GetJsonHandler = _ => throw new ApiException(
            "Сервер вернул код 500",
            HttpStatusCode.InternalServerError,
            NoErrors);

        var page = Render<AdminCourses>();

        page.WaitForAssertion(() => Assert.Contains("Не удалось загрузить курсы", page.Markup));

        UseCatalog(Course(FirstCourseId, "Английский A1", isPublished: true));
        _api.GetJsonHandler = _ => _catalog;
        ClickButton(page, "Повторить");

        page.WaitForAssertion(() => Assert.Contains("Английский A1", page.Markup));
    }

    [Fact]
    public void CreateCourse_PostsDraftAndReloadsList()
    {
        UseCatalog();
        _api.PostJsonHandler = (url, body) =>
        {
            Assert.Equal("api/v1/admin/courses", url);
            _catalog = [Course(FirstCourseId, "Английский A2", isPublished: false, level: 2)];

            return Task.FromResult<object?>(_catalog[0]);
        };

        var page = Render<AdminCourses>();
        ClickButton(page, "Новый курс");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#course-title")));

        page.Find("#course-title").Input("  Английский A2  ");
        page.Find("#course-description").Input("Следующий уровень");
        page.Find("#course-level").Change("2");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            var request = Assert.IsType<CourseAdminRequest>(_api.PostedRequests.Single());
            Assert.Equal("Английский A2", request.Title);
            Assert.Equal("Следующий уровень", request.Description);
            Assert.Equal(2, request.Level);
            Assert.Contains("Черновик", page.Markup);
        });
    }

    [Fact]
    public void CreateCourse_EmptyTitle_IsRejectedOnClient()
    {
        UseCatalog();

        var page = Render<AdminCourses>();
        ClickButton(page, "Новый курс");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#course-title")));
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Укажите название курса.", page.Markup));
        Assert.Empty(_api.PostedUrls);
    }

    [Fact]
    public void CreateCourse_ValidationErrorFromServer_KeepsDialogOpenWithFieldError()
    {
        UseCatalog();
        _api.PostJsonHandler = (_, _) => Task.FromException<object?>(new ApiException(
            "Один или несколько параметров заполнены неверно.",
            HttpStatusCode.BadRequest,
            new Dictionary<string, string[]> { ["Title"] = ["Название курса не должно превышать 160 символов."] },
            code: "validation_error"));

        var page = Render<AdminCourses>();
        ClickButton(page, "Новый курс");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#course-title")));

        page.Find("#course-title").Input("Английский A2");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Название курса не должно превышать 160 символов.", page.Markup);
            Assert.NotNull(page.Find("#course-title"));
        });
    }

    [Fact]
    public void CreateCourse_TransportFailure_ShowsRetryableMessage()
    {
        UseCatalog();
        _api.PostJsonHandler = (_, _) => Task.FromException<object?>(new HttpRequestException("offline"));

        var page = Render<AdminCourses>();
        ClickButton(page, "Новый курс");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#course-title")));

        page.Find("#course-title").Input("Новый курс");
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Не удалось связаться с сервером", page.Markup));
    }

    [Fact]
    public void EditCourse_PutsSelectedCourseAndPrefillsFields()
    {
        UseCatalog(Course(SecondCourseId, "Английский A2", isPublished: false, level: 2));
        _api.PutJsonHandler = (url, body) =>
        {
            Assert.Equal($"api/v1/admin/courses/{SecondCourseId}", url);
            var request = Assert.IsType<CourseAdminRequest>(body);
            _catalog =
            [
                Course(SecondCourseId, request.Title!, isPublished: false, level: request.Level)
            ];

            return Task.FromResult<object?>(_catalog[0]);
        };

        var page = Render<AdminCourses>();
        ClickButton(page, "Настроить");
        page.WaitForAssertion(() =>
        {
            Assert.Equal("Английский A2", page.Find("#course-title").GetAttribute("value"));
            Assert.Equal("Курс для проверки", page.Find("#course-description").GetAttribute("value"));
            Assert.Equal("2", page.Find("#course-level").GetAttribute("value"));
        });

        page.Find("#course-title").Input("Немецкий A2");
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Немецкий A2", page.Markup));
    }

    [Fact]
    public void Publish_SendsPatchAndUpdatesRowInPlace()
    {
        UseCatalog(Course(FirstCourseId, "Английский A1", isPublished: false));
        _api.PatchJsonHandler = (url, body) =>
        {
            Assert.Equal($"api/v1/admin/courses/{FirstCourseId}/publication", url);
            var isPublished = Assert.IsType<SetCoursePublicationRequest>(body).IsPublished;
            _catalog = [Course(FirstCourseId, "Английский A1", isPublished)];

            return Task.FromResult<object?>(_catalog[0]);
        };

        var page = Render<AdminCourses>();
        ClickButton(page, "Опубликовать");

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Опубликован", page.Markup);
            Assert.DoesNotContain("Черновик", page.Markup);
        });

        ClickButton(page, "Снять с публикации");

        page.WaitForAssertion(() => Assert.Contains("Черновик", page.Markup));
        Assert.Equal(2, _api.PatchedRequests.Count);
    }

    [Fact]
    public void Publish_ForbiddenShowsServerErrorOnTheRow()
    {
        UseCatalog(Course(FirstCourseId, "Английский A1", isPublished: false));
        _api.PatchJsonHandler = (_, _) => Task.FromException<object?>(new ApiException(
            "Требуется роль Admin.",
            HttpStatusCode.Forbidden,
            NoErrors,
            code: "forbidden"));

        var page = Render<AdminCourses>();
        ClickButton(page, "Опубликовать");

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Действие не выполнено", page.Markup);
            Assert.Contains("Требуется роль Admin.", page.Markup);
        });
    }

    [Fact]
    public void Publish_FailureRollsBackOptimisticState()
    {
        UseCatalog(Course(FirstCourseId, "Английский A1", isPublished: false));
        _api.PatchJsonHandler = (_, _) => Task.FromException<object?>(new ApiException(
            "Сервер временно недоступен.",
            HttpStatusCode.InternalServerError,
            NoErrors));

        var page = Render<AdminCourses>();
        ClickButton(page, "Опубликовать");

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Действие не выполнено", page.Markup);
            Assert.Contains("Сервер временно недоступен.", page.Markup);
            Assert.Contains("Черновик", page.Markup);
            Assert.DoesNotContain("Опубликован", page.Markup);
        });
    }

    [Fact]
    public void Delete_ConfirmsAndCallsEndpoint()
    {
        UseCatalog(Course(FirstCourseId, "Старый курс", isPublished: false));
        _api.DeleteHandler = url =>
        {
            Assert.Equal($"api/v1/admin/courses/{FirstCourseId}", url);
            _catalog = [];

            return Task.CompletedTask;
        };

        var page = Render<AdminCourses>();
        ClickButton(page, "Удалить");
        ClickButton(page, "Удалить курс", exact: true);

        page.WaitForAssertion(() =>
        {
            Assert.Equal($"api/v1/admin/courses/{FirstCourseId}", Assert.Single(_api.DeletedUrls));
            Assert.Contains("Курсов ещё нет", page.Markup);
        });
    }

    [Fact]
    public void Delete_WithAttempts_ExplainsHowToUnpublish()
    {
        UseCatalog(Course(FirstCourseId, "Старый курс", isPublished: true));
        _api.DeleteHandler = _ => Task.FromException(new ApiException(
            "Контент используется в попытках.",
            HttpStatusCode.Conflict,
            NoErrors,
            code: "content_in_use"));

        var page = Render<AdminCourses>();
        ClickButton(page, "Удалить");
        ClickButton(page, "Удалить курс", exact: true);

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Снимите курс с публикации вместо удаления.", page.Markup);
            Assert.Contains("Старый курс", page.Markup);
        });
    }

    [Fact]
    public void Delete_Cancelled_KeepsCourse()
    {
        UseCatalog(Course(FirstCourseId, "Старый курс", isPublished: true));

        var page = Render<AdminCourses>();
        ClickButton(page, "Удалить");
        ClickButton(page, "Отмена", exact: true);

        page.WaitForAssertion(() => Assert.Contains("Старый курс", page.Markup));
        Assert.Empty(_api.DeletedUrls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MainLayout_ShowsAdminNavLinkOnlyForAdmins(bool isAdmin)
    {
        var layout = RenderLayout(isAdmin);

        if (isAdmin)
        {
            Assert.Contains("/admin/courses", layout.Markup);
        }
        else
        {
            Assert.DoesNotContain("/admin/courses", layout.Markup);
        }
    }

    private void UseCatalog(params CourseAdminSummary[] courses) => _catalog = courses;

    private static CourseAdminSummary Course(
        Guid id,
        string title,
        bool isPublished,
        int level = 1,
        int modules = 2,
        int lessons = 8)
        => new(id, title, "Курс для проверки", level, isPublished, modules, lessons);

    private static void ClickButton(IRenderedComponent<AdminCourses> root, string text, bool exact = false)
    {
        var button = root.FindAll("button").Single(element =>
            exact
                ? element.TextContent.Trim().Equals(text, StringComparison.Ordinal)
                : element.TextContent.Contains(text, StringComparison.Ordinal));

        button.Click();
    }

    private IRenderedComponent<CascadingAuthenticationState> RenderLayout(bool isAdmin)
    {
        var claims = new List<Claim> { new(ClaimTypes.Name, "Анна") };

        if (isAdmin)
        {
            claims.Add(new Claim(ClaimTypes.Role, "Admin"));
        }

        var identity = new ClaimsIdentity(claims, authenticationType: "FourLingo");
        Services.AddSingleton<AuthenticationStateProvider>(
            new FixedAuthenticationStateProvider(new ClaimsPrincipal(identity)));
        Services.AddSingleton<IAuthorizationService, RoleAwareAuthorizationService>();
        Services.AddSingleton<IAuthorizationPolicyProvider>(
            new DefaultAuthorizationPolicyProvider(Options.Create(new AuthorizationOptions())));

        return Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<MainLayout>(layout =>
            layout.Add(
                component => component.Body,
                (RenderFragment)(builder => builder.AddContent(0, "Контент страницы")))));
    }

    private sealed class FixedAuthenticationStateProvider(ClaimsPrincipal user) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync()
            => Task.FromResult(new AuthenticationState(user));
    }

    private sealed class RoleAwareAuthorizationService : IAuthorizationService
    {
        public Task<AuthorizationResult> AuthorizeAsync(
            ClaimsPrincipal user,
            object? resource,
            IEnumerable<IAuthorizationRequirement> requirements)
        {
            if (user.Identity?.IsAuthenticated != true)
            {
                return Task.FromResult(AuthorizationResult.Failed());
            }

            foreach (var requirement in requirements)
            {
                if (requirement is RolesAuthorizationRequirement roles &&
                    !roles.AllowedRoles.Any(user.IsInRole))
                {
                    return Task.FromResult(AuthorizationResult.Failed());
                }
            }

            return Task.FromResult(AuthorizationResult.Success());
        }

        public Task<AuthorizationResult> AuthorizeAsync(
            ClaimsPrincipal user,
            object? resource,
            string policyName)
        {
            var allowed = policyName == "Admin"
                ? user.IsInRole("Admin")
                : user.Identity?.IsAuthenticated == true;

            return Task.FromResult(allowed
                ? AuthorizationResult.Success()
                : AuthorizationResult.Failed());
        }
    }
}
