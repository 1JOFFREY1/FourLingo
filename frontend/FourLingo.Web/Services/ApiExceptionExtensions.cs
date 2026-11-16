namespace FourLingo.Web.Services;

public static class ApiExceptionExtensions
{
    public static string ToRateLimitMessage(this ApiException exception)
        => exception.RetryAfter is { TotalSeconds: > 0 } retryAfter
            ? $"Слишком много запросов. Повторите через {(int)Math.Ceiling(retryAfter.TotalSeconds)} с."
            : "Слишком много запросов. Попробуйте позже.";
}
