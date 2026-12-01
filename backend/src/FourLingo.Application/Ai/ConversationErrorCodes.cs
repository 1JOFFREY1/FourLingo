namespace FourLingo.Application.Ai;

/// <summary>
/// Error codes of <c>docs/API_PERSONALIZATION.md</c> §7. The shared
/// <c>validation_error</c> is not duplicated here: malformed request fields use
/// the common model-state handling.
/// </summary>
public static class ConversationErrorCodes
{
    public const string ScenarioInvalid = "conversation_scenario_invalid";

    public const string NotFound = "conversation_not_found";

    public const string LimitReached = "conversation_limit_reached";

    public const string AiUnavailable = "ai_unavailable";
}
