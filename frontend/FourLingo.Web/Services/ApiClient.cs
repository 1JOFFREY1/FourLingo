using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Web.Services.Auth;

namespace FourLingo.Web.Services;

public class ApiClient : IApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    private readonly HttpClient _http;
    private readonly TokenStore _tokens;
    private readonly IAuthApiClient _authApi;

    public ApiClient(HttpClient http, TokenStore tokens, IAuthApiClient authApi)
    {
        _http = http;
        _tokens = tokens;
        _authApi = authApi;
    }

    public async Task<T?> GetJsonAsync<T>(string url, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(() => new HttpRequestMessage(HttpMethod.Get, url), cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
    }

    public async Task<string> GetStringAsync(string url, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(() => new HttpRequestMessage(HttpMethod.Get, url), cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    public async Task<TResponse?> PostJsonAsync<TRequest, TResponse>(
        string url,
        TRequest body,
        CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            () => CreateJsonRequest(HttpMethod.Post, url, body),
            cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<TResponse>(JsonOptions, cancellationToken);
    }

    public async Task PostJsonAsync<TRequest>(
        string url,
        TRequest body,
        CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            () => CreateJsonRequest(HttpMethod.Post, url, body),
            cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<TResponse?> PatchJsonAsync<TRequest, TResponse>(
        string url,
        TRequest body,
        CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            () => CreateJsonRequest(HttpMethod.Patch, url, body),
            cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<TResponse>(JsonOptions, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync(
        Func<HttpRequestMessage> requestFactory,
        CancellationToken cancellationToken)
    {
        var request = requestFactory();
        ApplyAccessToken(request);
        var response = await _http.SendAsync(request, cancellationToken);

        if (response.StatusCode != HttpStatusCode.Unauthorized || string.IsNullOrEmpty(_tokens.AccessToken))
        {
            return response;
        }

        response.Dispose();

        var refreshed = await TryRefreshAsync(cancellationToken);
        if (refreshed is null)
        {
            throw new ApiException(
                "Сессия истекла. Войдите снова.",
                HttpStatusCode.Unauthorized,
                NoErrors);
        }

        var retry = requestFactory();
        ApplyAccessToken(retry);
        return await _http.SendAsync(retry, cancellationToken);
    }

    private async Task<RefreshResponse?> TryRefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            var refreshed = await _authApi.TryRefreshAsync(cancellationToken);
            _tokens.Set(refreshed?.AccessToken);
            return refreshed;
        }
        catch (ApiException)
        {
            _tokens.Set(null);
            return null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    private void ApplyAccessToken(HttpRequestMessage request)
    {
        if (!string.IsNullOrEmpty(_tokens.AccessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _tokens.AccessToken);
        }
    }

    private static HttpRequestMessage CreateJsonRequest<TRequest>(HttpMethod method, string url, TRequest body)
        => new(method, url)
        {
            Content = JsonContent.Create(body, options: JsonOptions)
        };

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw await ApiErrorReader.CreateAsync(response, cancellationToken);
        }
    }
}
