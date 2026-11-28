using FourLingo.Api.Filters;
using FourLingo.Application.Admin;
using FourLingo.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FourLingo.Api.Controllers;

/// <summary>
/// Admin courses of <c>docs/API_ADMIN.md</c> §3 and nested module creation of
/// §4.1. The whole controller is Admin-only; a Student gets 403 forbidden from
/// <see cref="Authorization.AdminAuthorizationResultHandler"/>.
/// </summary>
[Authorize(Policy = AuthorizationPolicies.Admin)]
[Route("api/v1/admin/courses")]
public sealed class AdminCoursesController(IAdminContentService admin)
    : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetCourses(CancellationToken cancellationToken)
    {
        var result = await admin.GetCoursesAsync(cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : AdminProblem(result.ErrorCode);
    }

    [HttpGet("{courseId:guid}")]
    public async Task<IActionResult> GetCourse(
        Guid courseId,
        CancellationToken cancellationToken)
    {
        var result = await admin.GetCourseAsync(courseId, cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : AdminProblem(result.ErrorCode);
    }

    [HttpPost]
    [ServiceFilter(typeof(ValidationFilter<CreateCourseRequest>))]
    public async Task<IActionResult> CreateCourse(
        [FromBody] CreateCourseRequest request,
        CancellationToken cancellationToken)
    {
        var result = await admin.CreateCourseAsync(request, cancellationToken);

        if (!result.Succeeded)
        {
            return AdminProblem(result.ErrorCode);
        }

        var created = result.Value!;

        // §3.3: Location points at the admin course detail, the only GET of a
        // created resource in this slice.
        return CreatedAtAction(
            nameof(GetCourse),
            new { courseId = created.Id },
            created);
    }

    [HttpPut("{courseId:guid}")]
    [ServiceFilter(typeof(ValidationFilter<UpdateCourseRequest>))]
    public async Task<IActionResult> UpdateCourse(
        Guid courseId,
        [FromBody] UpdateCourseRequest request,
        CancellationToken cancellationToken)
    {
        var result = await admin.UpdateCourseAsync(
            courseId,
            request,
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : AdminProblem(result.ErrorCode);
    }

    [HttpDelete("{courseId:guid}")]
    public async Task<IActionResult> DeleteCourse(
        Guid courseId,
        CancellationToken cancellationToken)
    {
        var result = await admin.DeleteCourseAsync(courseId, cancellationToken);

        return result.Succeeded
            ? NoContent()
            : AdminProblem(result.ErrorCode);
    }

    [HttpPatch("{courseId:guid}/publication")]
    [ServiceFilter(typeof(ValidationFilter<SetPublicationRequest>))]
    public async Task<IActionResult> SetPublication(
        Guid courseId,
        [FromBody] SetPublicationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await admin.SetPublicationAsync(
            courseId,
            request.IsPublished!.Value,
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : AdminProblem(result.ErrorCode);
    }

    [HttpPost("{courseId:guid}/modules")]
    [ServiceFilter(typeof(ValidationFilter<CreateModuleRequest>))]
    public async Task<IActionResult> CreateModule(
        Guid courseId,
        [FromBody] CreateModuleRequest request,
        CancellationToken cancellationToken)
    {
        var result = await admin.CreateModuleAsync(
            courseId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return AdminProblem(result.ErrorCode);
        }

        // §4.1: no module GET exists, so no Location is returned.
        return StatusCode(StatusCodes.Status201Created, result.Value);
    }
}
