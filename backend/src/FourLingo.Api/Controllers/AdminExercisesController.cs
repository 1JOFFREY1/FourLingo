using FourLingo.Api.Filters;
using FourLingo.Application.Admin;
using FourLingo.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FourLingo.Api.Controllers;

/// <summary>
/// Admin exercises of <c>docs/API_ADMIN.md</c> §6. Creation is nested under the
/// lesson; update and delete use the global exercise id. Options and tags are
/// replaced inside the exercise payload, so they have no endpoints of their own.
/// </summary>
[Authorize(Policy = AuthorizationPolicies.Admin)]
[Route("api/v1/admin/exercises")]
public sealed class AdminExercisesController(IAdminContentService admin)
    : AdminControllerBase
{
    [HttpPost("~/api/v1/admin/lessons/{lessonId:guid}/exercises")]
    [ServiceFilter(typeof(ValidationFilter<CreateExerciseRequest>))]
    public async Task<IActionResult> CreateExercise(
        Guid lessonId,
        [FromBody] CreateExerciseRequest request,
        CancellationToken cancellationToken)
    {
        var result = await admin.CreateExerciseAsync(
            lessonId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return AdminProblem(result.ErrorCode);
        }

        // §6.1: no exercise GET exists, so no Location is returned.
        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [HttpPut("{exerciseId:guid}")]
    [ServiceFilter(typeof(ValidationFilter<UpdateExerciseRequest>))]
    public async Task<IActionResult> UpdateExercise(
        Guid exerciseId,
        [FromBody] UpdateExerciseRequest request,
        CancellationToken cancellationToken)
    {
        var result = await admin.UpdateExerciseAsync(
            exerciseId,
            request,
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : AdminProblem(result.ErrorCode);
    }

    [HttpDelete("{exerciseId:guid}")]
    public async Task<IActionResult> DeleteExercise(
        Guid exerciseId,
        CancellationToken cancellationToken)
    {
        var result = await admin.DeleteExerciseAsync(
            exerciseId,
            cancellationToken);

        return result.Succeeded
            ? NoContent()
            : AdminProblem(result.ErrorCode);
    }
}
