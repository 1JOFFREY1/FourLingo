using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace FourLingo.Api.Errors;

public static class ApiProblemDetailsFactory
{
    public static ObjectResult Create(
        HttpContext context,
        int statusCode,
        string code,
        string detail)
    {
        return new ObjectResult(Build(context, statusCode, code, detail))
        {
            StatusCode = statusCode,
            ContentTypes = { "application/problem+json" }
        };
    }

    /// <summary>
    /// 429 of <c>docs/API_PERSONALIZATION.md</c> §6.6: the shared problem body
    /// plus <c>retryAfterSeconds</c>, and the same value in the
    /// <c>Retry-After</c> header. Kept separate so the other problem responses
    /// keep their existing shape.
    /// </summary>
    public static ObjectResult CreateWithRetryAfter(
        HttpContext context,
        int statusCode,
        string code,
        string detail,
        int retryAfterSeconds)
    {
        var problem = Build(context, statusCode, code, detail);
        problem.Type = "https://tools.ietf.org/html/rfc6585#section-4";
        problem.Title = "Слишком много запросов";
        problem.Extensions["retryAfterSeconds"] = retryAfterSeconds;

        // The response has not started yet, so the header can be set here and
        // survives the ObjectResult execution.
        context.Response.Headers.RetryAfter =
            retryAfterSeconds.ToString(CultureInfo.InvariantCulture);

        return new ObjectResult(problem)
        {
            StatusCode = statusCode,
            ContentTypes = { "application/problem+json" }
        };
    }

    public static ProblemDetails Build(
        HttpContext context,
        int statusCode,
        string code,
        string detail)
    {
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = ReasonPhrases.GetReasonPhrase(statusCode),
            Detail = detail,
            Instance = context.Request.Path
        };

        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = context.TraceIdentifier;

        return problem;
    }

    public static ObjectResult Validation(
        HttpContext context,
        IDictionary<string, string[]> errors)
    {
        var problem = new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Validation failed",
            Detail = "Один или несколько параметров заполнены неверно.",
            Instance = context.Request.Path
        };

        problem.Extensions["code"] = "validation_error";
        problem.Extensions["traceId"] = context.TraceIdentifier;

        return new BadRequestObjectResult(problem)
        {
            ContentTypes = { "application/problem+json" }
        };
    }
}
