using System.IdentityModel.Tokens.Jwt;
using FourLingo.Application.Auth;
using FourLingo.Application.Content;
using FourLingo.Application.Srs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FourLingo.Api.Controllers;

/// <summary>
/// Spaced-repetition review of <c>docs/API_PERSONALIZATION.md</c> §4.4–§4.5.
/// The user always comes from the token, so another learner's cards are not
/// addressable; a foreign card answers <c>404</c>, never <c>403</c> (§7).
/// </summary>
[Authorize(Policy = AuthorizationPolicies.StudentOrAdmin)]
[Route("api/v1/srs")]
public sealed class SrsController(ISrsService srs) : ApiControllerBase
{
    private const int DefaultLimit = 20;

    private const int MinLimit = 1;

    private const int MaxLimit = 50;

    [HttpGet("due")]
    public async Task<IActionResult> GetDue(
        [FromQuery] int? limit,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        var effectiveLimit = limit ?? DefaultLimit;

        // Range validation is an API concern here: §7 asks for the shared
        // validation_error, not for an SRS-specific code (unlike grade).
        if (effectiveLimit < MinLimit || effectiveLimit > MaxLimit)
        {
            return ApiProblem(
                StatusCodes.Status400BadRequest,
                ContentErrorCodes.ValidationError,
                $"limit должен быть в диапазоне {MinLimit}-{MaxLimit}.");
        }

        return Ok(await srs.GetDueAsync(
            userId.Value,
            effectiveLimit,
            cancellationToken));
    }

    [HttpPost("{cardId:guid}/review")]
    public async Task<IActionResult> Review(
        Guid cardId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SrsReviewRequest? request,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        // A missing body is a missing grade, and §4.5 requires the SRS-specific
        // code for it rather than the generic validation_error.
        if (!SrsGradeParser.TryParse(request?.Grade, out var grade))
        {
            return ApiProblem(
                StatusCodes.Status400BadRequest,
                SrsErrorCodes.GradeInvalid,
                "grade должен быть одним из: again, hard, good, easy.");
        }

        var card = await srs.ReviewAsync(
            userId.Value,
            cardId,
            grade,
            cancellationToken);

        return card is null
            ? ApiProblem(
                StatusCodes.Status404NotFound,
                SrsErrorCodes.CardNotFound,
                "Карточка не найдена.")
            : Ok(card);
    }

    private Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
            ? userId
            : null;
}