using FourLingo.Domain.Conversations;

namespace FourLingo.Application.Ai;

/// <summary>
/// Wire codes of <see cref="ConversationRole"/>. The domain stores the enum, but
/// the JSON contract (§6.3–§6.5) and the database both use the lowercase
/// <c>assistant</c>/<c>user</c> strings, so the mapping lives in one place.
/// </summary>
public static class ConversationRoles
{
    public const string Assistant = "assistant";

    public const string User = "user";

    public static string ToCode(ConversationRole role) =>
        role == ConversationRole.User ? User : Assistant;

    public static ConversationRole Parse(string? code) =>
        string.Equals(code, User, StringComparison.Ordinal)
            ? ConversationRole.User
            : ConversationRole.Assistant;
}
