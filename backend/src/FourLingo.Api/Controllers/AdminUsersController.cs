using FourLingo.Api.Filters;
using FourLingo.Application.Admin;
using FourLingo.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FourLingo.Api.Controllers;

/// <summary>
/// Admin users and roles of <c>docs/API_ADMIN.md</c> §8. The list is paginated
/// per §1.1; the role change is the only write of this slice.
/// </summary>
[Authorize(Policy = AuthorizationPolicies.Admin)]
[Route("api/v1/admin/users")]
public sealed class AdminUsersController(IAdminUserService admin)
    : AdminControllerBase
{
    [HttpGet]
    [ServiceFilter(typeof(ValidationFilter<AdminUsersQuery>))]
    public async Task<IActionResult> GetUsers(
        [FromQuery] AdminUsersQuery query,
        CancellationToken cancellationToken)
    {
        var result = await admin.GetUsersAsync(
            query.Page ?? 1,
            query.PageSize ?? 20,
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : AdminProblem(result.ErrorCode);
    }

    [HttpGet("{userId:guid}")]
    public async Task<IActionResult> GetUser(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var result = await admin.GetUserAsync(userId, cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : AdminProblem(result.ErrorCode);
    }

    [HttpPatch("{userId:guid}/role")]
    public async Task<IActionResult> SetRole(
        Guid userId,
        [FromBody] SetUserRoleRequest request,
        CancellationToken cancellationToken)
    {
        var result = await admin.SetRoleAsync(
            userId,
            request.Role,
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : AdminProblem(result.ErrorCode);
    }
}
