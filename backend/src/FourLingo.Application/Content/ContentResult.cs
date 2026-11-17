namespace FourLingo.Application.Content;

public sealed record ContentResult<T>(
    bool Succeeded,
    T? Value,
    string? ErrorCode)
    where T : class
{
    public static ContentResult<T> Success(T value) => new(true, value, null);

    public static ContentResult<T> Failure(string errorCode) => new(false, null, errorCode);
}
