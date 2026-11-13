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
