namespace FourLingo.Domain.Conversations;

/// <summary>
/// Author of a stored message. The enum keeps invalid roles out of the domain;
/// the wire and database strings (<c>assistant</c>/<c>user</c>) are mapped by
/// <c>FourLingo.Application.Ai.ConversationRoles</c>, so the JSON contract does
/// not depend on enum names or on a serializer setting.
/// </summary>
public enum ConversationRole
{
    Assistant,
    User
}
