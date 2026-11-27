using System.IdentityModel.Tokens.Jwt;
using FourLingo.Application.Ai;
using FourLingo.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FourLingo.Api.Controllers;

/// <summary>
/// AI conversation API of <c>docs/API_PERSONALIZATION.md</c> §6. The user always
/// comes from the token, so another learner's sessions are not addressable.
/// This slice ships creation only; history and sending are #79b.
/// </summary>
[Authorize(Policy = AuthorizationPolicies.StudentOrAdmin)]
[Route("api/v1/conversations")]
public sealed class ConversationsController(IConversationSessionService conversations)
    : ApiControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)]
        CreateConversationRequest? request,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        // §6.2, §7: an unknown or missing scenario is conversation_scenario_invalid,
        // not the generic model-state validation_error.
        var result = await conversations.CreateAsync(
            userId.Value,
            request?.Scenario,
            cancellationToken);

        if (!result.Succeeded)
        {
            return ApiProblem(
                StatusCodes.Status400BadRequest,
                ConversationErrorCodes.ScenarioInvalid,
                "Неизвестный сценарий диалога.");
        }

        var created = result.Value!;

        return CreatedAtAction(
            nameof(GetById),
            new { id = created.Id },
            created);
    }

    /// <summary>
    /// Placeholder for §6.5. #79b replaces it with the stored history; it exists
    /// now only so <see cref="Create"/> can build a correct Location header.
    /// </summary>
    [HttpGet("{id:guid}")]
    public IActionResult GetById(Guid id) => Ok();

    private Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
            ? userId
            : null;
}
