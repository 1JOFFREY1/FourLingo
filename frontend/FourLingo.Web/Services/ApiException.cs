using System.Net;

namespace FourLingo.Web.Services;

public class ApiException : Exception
{
    public ApiException(
        string message,
        HttpStatusCode statusCode,
        IReadOnlyDictionary<string, string[]> errors,
        string? code = null,
        TimeSpan? retryAfter = null)
        : base(message)
    {
        StatusCode = statusCode;
        Errors = errors;
        Code = code;
        RetryAfter = retryAfter;
    }

    public HttpStatusCode StatusCode { get; }

    public IReadOnlyDictionary<string, string[]> Errors { get; }

    /// <summary>Машиночитаемый код ошибки из ProblemDetails, например `email_not_confirmed`.</summary>
    public string? Code { get; }

    /// <summary>Значение заголовка Retry-After, если сервер ограничил частоту запросов.</summary>
    public TimeSpan? RetryAfter { get; }
}
