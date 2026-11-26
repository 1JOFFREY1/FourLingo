namespace FourLingo.Application.Placement;

/// <summary>
/// Error codes of <c>docs/API_PERSONALIZATION.md</c> §7. The shared
/// <c>validation_error</c> is not duplicated here: malformed request fields use
/// the common model-state handling.
/// </summary>
public static class PlacementErrorCodes
{
    public const string AnswersInvalid = "placement_answers_invalid";
}