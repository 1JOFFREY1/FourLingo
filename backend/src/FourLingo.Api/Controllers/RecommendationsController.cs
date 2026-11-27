using System.IdentityModel.Tokens.Jwt;
using FourLingo.Application.Auth;
using FourLingo.Application.Content;
using FourLingo.Application.Recommendations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FourLingo.Api.Controllers;

/// <summary>
/// Recommendations of <c>docs/API_PERSONALIZATION.md</c> §5. Every request
/// answers for the user in the token; there is no user id in the route, so
/// another learner's recommendations are not addressable.
/// </summary>
[Authorize(Policy = AuthorizationPolicies.StudentOrAdmin)]
[Route("api/v1/recommendations")]
public sealed class RecommendationsController(IRecommendationsService recommendations)
    : ApiControllerBase
{
    private const int DefaultLimit = 5;

    private const int MinLimit = 1;

    private const int MaxLimit = 20;

    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] int? limit,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        var effectiveLimit = limit ?? DefaultLimit;

        // §7: an out-of-range limit is the shared validation_error, not a
        // recommendations-specific code.
        if (effectiveLimit < MinLimit || effectiveLimit > MaxLimit)
        {
            return ApiProblem(
                StatusCodes.Status400BadRequest,
                ContentErrorCodes.ValidationError,
                $"limit должен быть в диапазоне {MinLimit}-{MaxLimit}.");
        }

        return Ok(await recommendations.GetAsync(
            userId.Value,
            effectiveLimit,
            cancellationToken));
    }

    private Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
            ? userId
            : null;
}
