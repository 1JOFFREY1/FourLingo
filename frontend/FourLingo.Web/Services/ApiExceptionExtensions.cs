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
    /// transient-сбои обрабатывались одинаково и не разлогинировали пользователя.
    /// </summary>
    public static bool IsTransient(this ApiException exception)
        => (int)exception.StatusCode >= 500
            || exception.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests;

    /// <summary>
    /// Тексты ошибок входного теста: docs/API_PERSONALIZATION.md §3.2.
    /// Пустой, неизвестный или повторный <c>questionId</c> — <c>placement_answers_invalid</c>.
    /// </summary>
    public static string ToPlacementMessage(this ApiException exception)
        => exception.Code switch
        {
            "placement_answers_invalid" =>
                "Сервер не принял ответы. Ответьте хотя бы на один вопрос и отправьте тест снова.",
            _ when exception.RetryAfter is not null => exception.ToRateLimitMessage(),
            _ => exception.Message
        };
}
