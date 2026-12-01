namespace FourLingo.Application.Ai;

/// <summary>
/// Provider abstraction of <c>docs/API_PERSONALIZATION.md</c> §6.1. The API
/// contract never depends on the implementation: swapping the MVP mock for a
/// real model means a new implementation and a DI line, while DTOs, routes and
/// storage stay untouched. The service only produces a reply; persisting the
/// session is the job of <see cref="IConversationSessionService"/>.
/// </summary>
public interface IConversationService
{
    Task<ConversationReply> ReplyAsync(
        ConversationRequest request,
        CancellationToken cancellationToken);
}
