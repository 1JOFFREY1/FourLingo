using FourLingo.Api.Filters;
using FourLingo.Application.Admin;
using FourLingo.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FourLingo.Api.Controllers;

/// <summary>
/// Module update and delete of <c>docs/API_ADMIN.md</c> §4.2–§4.3. They live in a
/// separate controller because the route is the global module id, not the
/// nested course path used for creation.
/// </summary>
[Authorize(Policy = AuthorizationPolicies.Admin)]
[Route("api/v1/admin/modules")]
public sealed class AdminModulesController(IAdminContentService admin)
    : AdminControllerBase
{
    [HttpPut("{moduleId:guid}")]
    [ServiceFilter(typeof(ValidationFilter<UpdateModuleRequest>))]
    public async Task<IActionResult> UpdateModule(
        Guid moduleId,
        [FromBody] UpdateModuleRequest request,
        CancellationToken cancellationToken)
    {
        var result = await admin.UpdateModuleAsync(
            moduleId,
            request,
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : AdminProblem(result.ErrorCode);
    }

    [HttpDelete("{moduleId:guid}")]
    public async Task<IActionResult> DeleteModule(
        Guid moduleId,
        CancellationToken cancellationToken)
    {
        var result = await admin.DeleteModuleAsync(moduleId, cancellationToken);

        return result.Succeeded
            ? NoContent()
            : AdminProblem(result.ErrorCode);
    }
}
