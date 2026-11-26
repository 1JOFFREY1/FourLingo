namespace FourLingo.Application.Progress;

/// <summary>
/// Error codes of <c>docs/API_PROGRESS.md</c> §10. <c>validation_error</c> is not
/// listed here: §10 says it is reused from the shared model-state handling, so
/// a second constant would only create a drifting duplicate.
/// </summary>
public static class ProgressErrorCodes
{
    public const string DailyGoalInvalid = "daily_goal_invalid";
}
