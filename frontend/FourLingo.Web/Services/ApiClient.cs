using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FourLingo.Web.Services.Auth;

namespace FourLingo.Web.Services;

public class ApiClient : IApiClient, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
    };
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    private readonly HttpClient _http;
    private readonly TokenStore _tokens;
    private readonly IAuthApiClient _authApi;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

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

    public async Task<TResponse?> PostAsync<TResponse>(string url, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(() => new HttpRequestMessage(HttpMethod.Post, url), cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<TResponse>(JsonOptions, cancellationToken);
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

    public async Task<TResponse?> PutJsonAsync<TRequest, TResponse>(
        string url,
        TRequest body,
        CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            () => CreateJsonRequest(HttpMethod.Put, url, body),
            cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<TResponse>(JsonOptions, cancellationToken);
    }

    public async Task DeleteAsync(string url, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(() => new HttpRequestMessage(HttpMethod.Delete, url), cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync(
        Func<HttpRequestMessage> requestFactory,
        CancellationToken cancellationToken)
    {
        var accessToken = _tokens.AccessToken;
        var request = CreateAuthorizedRequest(requestFactory, accessToken);
        var response = await _http.SendAsync(request, cancellationToken);

        if (response.StatusCode != HttpStatusCode.Unauthorized || string.IsNullOrEmpty(accessToken))
        {
            return response;
        }

        response.Dispose();

        if (!await RefreshSessionAsync(accessToken, cancellationToken))
        {
            throw new ApiException(
                "Сессия истекла. Войдите снова.",
                HttpStatusCode.Unauthorized,
                NoErrors);
        }

        var retry = CreateAuthorizedRequest(requestFactory, _tokens.AccessToken);
        return await _http.SendAsync(retry, cancellationToken);
    }

    /// <summary>
    /// Обновляет сессию один раз для всех параллельных 401: первый запрос ротирует refresh-cookie,
    /// остальные переиспользуют новый access-токен вместо повторного refresh.
    /// </summary>
    private async Task<bool> RefreshSessionAsync(string tokenBeforeRequest, CancellationToken cancellationToken)
    {
        await _refreshLock.WaitAsync(cancellationToken);

        try
        {
            if (_tokens.AccessToken != tokenBeforeRequest)
            {
                return _tokens.AccessToken is not null;
            }

            try
            {
                var refreshed = await _authApi.TryRefreshAsync(cancellationToken);
                if (refreshed is null)
                {
                    _tokens.Set(null);
                    return false;
                }

                _tokens.Set(refreshed.AccessToken);
                return true;
            }
            catch (ApiException ex) when (ex.IsTransient())
            {
                throw;
            }
            catch (ApiException)
            {
                _tokens.Set(null);
                return false;
            }
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private static HttpRequestMessage CreateAuthorizedRequest(
        Func<HttpRequestMessage> requestFactory,
        string? accessToken)
    {
        var request = requestFactory();
        if (!string.IsNullOrEmpty(accessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return request;
    }

    private static HttpRequestMessage CreateJsonRequest<TRequest>(HttpMethod method, string url, TRequest body)
        => new(method, url)
        {
            Content = JsonContent.Create(body, options: JsonOptions)
        };

    public void Dispose()
    {
        _refreshLock.Dispose();
        GC.SuppressFinalize(this);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw await ApiErrorReader.CreateAsync(response, cancellationToken);
        }
    }
}
