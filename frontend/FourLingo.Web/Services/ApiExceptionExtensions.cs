namespace FourLingo.Web.Services;

public static class ApiExceptionExtensions
{
    public static string ToRateLimitMessage(this ApiException exception)
        => exception.RetryAfter is { TotalSeconds: > 0 } retryAfter
            ? $"Слишком много запросов. Повторите через {(int)Math.Ceiling(retryAfter.TotalSeconds)} с."
            : "Слишком много запросов. Попробуйте позже.";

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
