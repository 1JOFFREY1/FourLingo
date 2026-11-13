using System.Net;

namespace FourLingo.Web.Services;

public class ApiException : Exception
{
    public ApiException(string message, HttpStatusCode statusCode, IReadOnlyDictionary<string, string[]> errors)
        : base(message)
    {
        StatusCode = statusCode;
        Errors = errors;
    }

    public HttpStatusCode StatusCode { get; }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}
