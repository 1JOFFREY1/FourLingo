namespace FourLingo.Application.Ai;

/// <summary>
/// Daily message quota of <c>docs/API_PERSONALIZATION.md</c> §6.6: 50 user
/// messages per local day, shared by all sessions. Assistant replies and opening
/// lines never count.
/// </summary>
public static class ConversationQuota
{
    public const int MessagesPerDay = 50;
}
