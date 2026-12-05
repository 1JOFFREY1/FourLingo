namespace FourLingo.Application.Admin;

#pragma warning disable CA1000 // Result factories are the intended way to build these result types.

/// <summary>Result of an admin operation that returns no body (delete).</summary>
public sealed record AdminResult(
    bool Succeeded,
    string? ErrorCode)
{
    public static AdminResult Success() => new(true, null);

    public static AdminResult Failure(string errorCode) => new(false, errorCode);
}

/// <summary>
/// Result of an admin operation that returns a resource, mirroring
/// <see cref="Content.ContentResult{T}"/> so controllers map errors the same way.
/// </summary>
public sealed record AdminResult<T>(
    bool Succeeded,
    T? Value,
    string? ErrorCode)
    where T : class
{
    public static AdminResult<T> Success(T value) => new(true, value, null);

    public static AdminResult<T> Failure(string errorCode) => new(false, null, errorCode);
}

#pragma warning restore CA1000
