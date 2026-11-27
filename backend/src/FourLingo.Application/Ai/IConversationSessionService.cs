namespace FourLingo.Application.Ai;

/// <summary>
/// Application service of <c>docs/API_PERSONALIZATION.md</c> §6. The provider
/// (<see cref="IConversationService"/>) only generates text; this service owns
/// persistence, ownership and the daily quota. Every method answers for the user
/// id taken from the token, so another learner's sessions are not addressable.
/// </summary>
public interface IConversationSessionService
{
    /// <summary>
    /// Creates a session and its opening assistant message (§6.3). An unknown or
    /// missing scenario fails with <c>conversation_scenario_invalid</c>.
    /// </summary>
    Task<ConversationResult<ConversationResponse>> CreateAsync(
        Guid userId,
        string? scenarioCode,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Stored history of §6.5 in <c>sequence</c> order. Returns <c>null</c> for a
    /// missing or foreign session. Implemented in #79b.
    /// </summary>
    Task<ConversationResponse?> GetAsync(
        Guid userId,
        Guid conversationId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends one user message and stores the assistant reply atomically (§6.4).
    /// Implemented in #79b.
    /// </summary>
    Task<ConversationResult<SendMessageResponse>> SendMessageAsync(
        Guid userId,
        Guid conversationId,
        string text,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Remaining user messages for the current local day, across all sessions
    /// (§6.6). Shared with #79b so the quota cannot be computed twice.
    /// </summary>
    Task<int> GetMessagesRemainingTodayAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
