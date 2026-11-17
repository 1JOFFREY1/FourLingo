using System.IdentityModel.Tokens.Jwt;
using FourLingo.Application.Auth;
using FourLingo.Application.Content;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FourLingo.Api.Controllers;

[Authorize(Policy = AuthorizationPolicies.StudentOrAdmin)]
[Route("api/v1/content")]
public sealed class ContentController(IContentCatalogService catalog)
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
        _ => ApiProblem(
            StatusCodes.Status500InternalServerError,
            errorCode ?? ContentErrorCodes.CourseNotFound,
            "Не удалось загрузить учебный контент.")
    };
}
