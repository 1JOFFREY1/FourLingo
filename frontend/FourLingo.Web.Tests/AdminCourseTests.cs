using System.Net;
using System.Text.Json;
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
    private static readonly Guid FirstLessonId = Guid.Parse("1c2d3e4f-5a60-4718-9b2c-3d4e5f6a7b80");
    private static readonly Guid SecondLessonId = Guid.Parse("2d3e4f5a-6b70-4819-8c3d-4e5f6a7b8c90");
    private static readonly Guid FirstExerciseId = Guid.Parse("3e4f5a6b-7c80-491a-9d4e-5f6a7b8c9d01");
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    private readonly FakeApiClient _api = new();
    private CourseAdminDetail _detail = Detail();
    private List<TopicTagAdmin> _tags = Tags();
    private Exception? _courseError;
    private Exception? _tagsError;

    public AdminCourseTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IApiClient>(_api);
        _api.GetJsonAsyncHandler = url =>
        {
            if (url == "api/v1/admin/tags")
            {
                return _tagsError is null
                    ? Task.FromResult<object?>(_tags)
                    : Task.FromException<object?>(_tagsError);
            }

            return _courseError is null
                ? Task.FromResult<object?>(_detail)
                : Task.FromException<object?>(_courseError);
        };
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
            Module(FirstModuleId, "Приветствие", order: 1,
                Lesson(FirstModuleId, FirstLessonId, "Hello", order: 1),
                Lesson(FirstModuleId, SecondLessonId, "Goodbye", order: 2)),
            Module(SecondModuleId, "Знакомство", order: 2,
                Lesson(SecondModuleId, Guid.NewGuid(), "Introduce", order: 1)));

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
    public void AdminCourse_ListsLessonsAndExpandsExercises()
    {
        _detail = Detail(
            Module(FirstModuleId, "Приветствие", 1,
                Lesson(FirstModuleId, FirstLessonId, "Hello", 1, "Теория приветствия",
                    Exercise(FirstLessonId, FirstExerciseId, 1, "choice", "Как поздороваться утром?",
                        null, ["greetings"],
                        Option(1, "Good morning", true),
                        Option(2, "Good night", false))),
                Lesson(FirstModuleId, SecondLessonId, "Goodbye", 2, theory: string.Empty)));

        var page = RenderPage();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Урок 1", page.Markup);
            Assert.Contains("Hello", page.Markup);
            Assert.Contains("Есть теория", page.Markup);
            Assert.Contains("Урок 2", page.Markup);
            Assert.Contains("Без теории", page.Markup);
            Assert.Contains("Упражнения (1)", page.Markup);
            Assert.DoesNotContain("Выбор варианта", page.Markup);
        });

        ClickButton(page, "Упражнения (1)");

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Выбор варианта", page.Markup);
            Assert.Contains("Как поздороваться утром?", page.Markup);
            Assert.Contains("greetings", page.Markup);
            Assert.Contains("Новое упражнение", page.Markup);
            Assert.Contains("Свернуть упражнения", page.Markup);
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

        page.WaitForAssertion(() =>
        {
            Assert.Contains("В курсе ещё нет модулей", page.Markup);
            Assert.Contains("уроки и упражнения", page.Markup);
        });
    }

    [Fact]
    public void AdminCourse_MissingCourse_ShowsNotFound()
    {
        _courseError = new ApiException(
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
        _courseError = new ApiException(
            "Сервер вернул код 500",
            HttpStatusCode.InternalServerError,
            NoErrors);

        var page = RenderPage();

        page.WaitForAssertion(() => Assert.Contains("Не удалось загрузить курс", page.Markup));

        _detail = Detail(Module(FirstModuleId, "Приветствие", 1));
        _courseError = null;
        ClickButton(page, "Повторить");

        page.WaitForAssertion(() => Assert.Contains("Приветствие", page.Markup));
    }

    [Fact]
    public void AdminCourse_TagsLoadFailure_KeepsCourseAvailable()
    {
        _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
            Lesson(FirstModuleId, FirstLessonId, "Hello", 1)));
        _tagsError = new ApiException(
            "Сервер вернул код 500",
            HttpStatusCode.InternalServerError,
            NoErrors);

        var page = RenderPage();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Приветствие", page.Markup);
            Assert.Contains("Темы не загрузились", page.Markup);
        });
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

            _detail = Detail(Module(FirstModuleId, request.Title!, request.Order));

            return Task.FromResult<object?>(new ModuleAdminSummary(
                FirstModuleId, CourseId, request.Title!, request.Description!, request.Order, 0));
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
        _detail = Detail(Module(SecondModuleId, "Старый модуль", order: 3));
        _api.PutJsonHandler = (url, body) =>
        {
            Assert.Equal($"api/v1/admin/modules/{SecondModuleId}", url);
            var request = Assert.IsType<ModuleAdminRequest>(body);

            _detail = Detail(Module(SecondModuleId, request.Title!, request.Order));

            return Task.FromResult<object?>(new ModuleAdminSummary(
                SecondModuleId, CourseId, request.Title!, request.Description!, request.Order, 0));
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
        ClickButton(page, "Удалить", exact: true);
        ClickDialogButton(page, "Удалить модуль");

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
        ClickButton(page, "Удалить", exact: true);
        ClickDialogButton(page, "Удалить модуль");

        page.WaitForAssertion(() =>
        {
            Assert.Contains("По урокам модуля уже есть попытки прохождения.", page.Markup);
            Assert.Contains("Старый модуль", page.Markup);
        });
    }

    [Fact]
    public void CreateLesson_PostsToModuleAndReloadsTree()
    {
        _detail = Detail(Module(FirstModuleId, "Приветствие", 1));
        _api.PostJsonHandler = (url, body) =>
        {
            Assert.Equal($"api/v1/admin/modules/{FirstModuleId}/lessons", url);
            var request = Assert.IsType<LessonAdminRequest>(body);
            Assert.Equal("Новый урок", request.Title);
            Assert.Equal(2, request.Order);
            Assert.Equal("Теория", request.Theory);

            _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
                Lesson(FirstModuleId, FirstLessonId, request.Title!, request.Order, request.Theory!)));

            return Task.FromResult<object?>(new LessonAdminSummary(
                FirstLessonId, FirstModuleId, request.Title!, request.Order, request.Theory!, 0));
        };

        var page = RenderPage();
        ClickButton(page, "Новый урок");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#lesson-title")));
        page.Find("#lesson-title").Input("  Новый урок  ");
        page.Find("#lesson-order").Input("2");
        page.Find("#lesson-theory").Input("Теория");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            var request = Assert.IsType<LessonAdminRequest>(_api.PostedRequests.Single());
            Assert.Equal("Новый урок", request.Title);
            Assert.Equal(2, request.Order);
            Assert.Contains("Новый урок", page.Markup);
            Assert.Contains("Есть теория", page.Markup);
        });
    }

    [Fact]
    public void CreateLesson_EmptyTitle_IsRejectedOnClient()
    {
        _detail = Detail(Module(FirstModuleId, "Приветствие", 1));
        var page = RenderPage();

        ClickButton(page, "Новый урок");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#lesson-title")));
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Укажите название урока.", page.Markup));
        Assert.Empty(_api.PostedUrls);
    }

    [Fact]
    public void CreateLesson_OrderConflict_ShowsErrorAtOrderField()
    {
        _detail = Detail(Module(FirstModuleId, "Приветствие", 1));
        _api.PostJsonHandler = (_, _) => Task.FromException<object?>(new ApiException(
            "Порядок уже занят.",
            HttpStatusCode.Conflict,
            NoErrors,
            code: "order_conflict"));

        var page = RenderPage();
        ClickButton(page, "Новый урок");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#lesson-title")));
        page.Find("#lesson-title").Input("Урок");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Такой порядок уже занят. Выберите свободный номер.", page.Markup);
            Assert.Equal("true", page.Find("#lesson-order").GetAttribute("aria-invalid"));
        });
    }

    [Fact]
    public void EditLesson_PrefillsAndPutsUpdatedLesson()
    {
        _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
            Lesson(FirstModuleId, FirstLessonId, "Старый урок", 3, "Старая теория")));
        _api.PutJsonHandler = (url, body) =>
        {
            Assert.Equal($"api/v1/admin/lessons/{FirstLessonId}", url);
            var request = Assert.IsType<LessonAdminRequest>(body);

            _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
                Lesson(FirstModuleId, FirstLessonId, request.Title!, request.Order, request.Theory!)));

            return Task.FromResult<object?>(new LessonAdminSummary(
                FirstLessonId, FirstModuleId, request.Title!, request.Order, request.Theory!, 0));
        };

        var page = RenderPage();
        ClickButton(page, "Изменить урок");
        page.WaitForAssertion(() =>
        {
            Assert.Equal("Старый урок", page.Find("#lesson-title").GetAttribute("value"));
            Assert.Equal("3", page.Find("#lesson-order").GetAttribute("value"));
            Assert.Equal("Старая теория", page.Find("#lesson-theory").GetAttribute("value"));
        });

        page.Find("#lesson-title").Input("Обновлённый урок");
        page.Find("#lesson-order").Input("4");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            var request = Assert.IsType<LessonAdminRequest>(_api.PutRequests.Single());
            Assert.Equal("Обновлённый урок", request.Title);
            Assert.Equal(4, request.Order);
            Assert.Contains("Обновлённый урок", page.Markup);
        });
    }

    [Fact]
    public void DeleteLesson_ContentInUse_ExplainsWhatToDo()
    {
        _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
            Lesson(FirstModuleId, FirstLessonId, "Старый урок", 1)));
        _api.DeleteHandler = _ => Task.FromException(new ApiException(
            "Контент используется в попытках.",
            HttpStatusCode.Conflict,
            NoErrors,
            code: "content_in_use"));

        var page = RenderPage();
        ClickButton(page, "Удалить урок");
        ClickDialogButton(page, "Удалить урок");

        page.WaitForAssertion(() =>
        {
            Assert.Contains("По уроку уже есть попытки прохождения.", page.Markup);
            Assert.Contains("Старый урок", page.Markup);
        });
    }

    [Fact]
    public void CreateExercise_Choice_PostsOptionsAndAnswerKeyNull()
    {
        _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
            Lesson(FirstModuleId, FirstLessonId, "Hello", 1)));
        _api.PostJsonHandler = (url, body) =>
        {
            Assert.Equal($"api/v1/admin/lessons/{FirstLessonId}/exercises", url);
            var request = Assert.IsType<ExerciseAdminRequest>(body);
            Assert.Equal(1, request.Order);
            Assert.Equal("choice", request.Type);
            Assert.Equal("Как поздороваться утром?", request.Prompt);
            Assert.Null(request.AnswerKeyJson);
            Assert.NotNull(request.Options);
            Assert.Equal(2, request.Options!.Count);
            Assert.Single(request.Options, option => option.IsCorrect);
            Assert.Equal(["Good morning", "Good night"], request.Options.Select(option => option.Text));

            var created = Exercise(FirstLessonId, FirstExerciseId, request.Order, request.Type!, request.Prompt!,
                null, [],
                Option(1, "Good morning", true),
                Option(2, "Good night", false));

            _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
                Lesson(FirstModuleId, FirstLessonId, "Hello", 1, "Теория", created)));

            return Task.FromResult<object?>(created);
        };

        var page = RenderPage();
        ClickButton(page, "Упражнения (0)");
        ClickButton(page, "Новое упражнение");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#exercise-prompt")));

        page.Find("#exercise-prompt").Input("Как поздороваться утром?");
        page.Find("#option-0-text").Input("Good morning");
        page.Find("#option-1-text").Input("Good night");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Как поздороваться утром?", page.Markup);
            Assert.Contains("Выбор варианта", page.Markup);
            Assert.Contains("Без темы", page.Markup);
        });
    }

    [Fact]
    public void CreateExercise_ChoiceRejectsEmptyOptionText()
    {
        _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
            Lesson(FirstModuleId, FirstLessonId, "Hello", 1)));
        var page = RenderPage();
        ClickButton(page, "Упражнения (0)");
        ClickButton(page, "Новое упражнение");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#exercise-prompt")));

        page.Find("#exercise-prompt").Input("Задание");
        page.Find("#option-0-text").Input("Good morning");
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Заполните текст варианта 2.", page.Markup));
        Assert.Empty(_api.PostedUrls);
    }

    [Fact]
    public void CreateExercise_Translation_BuildsJsonArray()
    {
        _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
            Lesson(FirstModuleId, FirstLessonId, "Hello", 1)));
        _api.PostJsonHandler = (_, body) =>
        {
            var request = Assert.IsType<ExerciseAdminRequest>(body);
            Assert.Equal("translation", request.Type);
            Assert.Empty(request.Options!);

            var answers = JsonSerializer.Deserialize<string[]>(request.AnswerKeyJson!);
            Assert.Equal(["hello", "good morning"], answers!);

            var created = Exercise(FirstLessonId, FirstExerciseId, request.Order, request.Type!, request.Prompt!,
                request.AnswerKeyJson);
            _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
                Lesson(FirstModuleId, FirstLessonId, "Hello", 1, "Теория", created)));

            return Task.FromResult<object?>(created);
        };

        var page = RenderPage();
        ClickButton(page, "Упражнения (0)");
        ClickButton(page, "Новое упражнение");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#exercise-prompt")));

        page.Find("#exercise-type").Change("translation");
        page.Find("#exercise-prompt").Input("Переведите: Здравствуйте");
        page.Find("#exercise-answers").Input("hello\ngood morning");
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Перевод", page.Markup));
    }

    [Fact]
    public void CreateExercise_Matching_BuildsJsonObject()
    {
        _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
            Lesson(FirstModuleId, FirstLessonId, "Hello", 1)));
        _api.PostJsonHandler = (_, body) =>
        {
            var request = Assert.IsType<ExerciseAdminRequest>(body);
            Assert.Equal("matching", request.Type);

            var pairs = JsonSerializer.Deserialize<Dictionary<string, string>>(request.AnswerKeyJson!);
            Assert.NotNull(pairs);
            Assert.Equal("привет", pairs!["hello"]);
            Assert.Equal("пока", pairs["goodbye"]);

            var created = Exercise(FirstLessonId, FirstExerciseId, request.Order, request.Type!, request.Prompt!,
                request.AnswerKeyJson);
            _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
                Lesson(FirstModuleId, FirstLessonId, "Hello", 1, "Теория", created)));

            return Task.FromResult<object?>(created);
        };

        var page = RenderPage();
        ClickButton(page, "Упражнения (0)");
        ClickButton(page, "Новое упражнение");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#exercise-prompt")));

        page.Find("#exercise-type").Change("matching");
        page.Find("#exercise-prompt").Input("Сопоставьте фразы и перевод");
        page.Find("#matching-0-key").Input("hello");
        page.Find("#matching-0-value").Input("привет");
        page.Find("#matching-1-key").Input("goodbye");
        page.Find("#matching-1-value").Input("пока");
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Сопоставление", page.Markup));
    }

    [Fact]
    public void CreateExercise_SelectedTagsAreSentAndWarningClears()
    {
        _tags =
        [
            new TopicTagAdmin(Guid.NewGuid(), "greetings", "Приветствия", 12),
            new TopicTagAdmin(Guid.NewGuid(), "polite_forms", "Вежливые формы", 5)
        ];

        _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
            Lesson(FirstModuleId, FirstLessonId, "Hello", 1)));
        _api.PostJsonHandler = (_, body) =>
        {
            var request = Assert.IsType<ExerciseAdminRequest>(body);
            Assert.Equal(["greetings"], request.TagCodes);

            var created = Exercise(FirstLessonId, FirstExerciseId, request.Order, request.Type!, request.Prompt!,
                null, ["greetings"],
                Option(1, "Good morning", true),
                Option(2, "Good night", false));
            _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
                Lesson(FirstModuleId, FirstLessonId, "Hello", 1, "Теория", created)));

            return Task.FromResult<object?>(created);
        };

        var page = RenderPage();
        ClickButton(page, "Упражнения (0)");
        ClickButton(page, "Новое упражнение");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#tag-greetings")));

        Assert.Contains("Без темы упражнение не попадёт в SRS", page.Markup);

        page.Find("#exercise-prompt").Input("Как поздороваться утром?");
        page.Find("#option-0-text").Input("Good morning");
        page.Find("#option-1-text").Input("Good night");
        page.Find("#tag-greetings").Change(true);

        page.WaitForAssertion(() =>
            Assert.DoesNotContain("Без темы упражнение не попадёт в SRS", page.Markup));

        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("greetings", page.Markup);
            Assert.DoesNotContain("Без темы", page.Markup);
        });
    }

    [Fact]
    public void CreateExercise_UnknownTag_ShowsErrorNearTags()
    {
        _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
            Lesson(FirstModuleId, FirstLessonId, "Hello", 1)));
        _api.PostJsonHandler = (_, _) => Task.FromException<object?>(new ApiException(
            "Тег не найден.",
            HttpStatusCode.NotFound,
            NoErrors,
            code: "topic_tag_not_found"));

        var page = RenderPage();
        ClickButton(page, "Упражнения (0)");
        ClickButton(page, "Новое упражнение");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#tag-greetings")));

        page.Find("#exercise-prompt").Input("Задание");
        page.Find("#option-0-text").Input("Good morning");
        page.Find("#option-1-text").Input("Good night");
        page.Find("#tag-greetings").Change(true);
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Такой темы больше нет.", page.Markup);
            Assert.NotNull(page.Find("#exercise-prompt"));
        });
    }

    [Fact]
    public void CreateExercise_TagsUnavailable_ShowsWarningButKeepsForm()
    {
        _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
            Lesson(FirstModuleId, FirstLessonId, "Hello", 1)));
        _tagsError = new ApiException(
            "Сервер вернул код 500",
            HttpStatusCode.InternalServerError,
            NoErrors);

        var page = RenderPage();
        ClickButton(page, "Упражнения (0)");
        ClickButton(page, "Новое упражнение");

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Список тем не загрузился", page.Markup);
            Assert.NotNull(page.Find("#exercise-prompt"));
        });
    }

    [Fact]
    public void EditExercise_PrefillsAndPutsFullReplacement()
    {
        var exercise = Exercise(FirstLessonId, FirstExerciseId, 2, "choice", "Старое задание",
            null, ["greetings"],
            Option(1, "Good morning", true),
            Option(2, "Good night", false));

        _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
            Lesson(FirstModuleId, FirstLessonId, "Hello", 1, "Теория", exercise)));

        _api.PutJsonHandler = (url, body) =>
        {
            Assert.Equal($"api/v1/admin/exercises/{FirstExerciseId}", url);
            var request = Assert.IsType<ExerciseAdminRequest>(body);
            Assert.Equal("Обновлённое задание", request.Prompt);
            Assert.Equal(["greetings"], request.TagCodes);
            Assert.Equal(2, request.Options!.Count);

            var updated = Exercise(FirstLessonId, FirstExerciseId, request.Order, request.Type!, request.Prompt!,
                null, ["greetings"],
                Option(1, "Good morning", true),
                Option(2, "Good night", false));
            _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
                Lesson(FirstModuleId, FirstLessonId, "Hello", 1, "Теория", updated)));

            return Task.FromResult<object?>(updated);
        };

        var page = RenderPage();
        ClickButton(page, "Упражнения (1)");
        ClickButton(page, "Изменить упражнение");
        page.WaitForAssertion(() =>
        {
            Assert.Equal("Старое задание", page.Find("#exercise-prompt").GetAttribute("value"));
            Assert.Equal("2", page.Find("#exercise-order").GetAttribute("value"));
            Assert.Equal("Good morning", page.Find("#option-0-text").GetAttribute("value"));
            Assert.Equal("Good night", page.Find("#option-1-text").GetAttribute("value"));
            Assert.True(page.Find("#tag-greetings").HasAttribute("checked"));
        });

        page.Find("#exercise-prompt").Input("Обновлённое задание");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Обновлённое задание", page.Markup);
            Assert.Single(_api.PutRequests);
        });
    }

    [Fact]
    public void DeleteExercise_ContentInUse_ExplainsWhatToDo()
    {
        _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
            Lesson(FirstModuleId, FirstLessonId, "Hello", 1, "Теория",
                Exercise(FirstLessonId, FirstExerciseId, 1, "translation", "Переведите: Hello"))));

        _api.DeleteHandler = _ => Task.FromException(new ApiException(
            "Контент используется в ответах.",
            HttpStatusCode.Conflict,
            NoErrors,
            code: "content_in_use"));

        var page = RenderPage();
        ClickButton(page, "Упражнения (1)");
        ClickButton(page, "Удалить упражнение");
        ClickDialogButton(page, "Удалить упражнение");

        page.WaitForAssertion(() =>
        {
            Assert.Contains("На упражнение уже есть ответы учеников.", page.Markup);
            Assert.Contains("SRS-карточки", page.Markup);
        });
    }

    [Fact]
    public void CreateExercise_OrderConflict_ShowsErrorAtOrderField()
    {
        _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
            Lesson(FirstModuleId, FirstLessonId, "Hello", 1)));
        _api.PostJsonHandler = (_, _) => Task.FromException<object?>(new ApiException(
            "Порядок уже занят.",
            HttpStatusCode.Conflict,
            NoErrors,
            code: "order_conflict"));

        var page = RenderPage();
        ClickButton(page, "Упражнения (0)");
        ClickButton(page, "Новое упражнение");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#exercise-prompt")));

        page.Find("#exercise-prompt").Input("Задание");
        page.Find("#option-0-text").Input("Good morning");
        page.Find("#option-1-text").Input("Good night");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Такой порядок уже занят. Выберите свободный номер.", page.Markup);
            Assert.Equal("true", page.Find("#exercise-order").GetAttribute("aria-invalid"));
        });
    }

    [Fact]
    public void DeleteLesson_ConfirmsAndReloadsModule()
    {
        _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
            Lesson(FirstModuleId, FirstLessonId, "Старый урок", 1)));
        _api.DeleteHandler = url =>
        {
            Assert.Equal($"api/v1/admin/lessons/{FirstLessonId}", url);
            _detail = Detail(Module(FirstModuleId, "Приветствие", 1));

            return Task.CompletedTask;
        };

        var page = RenderPage();
        ClickButton(page, "Удалить урок");
        ClickDialogButton(page, "Удалить урок");

        page.WaitForAssertion(() =>
        {
            Assert.Equal($"api/v1/admin/lessons/{FirstLessonId}", Assert.Single(_api.DeletedUrls));
            Assert.Contains("В модуле ещё нет уроков", page.Markup);
            Assert.DoesNotContain("Старый урок", page.Markup);
        });
    }

    [Fact]
    public void DeleteExercise_ConfirmsAndReloadsLesson()
    {
        _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
            Lesson(FirstModuleId, FirstLessonId, "Hello", 1, "Теория",
                Exercise(FirstLessonId, FirstExerciseId, 1, "translation", "Переведите: Hello"))));
        _api.DeleteHandler = url =>
        {
            Assert.Equal($"api/v1/admin/exercises/{FirstExerciseId}", url);
            _detail = Detail(Module(FirstModuleId, "Приветствие", 1,
                Lesson(FirstModuleId, FirstLessonId, "Hello", 1, "Теория")));

            return Task.CompletedTask;
        };

        var page = RenderPage();
        ClickButton(page, "Упражнения (1)");
        ClickButton(page, "Удалить упражнение");
        ClickDialogButton(page, "Удалить упражнение");

        page.WaitForAssertion(() =>
        {
            Assert.Equal($"api/v1/admin/exercises/{FirstExerciseId}", Assert.Single(_api.DeletedUrls));
            Assert.Contains("В уроке ещё нет упражнений", page.Markup);
        });
    }

    private IRenderedComponent<AdminCourse> RenderPage() =>
        Render<AdminCourse>(parameters => parameters.Add(page => page.CourseId, CourseId));

    private static CourseAdminDetail Detail(params ModuleAdminDetail[] modules) =>
        DetailCore(published: false, modules);

    private static CourseAdminDetail DetailPublished(params ModuleAdminDetail[] modules) =>
        DetailCore(published: true, modules);

    private static CourseAdminDetail DetailCore(bool published, ModuleAdminDetail[] modules)
        => new(
            CourseId,
            "Английский A1",
            "Базовый курс для начинающих",
            Level: 1,
            published,
            ModuleCount: modules.Length,
            LessonCount: modules.Sum(module => module.LessonCount),
            modules);

    private static ModuleAdminDetail Module(
        Guid id,
        string title,
        int order,
        params LessonAdminDetail[] lessons)
        => new(id, CourseId, title, "Описание модуля", order, lessons.Length, lessons);

    private static LessonAdminDetail Lesson(
        Guid moduleId,
        Guid id,
        string title,
        int order,
        string theory = "Теория урока",
        params ExerciseAdmin[] exercises)
        => new(id, moduleId, title, order, theory, exercises.Length, exercises);

    private static ExerciseAdmin Exercise(
        Guid lessonId,
        Guid id,
        int order,
        string type,
        string prompt,
        string? answerKeyJson = null,
        string[]? tagCodes = null,
        params ExerciseOptionAdmin[] options)
        => new(id, lessonId, order, type, prompt, answerKeyJson, tagCodes ?? [], options);

    private static ExerciseOptionAdmin Option(int order, string text, bool isCorrect)
        => new(Guid.NewGuid(), order, text, isCorrect);

    private static List<TopicTagAdmin> Tags() =>
    [
        new TopicTagAdmin(Guid.NewGuid(), "greetings", "Приветствия", 12),
        new TopicTagAdmin(Guid.NewGuid(), "polite_forms", "Вежливые формы", 5)
    ];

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

    private static void ClickDialogButton(IRenderedComponent<AdminCourse> root, string text)
    {
        var button = root.FindAll(".fl-dialog__footer button")
            .Single(element => element.TextContent.Contains(text, StringComparison.Ordinal));

        button.Click();
    }
}
