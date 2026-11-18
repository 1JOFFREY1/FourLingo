using System.IdentityModel.Tokens.Jwt;
using FourLingo.Application.Auth;
using FourLingo.Application.Content;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FourLingo.Api.Controllers;

[Authorize(Policy = AuthorizationPolicies.StudentOrAdmin)]
[Route("api/v1/content")]
public sealed class ContentController(
    IContentCatalogService catalog,
    IContentAttemptService attempts)
    : ApiControllerBase
{
    [HttpGet("courses")]
    public async Task<IActionResult> GetCourses(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await catalog.GetCoursesAsync(userId.Value, cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : ContentProblem(result.ErrorCode);
    }

    [HttpGet("courses/{courseId:guid}")]
    public async Task<IActionResult> GetCourse(
        Guid courseId,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await catalog.GetCourseAsync(
            userId.Value,
            courseId,
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : ContentProblem(result.ErrorCode);
    }

    [HttpGet("lessons/{lessonId:guid}")]
    public async Task<IActionResult> GetLesson(
        Guid lessonId,
        CancellationToken cancellationToken)
    {
        var result = await catalog.GetLessonAsync(lessonId, cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : ContentProblem(result.ErrorCode);
    }

    [HttpPost("lessons/{lessonId:guid}/attempts")]
    public async Task<IActionResult> StartAttempt(
        Guid lessonId,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await attempts.StartAttemptAsync(
            userId.Value,
            lessonId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return ContentProblem(result.ErrorCode);
        }

        var created = result.Value!;

        return CreatedAtAction(
            nameof(GetLesson),
            new { lessonId = created.LessonId },
            created);
    }

    [HttpPost("attempts/{attemptId:guid}/answers")]
    public async Task<IActionResult> SubmitAnswer(
        Guid attemptId,
        [FromBody] SubmitAnswerRequest request,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await attempts.SubmitAnswerAsync(
            userId.Value,
            attemptId,
            request,
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : ContentProblem(result.ErrorCode);
    }

    [HttpPost("attempts/{attemptId:guid}/complete")]
    public async Task<IActionResult> CompleteAttempt(
        Guid attemptId,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        var result = await attempts.CompleteAttemptAsync(
            userId.Value,
            attemptId,
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : ContentProblem(result.ErrorCode);
    }

    private Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
            ? userId
            : null;

    private IActionResult ContentProblem(string? errorCode) => errorCode switch
    {
        ContentErrorCodes.CourseNotFound => ApiProblem(
            StatusCodes.Status404NotFound,
            ContentErrorCodes.CourseNotFound,
            "Курс не найден."),
        ContentErrorCodes.CourseNotPublished => ApiProblem(
            StatusCodes.Status404NotFound,
            ContentErrorCodes.CourseNotPublished,
            "Курс не опубликован."),
        ContentErrorCodes.LessonNotFound => ApiProblem(
            StatusCodes.Status404NotFound,
            ContentErrorCodes.LessonNotFound,
            "Урок не найден."),
        ContentErrorCodes.AttemptNotFound => ApiProblem(
            StatusCodes.Status404NotFound,
            ContentErrorCodes.AttemptNotFound,
            "Попытка не найдена."),
        ContentErrorCodes.ExerciseNotFound => ApiProblem(
            StatusCodes.Status404NotFound,
            ContentErrorCodes.ExerciseNotFound,
            "Упражнение не найдено в уроке попытки."),
        ContentErrorCodes.AnswerAlreadySubmitted => ApiProblem(
            StatusCodes.Status409Conflict,
            ContentErrorCodes.AnswerAlreadySubmitted,
            "Ответ на это упражнение уже отправлен."),
        ContentErrorCodes.AttemptAlreadyCompleted => ApiProblem(
            StatusCodes.Status409Conflict,
            ContentErrorCodes.AttemptAlreadyCompleted,
            "Попытка уже завершена."),
        ContentErrorCodes.InvalidAnswer => ApiProblem(
            StatusCodes.Status400BadRequest,
            ContentErrorCodes.InvalidAnswer,
            "Ответ не соответствует типу упражнения."),
        ContentErrorCodes.ValidationError => ApiProblem(
            StatusCodes.Status400BadRequest,
            ContentErrorCodes.ValidationError,
            "Один или несколько параметров заполнены неверно."),
        _ => ApiProblem(
            StatusCodes.Status500InternalServerError,
            errorCode ?? ContentErrorCodes.CourseNotFound,
            "Не удалось загрузить учебный контент.")
    };
}
