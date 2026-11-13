namespace FourLingo.Application.Abstractions;

public sealed record OperationResult(bool Succeeded, IReadOnlyList<string> Errors)
{
    public static OperationResult Success() => new(true, []);

    public static OperationResult Failure(params string[] errors) => new(false, errors);
}
