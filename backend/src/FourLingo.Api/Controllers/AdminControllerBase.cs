using FourLingo.Application.Admin;
using FourLingo.Application.Content;
using Microsoft.AspNetCore.Mvc;

namespace FourLingo.Api.Controllers;

/// <summary>
/// Maps <see cref="AdminResult"/> error codes to the ProblemDetails responses of
/// <c>docs/API_ADMIN.md</c> §11. Shared by the admin controllers so the mapping
/// stays in one place.
/// </summary>
public abstract class AdminControllerBase : ApiControllerBase
{
    protected IActionResult AdminProblem(string? errorCode) => errorCode switch
    {
        ContentErrorCodes.CourseNotFound => ApiProblem(
            StatusCodes.Status404NotFound,
            ContentErrorCodes.CourseNotFound,
            "Курс не найден."),
        AdminErrorCodes.ModuleNotFound => ApiProblem(
            StatusCodes.Status404NotFound,
            AdminErrorCodes.ModuleNotFound,
            "Модуль не найден."),
        ContentErrorCodes.LessonNotFound => ApiProblem(
            StatusCodes.Status404NotFound,
            ContentErrorCodes.LessonNotFound,
            "Урок не найден."),
        ContentErrorCodes.ExerciseNotFound => ApiProblem(
            StatusCodes.Status404NotFound,
            ContentErrorCodes.ExerciseNotFound,
            "Упражнение не найдено."),
        AdminErrorCodes.TopicTagNotFound => ApiProblem(
            StatusCodes.Status404NotFound,
            AdminErrorCodes.TopicTagNotFound,
            "Тег не найден."),
        AdminErrorCodes.UserNotFound => ApiProblem(
            StatusCodes.Status404NotFound,
            AdminErrorCodes.UserNotFound,
            "Пользователь не найден."),
        AdminErrorCodes.RoleInvalid => ApiProblem(
            StatusCodes.Status400BadRequest,
            AdminErrorCodes.RoleInvalid,
            "Роль должна быть Admin или Student."),
        AdminErrorCodes.LastAdmin => ApiProblem(
            StatusCodes.Status409Conflict,
            AdminErrorCodes.LastAdmin,
            "Нельзя снять роль у последнего администратора."),
        AdminErrorCodes.OrderConflict => ApiProblem(
            StatusCodes.Status409Conflict,
            AdminErrorCodes.OrderConflict,
            "Порядок уже занят в рамках родителя."),
        AdminErrorCodes.TagCodeTaken => ApiProblem(
            StatusCodes.Status409Conflict,
            AdminErrorCodes.TagCodeTaken,
            "Код тега уже занят."),
        AdminErrorCodes.ContentInUse => ApiProblem(
            StatusCodes.Status409Conflict,
            AdminErrorCodes.ContentInUse,
            "Контент используется в попытках. Снимите курс с публикации вместо удаления."),
        ContentErrorCodes.ValidationError => ApiProblem(
            StatusCodes.Status400BadRequest,
            ContentErrorCodes.ValidationError,
            "Один или несколько параметров заполнены неверно."),
        _ => ApiProblem(
            StatusCodes.Status500InternalServerError,
            errorCode ?? AdminErrorCodes.Forbidden,
            "Не удалось выполнить админскую операцию.")
    };
}
