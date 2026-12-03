using System.Net;
using Bunit;
using FourLingo.Web.Pages;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class AdminCourseTests : BunitContext
{
    private static readonly Guid CourseId = Guid.Parse("6d1f1a1e-0a8e-4a67-9f2e-5b1c0d7a2f10");
    private static readonly Guid FirstModuleId = Guid.Parse("9b2c3d4e-5f60-4718-9a1b-2c3d4e5f6a70");
    private static readonly Guid SecondModuleId = Guid.Parse("a1b2c3d4-5e60-4718-9a1b-2c3d4e5f6a70");
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    private readonly FakeApiClient _api = new();
    private CourseAdminDetail _detail = Detail();

    public AdminCourseTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IApiClient>(_api);
        _api.GetJsonHandler = _ => _detail;
    }

    [Fact]
    public void AdminCourse_RequiresAdminRole()
    {
        var authorize = Assert.IsType<AuthorizeAttribute>(
            Attribute.GetCustomAttribute(typeof(AdminCourse), typeof(AuthorizeAttribute)));

        Assert.Equal("Admin", authorize.Roles);
    }

    [Fact]
    public void AdminCourse_ListsModulesWithOrderAndLessonCount()
    {
        _detail = Detail(
            Module(FirstModuleId, "Приветствие", order: 1, lessons: 2),
            Module(SecondModuleId, "Знакомство", order: 2, lessons: 1));

        var page = RenderPage();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Английский A1", page.Markup);
            Assert.Contains("Черновик", page.Markup);
            Assert.Contains("Модуль 1", page.Markup);
            Assert.Contains("Приветствие", page.Markup);
            Assert.Contains("2 урока", page.Markup);
            Assert.Contains("Модуль 2", page.Markup);
            Assert.Contains("1 урок", page.Markup);
            Assert.Contains("Новый модуль", page.Markup);
        });
    }

    [Fact]
    public void AdminCourse_PublishedCourseLinksToLearnerCatalog()
    {
        _detail = DetailPublished(Module(FirstModuleId, "Приветствие", 1));

        var page = RenderPage();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Опубликован", page.Markup);
            Assert.Contains($"href=\"/courses/{CourseId}\"", page.Markup);
        });
    }

    [Fact]
    public void AdminCourse_EmptyCourse_ShowsEmptyState()
    {
        _detail = Detail();

        var page = RenderPage();

        page.WaitForAssertion(() => Assert.Contains("В курсе ещё нет модулей", page.Markup));
    }

    [Fact]
    public void AdminCourse_MissingCourse_ShowsNotFound()
    {
        _api.GetJsonHandler = _ => throw new ApiException(
            "Курс не найден.",
            HttpStatusCode.NotFound,
            NoErrors,
            code: "course_not_found");

        var page = RenderPage();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Курс не найден", page.Markup);
            Assert.Contains("К списку курсов", page.Markup);
        });
    }

    [Fact]
    public void AdminCourse_LoadFailure_ShowsRetry()
    {
        _api.GetJsonHandler = _ => throw new ApiException(
            "Сервер вернул код 500",
            HttpStatusCode.InternalServerError,
            NoErrors);

        var page = RenderPage();

        page.WaitForAssertion(() => Assert.Contains("Не удалось загрузить курс", page.Markup));

        _detail = Detail(Module(FirstModuleId, "Приветствие", 1));
        _api.GetJsonHandler = _ => _detail;
        ClickButton(page, "Повторить");

        page.WaitForAssertion(() => Assert.Contains("Приветствие", page.Markup));
    }

    [Fact]
    public void CreateModule_PostsToCourseAndReloadsTree()
    {
        _detail = Detail();
        _api.PostJsonHandler = (url, body) =>
        {
            Assert.Equal($"api/v1/admin/courses/{CourseId}/modules", url);
            var request = Assert.IsType<ModuleAdminRequest>(body);
            Assert.Equal("Новый модуль", request.Title);
            Assert.Equal("Описание", request.Description);
            Assert.Equal(2, request.Order);

            _detail = Detail(Module(FirstModuleId, request.Title!, request.Order, lessons: 0));

            return Task.FromResult<object?>(_detail.Modules[0]);
        };

        var page = RenderPage();
        page.WaitForAssertion(() => Assert.Contains("В курсе ещё нет модулей", page.Markup));

        ClickButton(page, "Новый модуль");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#module-title")));
        page.Find("#module-title").Input("  Новый модуль  ");
        page.Find("#module-description").Input("Описание");
        page.Find("#module-order").Input("2");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            var request = Assert.IsType<ModuleAdminRequest>(_api.PostedRequests.Single());
            Assert.Equal("Новый модуль", request.Title);
            Assert.Equal(2, request.Order);
            Assert.Contains("Новый модуль", page.Markup);
            Assert.DoesNotContain("В курсе ещё нет модулей", page.Markup);
        });
    }

    [Fact]
    public void CreateModule_EmptyTitle_IsRejectedOnClient()
    {
        _detail = Detail();
        var page = RenderPage();

        ClickButton(page, "Новый модуль");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#module-title")));
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Укажите название модуля.", page.Markup));
        Assert.Empty(_api.PostedUrls);
    }

    [Fact]
    public void CreateModule_InvalidOrder_IsRejectedOnClient()
    {
        _detail = Detail();
        var page = RenderPage();

        ClickButton(page, "Новый модуль");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#module-order")));
        page.Find("#module-title").Input("Модуль");
        page.Find("#module-order").Input("0");
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Укажите целое число от 1.", page.Markup));
        Assert.Empty(_api.PostedUrls);
    }

    [Fact]
    public void CreateModule_OrderConflict_ShowsErrorAtOrderField()
    {
        _detail = Detail();
        _api.PostJsonHandler = (_, _) => Task.FromException<object?>(new ApiException(
            "Порядок уже занят.",
            HttpStatusCode.Conflict,
            NoErrors,
            code: "order_conflict"));

        var page = RenderPage();
        ClickButton(page, "Новый модуль");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#module-title")));

        page.Find("#module-title").Input("Модуль");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Такой порядок уже занят. Выберите свободный номер.", page.Markup);
            Assert.Equal("true", page.Find("#module-order").GetAttribute("aria-invalid"));
            Assert.DoesNotContain("Не удалось создать модуль", page.Markup);
        });
    }

    [Fact]
    public void CreateModule_ServerValidationError_KeepsDialogOpen()
    {
        _detail = Detail();
        _api.PostJsonHandler = (_, _) => Task.FromException<object?>(new ApiException(
            "Один или несколько параметров заполнены неверно.",
            HttpStatusCode.BadRequest,
            new Dictionary<string, string[]> { ["Title"] = ["Название уже занято."] },
            code: "validation_error"));

        var page = RenderPage();
        ClickButton(page, "Новый модуль");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#module-title")));

        page.Find("#module-title").Input("Модуль");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Название уже занято.", page.Markup);
            Assert.NotNull(page.Find("#module-title"));
        });
    }

    [Fact]
    public void EditModule_PrefillsAndPutsUpdatedModule()
    {
        _detail = Detail(Module(SecondModuleId, "Старый модуль", order: 3, lessons: 4));
        _api.PutJsonHandler = (url, body) =>
        {
            Assert.Equal($"api/v1/admin/modules/{SecondModuleId}", url);
            var request = Assert.IsType<ModuleAdminRequest>(body);

            _detail = Detail(Module(SecondModuleId, request.Title!, request.Order, lessons: 4));

            return Task.FromResult<object?>(_detail.Modules[0]);
        };

        var page = RenderPage();
        ClickButton(page, "Настроить");
        page.WaitForAssertion(() =>
        {
            Assert.Equal("Старый модуль", page.Find("#module-title").GetAttribute("value"));
            Assert.Equal("Описание модуля", page.Find("#module-description").GetAttribute("value"));
            Assert.Equal("3", page.Find("#module-order").GetAttribute("value"));
        });

        page.Find("#module-title").Input("Обновлённый модуль");
        page.Find("#module-order").Input("4");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            var request = Assert.IsType<ModuleAdminRequest>(_api.PutRequests.Single());
            Assert.Equal("Обновлённый модуль", request.Title);
            Assert.Equal(4, request.Order);
            Assert.Contains("Обновлённый модуль", page.Markup);
        });
    }

    [Fact]
    public void DeleteModule_ConfirmsAndCallsEndpoint()
    {
        _detail = Detail(Module(FirstModuleId, "Старый модуль", 1));
        _api.DeleteHandler = url =>
        {
            Assert.Equal($"api/v1/admin/modules/{FirstModuleId}", url);
            _detail = Detail();

            return Task.CompletedTask;
        };

        var page = RenderPage();
        ClickButton(page, "Удалить");
        ClickButton(page, "Удалить модуль", exact: true);

        page.WaitForAssertion(() =>
        {
            Assert.Equal($"api/v1/admin/modules/{FirstModuleId}", Assert.Single(_api.DeletedUrls));
            Assert.Contains("В курсе ещё нет модулей", page.Markup);
        });
    }

    [Fact]
    public void DeleteModule_ContentInUse_ExplainsWhatToDo()
    {
        _detail = Detail(Module(FirstModuleId, "Старый модуль", 1));
        _api.DeleteHandler = _ => Task.FromException(new ApiException(
            "Контент используется в попытках.",
            HttpStatusCode.Conflict,
            NoErrors,
            code: "content_in_use"));

        var page = RenderPage();
        ClickButton(page, "Удалить");
        ClickButton(page, "Удалить модуль", exact: true);

        page.WaitForAssertion(() =>
        {
            Assert.Contains("По урокам модуля уже есть попытки прохождения.", page.Markup);
            Assert.Contains("Старый модуль", page.Markup);
        });
    }

    private IRenderedComponent<AdminCourse> RenderPage() =>
        Render<AdminCourse>(parameters => parameters.Add(page => page.CourseId, CourseId));

    private static CourseAdminDetail Detail(params ModuleAdminSummary[] modules) =>
        DetailCore(published: false, modules);

    private static CourseAdminDetail DetailPublished(params ModuleAdminSummary[] modules) =>
        DetailCore(published: true, modules);

    private static CourseAdminDetail DetailCore(bool published, ModuleAdminSummary[] modules)
        => new(
            CourseId,
            "Английский A1",
            "Базовый курс для начинающих",
            Level: 1,
            published,
            ModuleCount: modules.Length,
            LessonCount: modules.Sum(module => module.LessonCount),
            modules);

    private static ModuleAdminSummary Module(
        Guid id,
        string title,
        int order,
        int lessons = 1)
        => new(id, CourseId, title, "Описание модуля", order, lessons);

    private static void ClickButton(
        IRenderedComponent<AdminCourse> root,
        string text,
        bool exact = false)
    {
        var button = root.FindAll("button").Single(element =>
            exact
                ? element.TextContent.Trim().Equals(text, StringComparison.Ordinal)
                : element.TextContent.Contains(text, StringComparison.Ordinal));

        button.Click();
    }
}
