using FourLingo.Domain.Conversations;

namespace FourLingo.Application.Ai;

/// <summary>
/// One turn of the dialogue passed to the provider (§6.1). Roles and texts only:
/// the provider never sees entities, ids or the database.
/// </summary>
public sealed record ConversationHistoryEntry(ConversationRole Role, string Text);

/// <summary>
/// Provider input of §6.1. <see cref="History"/> holds at most the last 20
/// messages; <see cref="UserText"/> is <c>null</c> for the opening reply, which
/// is generated before the learner has written anything.
/// </summary>
public sealed record ConversationRequest(
    string Scenario,
    IReadOnlyList<ConversationHistoryEntry> History,
    string? UserText);

/// <summary>
/// Provider output of §6.1. <see cref="SuggestedReplies"/> is optional: the
/// creation response has no field for it yet, so the MVP mock leaves it empty.
/// </summary>
public sealed record ConversationReply(
    string Text,
    IReadOnlyList<string>? SuggestedReplies);

/// <summary>One stored message as the client sees it (§6.3).</summary>
public sealed record ConversationMessageDto(
    Guid Id,
    int Sequence,
    string Role,
    string Text,
    DateTimeOffset CreatedAtUtc);

/// <summary>
/// <c>POST /api/v1/conversations</c> and <c>GET /api/v1/conversations/{id}</c>
/// response (§6.3, §6.5). The two quota fields describe the user's daily quota,
/// not the session, so they do not reset when another session is created.
/// </summary>
public sealed record ConversationResponse(
    Guid Id,
    string Scenario,
    string Title,
    DateTimeOffset CreatedAtUtc,
    int MessageLimitPerDay,
    int MessagesRemainingToday,
    IReadOnlyList<ConversationMessageDto> Messages);

/// <summary>
/// <c>POST /api/v1/conversations/{id}/messages</c> response (§6.4). Fixed now so
/// #79b adds the endpoint without changing the service contract.
/// </summary>
public sealed record SendMessageResponse(
    ConversationMessageDto UserMessage,
    ConversationMessageDto AssistantMessage,
    int MessagesRemainingToday,
    bool LimitReached);

/// <summary>
/// <c>POST /api/v1/conversations/{id}/messages</c> request (§6.4). The text is
/// nullable on purpose: a missing or blank value must produce the shared
/// <c>validation_error</c>, not a model-binding error.
/// </summary>
public sealed record SendMessageRequest(string? Text);

/// <summary>
/// <c>POST /api/v1/conversations</c> request (§6.3). A missing scenario is
/// rejected with <c>conversation_scenario_invalid</c>, not with the generic
/// model-state error, so the property is nullable on purpose.
/// </summary>
public sealed record CreateConversationRequest(string? Scenario);
