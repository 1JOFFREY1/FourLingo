using System.Net.Http.Json;
using System.Text.Json;

namespace FourLingo.Web.Services;

public class ApiClient : IApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;

    public ApiClient(HttpClient http)
    {
        _http = http;
    }

    public async Task<T?> GetJsonAsync<T>(string url, CancellationToken cancellationToken = default)
    {
        using var response = await _http.GetAsync(url, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
    }

    public async Task<string> GetStringAsync(string url, CancellationToken cancellationToken = default)
    {
        using var response = await _http.GetAsync(url, cancellationToken);
        await EnsureSuccess(response, cancellationToken);
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    private static async Task EnsureSuccess(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var message = $"Сервер вернул код {(int)response.StatusCode}";
        IReadOnlyDictionary<string, string[]> errors = new Dictionary<string, string[]>();

        if (response.Content.Headers.ContentType?.MediaType == "application/problem+json")
        {
            try
            {
                var problem = await response.Content.ReadFromJsonAsync<ApiProblemDetails>(JsonOptions, cancellationToken);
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

        throw new ApiException(message, response.StatusCode, errors);
    }
}
