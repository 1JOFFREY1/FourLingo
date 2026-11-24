using System.IdentityModel.Tokens.Jwt;
using FourLingo.Api.Errors;
using FourLingo.Application.Auth;
using FourLingo.Application.Content;
using FourLingo.Application.Progress;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FourLingo.Api.Controllers;

/// <summary>
/// Progress and gamification API of <c>docs/API_PROGRESS.md</c> §9. Every request
/// answers for the user in the token; there is no user id in any route, so
/// another learner's progress is not addressable.
/// </summary>
[Authorize(Policy = AuthorizationPolicies.StudentOrAdmin)]
[Route("api/v1/progress")]
public sealed class ProgressController(IProgressQueryService progress)
    : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetOverview(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        return Ok(await progress.GetOverviewAsync(userId.Value, cancellationToken));
    }

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        return Ok(await progress.GetSummaryAsync(userId.Value, cancellationToken));
    }

    [HttpGet("achievements")]
    public async Task<IActionResult> GetAchievements(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        return Ok(await progress.GetAchievementsAsync(userId.Value, cancellationToken));
    }

    [HttpGet("topics")]
    public async Task<IActionResult> GetTopics(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        return Ok(await progress.GetTopicsAsync(userId.Value, cancellationToken));
    }

    [HttpPut("daily-goal")]
    public async Task<IActionResult> SetDailyGoal(
        [FromBody] SetDailyGoalRequest request,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        // Range validation is an API concern here: the code must be the
        // progress-specific daily_goal_invalid (§10), not the generic
        // validation_error of the model-state filter.
        if (!DailyGoalRules.IsValidTarget(request.TargetXp))
        {
            return ApiProblem(
                StatusCodes.Status400BadRequest,
                ProgressErrorCodes.DailyGoalInvalid,
                $"targetXp должен быть в диапазоне {DailyGoalRules.MinTargetXp}-{DailyGoalRules.MaxTargetXp}");
        }

        return Ok(await progress.SetDailyGoalAsync(
            userId.Value,
            request.TargetXp,
            cancellationToken));
    }

    private Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
            ? userId
            : null;
}
