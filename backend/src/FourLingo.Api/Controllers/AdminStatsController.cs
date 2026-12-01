using FourLingo.Api.Filters;
using FourLingo.Application.Admin;
using FourLingo.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FourLingo.Api.Controllers;

/// <summary>
/// Admin statistics of <c>docs/API_ADMIN.md</c> §9. All three endpoints are
/// read-only; the two lists take <c>limit</c> (1..100, default 20).
/// </summary>
[Authorize(Policy = AuthorizationPolicies.Admin)]
[Route("api/v1/admin/stats")]
public sealed class AdminStatsController(IAdminStatsService admin)
    : AdminControllerBase
{
    private const int DefaultLimit = 20;

    [HttpGet("overview")]
    public async Task<IActionResult> GetOverview(CancellationToken cancellationToken)
    {
        var result = await admin.GetOverviewAsync(cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : AdminProblem(result.ErrorCode);
    }

    [HttpGet("lessons")]
    [ServiceFilter(typeof(ValidationFilter<AdminStatsQuery>))]
    public async Task<IActionResult> GetLessonStats(
        [FromQuery] AdminStatsQuery query,
        CancellationToken cancellationToken)
    {
        var result = await admin.GetLessonStatsAsync(
            query.Limit ?? DefaultLimit,
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : AdminProblem(result.ErrorCode);
    }

    [HttpGet("errors")]
    [ServiceFilter(typeof(ValidationFilter<AdminStatsQuery>))]
    public async Task<IActionResult> GetTopicErrors(
        [FromQuery] AdminStatsQuery query,
        CancellationToken cancellationToken)
    {
        var result = await admin.GetTopicErrorsAsync(
            query.Limit ?? DefaultLimit,
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : AdminProblem(result.ErrorCode);
    }
}
