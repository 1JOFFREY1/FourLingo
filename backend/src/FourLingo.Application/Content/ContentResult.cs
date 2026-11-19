namespace FourLingo.Application.Content;

#pragma warning disable CA1000 // Result factories are the intended way to build this generic result type.
public sealed record ContentResult<T>(
    bool Succeeded,
    T? Value,
    string? ErrorCode)
    where T : class
{
    public static ContentResult<T> Success(T value) => new(true, value, null);

    public static ContentResult<T> Failure(string errorCode) => new(false, null, errorCode);
}
#pragma warning restore CA1000

