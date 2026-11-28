namespace FourLingo.Application.Ai;

#pragma warning disable CA1000 // Result factories are the intended way to build this generic result type.
/// <summary>
/// Outcome of a session operation. <see cref="ErrorCode"/> is one of
/// <see cref="ConversationErrorCodes"/>; the API maps it to ProblemDetails.
/// <see cref="RetryAfterSeconds"/> is set only for
/// <c>conversation_limit_reached</c> (§6.6), so the API does not have to know
/// the user's local midnight. <see cref="UsedMessages"/> travels with the same
/// error, so the 429 detail can name the real spent count instead of repeating
/// the limit twice.
/// </summary>
public sealed record ConversationResult<T>(
    bool Succeeded,
    T? Value,
    string? ErrorCode,
    int? RetryAfterSeconds = null,
    int? UsedMessages = null)
    where T : class
{
    public static ConversationResult<T> Success(T value) => new(true, value, null);

    public static ConversationResult<T> Failure(
        string errorCode,
        int? retryAfterSeconds = null,
        int? usedMessages = null) =>
        new(false, null, errorCode, retryAfterSeconds, usedMessages);
}
#pragma warning restore CA1000
