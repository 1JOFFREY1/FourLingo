using System.IdentityModel.Tokens.Jwt;
using FourLingo.Api.Errors;
using FourLingo.Application.Ai;
using FourLingo.Application.Auth;
using FourLingo.Application.Content;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FourLingo.Api.Controllers;

/// <summary>
/// AI conversation API of <c>docs/API_PERSONALIZATION.md</c> §6. The user always
/// comes from the token, so another learner's sessions are not addressable.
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

    /// <summary>Stored history of §6.5, in <c>sequence</c> order.</summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        var conversation = await conversations.GetAsync(
            userId.Value,
            id,
            cancellationToken);

        return conversation is null
            ? ApiProblem(
                StatusCodes.Status404NotFound,
                ConversationErrorCodes.NotFound,
                "Сессия диалога не найдена.")
            : Ok(conversation);
    }

    /// <summary>Sends one user message and returns the assistant reply (§6.4).</summary>
    [HttpPost("{id:guid}/messages")]
    public async Task<IActionResult> SendMessage(
        Guid id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)]
        SendMessageRequest? request,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Unauthorized();
        }

        // §6.4: trim and the 1..500 range are an API validation rule; the
        // message-specific code is the shared validation_error.
        if (!ConversationTextRules.TryNormalize(request?.Text, out var text))
        {
            return ApiProblem(
                StatusCodes.Status400BadRequest,
                ContentErrorCodes.ValidationError,
                $"Текст сообщения должен содержать от 1 до {ConversationTextRules.MaxLength} символов.");
        }

        var result = await conversations.SendMessageAsync(
            userId.Value,
            id,
            text,
            cancellationToken);

        if (!result.Succeeded)
        {
            return ConversationProblem(
                result.ErrorCode,
                result.RetryAfterSeconds,
                result.UsedMessages);
        }

        return Ok(result.Value!);
    }

    private IActionResult ConversationProblem(
        string? errorCode,
        int? retryAfterSeconds,
        int? usedMessages) =>
        errorCode switch
        {
            ConversationErrorCodes.NotFound => ApiProblem(
                StatusCodes.Status404NotFound,
                ConversationErrorCodes.NotFound,
                "Сессия диалога не найдена."),
            ConversationErrorCodes.LimitReached =>
                ApiProblemDetailsFactory.CreateWithRetryAfter(
                    HttpContext,
                    StatusCodes.Status429TooManyRequests,
                    ConversationErrorCodes.LimitReached,
                    $"Дневной лимит сообщений исчерпан: {usedMessages ?? ConversationQuota.MessagesPerDay} из {ConversationQuota.MessagesPerDay}",
                    retryAfterSeconds ?? 1),
            ConversationErrorCodes.AiUnavailable => ApiProblem(
                StatusCodes.Status503ServiceUnavailable,
                ConversationErrorCodes.AiUnavailable,
                "Провайдер диалога недоступен."),
            ContentErrorCodes.ValidationError => ApiProblem(
                StatusCodes.Status400BadRequest,
                ContentErrorCodes.ValidationError,
                $"Текст сообщения должен содержать от 1 до {ConversationTextRules.MaxLength} символов."),
            _ => ApiProblem(
                StatusCodes.Status500InternalServerError,
                errorCode ?? "server_error",
                "Не удалось обработать сообщение.")
        };

    private Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
            ? userId
            : null;
}
