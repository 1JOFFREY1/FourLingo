namespace FourLingo.Domain.Conversations;

/// <summary>
/// One chat session of <c>docs/API_PERSONALIZATION.md</c> §6. Only primitives are
/// stored: the domain does not reference the identity user. The scenario code is
/// fixed at creation and never changes.
/// </summary>
public sealed class Conversation
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string ScenarioCode { get; set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; set; }

    public ICollection<ConversationMessage> Messages { get; set; } =
        new List<ConversationMessage>();
}
