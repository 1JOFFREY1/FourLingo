using System.IdentityModel.Tokens.Jwt;
using FluentValidation;
using FourLingo.Application.Auth;
using FourLingo.Application.Placement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FourLingo.Api.Controllers;

/// <summary>
/// Placement test of <c>docs/API_PERSONALIZATION.md</c> §3. One POST serves
/// both modes: no body (or <c>{}</c>) returns the questions, a body with
/// <c>answers</c> returns the scored result. The user comes from the token.
/// </summary>
[Authorize(Policy = AuthorizationPolicies.StudentOrAdmin)]
[Route("api/v1/placement-test")]
public sealed class PlacementController(
    IPlacementService placement,
    IValidator<PlacementTestRequest> validator) : ApiControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Take(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] PlacementTestRequest? request,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        if (request?.Answers is null)
        {
            return Ok(placement.GetQuestions());
        }

        // The contract requires placement_answers_invalid, not the generic
        // validation_error that ValidationFilter would emit for these semantic
        // answer checks (§3.2, §7).
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            var detail = string.Join(
                " ",
                validation.Errors
                    .Select(failure => failure.ErrorMessage)
                    .Distinct(StringComparer.Ordinal));

            return ApiProblem(
                StatusCodes.Status400BadRequest,
                PlacementErrorCodes.AnswersInvalid,
                string.IsNullOrWhiteSpace(detail)
                    ? "Ответы входного теста некорректны."
                    : detail);
        }

        return Ok(await placement.SubmitAsync(
            userId.Value,
            request.Answers,
            cancellationToken));
    }

    private Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
            ? userId
            : null;
}