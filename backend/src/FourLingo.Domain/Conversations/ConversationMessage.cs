namespace FourLingo.Domain.Conversations;

/// <summary>
/// One stored message of a session. <see cref="Sequence"/> is the integer order
/// of §8 п. 8: two messages may share a timestamp, so time is not the order.
/// </summary>
public sealed class ConversationMessage
{
    public Guid Id { get; set; }

    public Guid ConversationId { get; set; }

    /// <summary>Strictly increasing within the session, starting at 1.</summary>
    public int Sequence { get; set; }

    public ConversationRole Role { get; set; }

    public string Text { get; set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; set; }

    public Conversation Conversation { get; set; } = null!;
}
