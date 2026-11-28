using FourLingo.Api.Filters;
using FourLingo.Application.Admin;
using FourLingo.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FourLingo.Api.Controllers;

/// <summary>
/// Admin lessons of <c>docs/API_ADMIN.md</c> §5. Creation is nested under the
/// module (the parent is required); update and delete use the global lesson id.
/// The nested POST lives here so the #80b module controller stays untouched.
/// </summary>
[Authorize(Policy = AuthorizationPolicies.Admin)]
[Route("api/v1/admin/lessons")]
public sealed class AdminLessonsController(IAdminContentService admin)
    : AdminControllerBase
{
    [HttpPost("~/api/v1/admin/modules/{moduleId:guid}/lessons")]
    [ServiceFilter(typeof(ValidationFilter<CreateLessonRequest>))]
    public async Task<IActionResult> CreateLesson(
        Guid moduleId,
        [FromBody] CreateLessonRequest request,
        CancellationToken cancellationToken)
    {
        var result = await admin.CreateLessonAsync(
            moduleId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return AdminProblem(result.ErrorCode);
        }

        // §5.1: no lesson GET exists, so no Location is returned.
        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [HttpPut("{lessonId:guid}")]
    [ServiceFilter(typeof(ValidationFilter<UpdateLessonRequest>))]
    public async Task<IActionResult> UpdateLesson(
        Guid lessonId,
        [FromBody] UpdateLessonRequest request,
        CancellationToken cancellationToken)
    {
        var result = await admin.UpdateLessonAsync(
            lessonId,
            request,
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : AdminProblem(result.ErrorCode);
    }

    [HttpDelete("{lessonId:guid}")]
    public async Task<IActionResult> DeleteLesson(
        Guid lessonId,
        CancellationToken cancellationToken)
    {
        var result = await admin.DeleteLessonAsync(lessonId, cancellationToken);

        return result.Succeeded
            ? NoContent()
            : AdminProblem(result.ErrorCode);
    }
}
