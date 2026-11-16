using System.Net.Http.Json;
using System.Text.Json;

namespace FourLingo.Web.Services;

internal static class ApiErrorReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task<ApiException> CreateAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        var message = $"Сервер вернул код {(int)response.StatusCode}";
        IReadOnlyDictionary<string, string[]> errors = new Dictionary<string, string[]>();
        string? code = null;

        if (response.Content.Headers.ContentType?.MediaType == "application/problem+json")
        {
            try
            {
                var problem = await response.Content.ReadFromJsonAsync<ApiProblemDetails>(
                    JsonOptions,
                    cancellationToken);

                if (problem is not null)
                {
                    if (!string.IsNullOrWhiteSpace(problem.Detail))
                    {
                        message = problem.Detail;
                    }
                    else if (!string.IsNullOrWhiteSpace(problem.Title))
                    {
                        message = problem.Title;
                    }

                    code = problem.Code;

                    if (problem.Errors is { Count: > 0 })
                    {
                        errors = problem.Errors;
                    }
                }
            }
            catch (JsonException)
            {
                // тело ответа не соответствует ProblemDetails — оставляем сообщение по коду
            }
        }

        return new ApiException(
            message,
            response.StatusCode,
            errors,
            code,
            response.Headers.RetryAfter?.Delta);
    }
}
