namespace FourLingo.Application.Ai;

#pragma warning disable CA1000 // Result factories are the intended way to build this generic result type.
/// <summary>
/// Outcome of a session operation. <see cref="ErrorCode"/> is one of
/// <see cref="ConversationErrorCodes"/>; the API maps it to ProblemDetails.
/// </summary>
public sealed record ConversationResult<T>(
    bool Succeeded,
    T? Value,
    string? ErrorCode)
    where T : class
{
    public static ConversationResult<T> Success(T value) => new(true, value, null);

    public static ConversationResult<T> Failure(string errorCode) => new(false, null, errorCode);
}
#pragma warning restore CA1000
