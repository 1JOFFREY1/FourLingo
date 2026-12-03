using System.Net;

namespace FourLingo.Web.Services;

public static class ApiExceptionExtensions
{
    public static string ToRateLimitMessage(this ApiException exception)
        => exception.RetryAfter is { TotalSeconds: > 0 } retryAfter
            ? $"Слишком много запросов. Повторите через {(int)Math.Ceiling(retryAfter.TotalSeconds)} с."
            : "Слишком много запросов. Попробуйте позже.";

    /// <summary>
    /// Временная ошибка сервера/сети: сессию убивать нельзя, достаточно повтора.
    /// Один предикат для ApiClient (refresh) и AuthStateProvider (старт), чтобы
    /// transient-сбои обрабатывались одинаково и не разлогинивали пользователя.
    /// </summary>
    public static bool IsTransient(this ApiException exception)
        => (int)exception.StatusCode >= 500
            || exception.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests;
}
