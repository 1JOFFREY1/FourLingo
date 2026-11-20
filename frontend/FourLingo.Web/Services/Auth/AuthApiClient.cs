using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace FourLingo.Web.Services.Auth;

public sealed class AuthApiClient : IAuthApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly TokenStore _tokens;

    public AuthApiClient(HttpClient http, TokenStore tokens)
    {
        _http = http;
        _tokens = tokens;
    }

    public Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
        => PostJsonAsync<LoginRequest, LoginResponse>("api/v1/auth/login", request, cancellationToken);

    public Task<RegisterResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
        => PostJsonAsync<RegisterRequest, RegisterResponse>("api/v1/auth/register", request, cancellationToken);

    public Task ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken = default)
        => PostJsonAsync("api/v1/auth/confirm-email", request, cancellationToken);

    public Task ResendConfirmationAsync(ResendConfirmationRequest request, CancellationToken cancellationToken = default)
        => PostJsonAsync("api/v1/auth/resend-confirmation", request, cancellationToken);

    public Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default)
        => PostJsonAsync("api/v1/auth/forgot-password", request, cancellationToken);

    public Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default)
        => PostJsonAsync("api/v1/auth/reset-password", request, cancellationToken);

    public async Task<RefreshResponse?> TryRefreshAsync(CancellationToken cancellationToken = default)
    {
        using var response = await _http.PostAsync("api/v1/auth/refresh", content: null, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            return null;
        }

        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<RefreshResponse>(JsonOptions, cancellationToken);
    }

    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/auth/logout");

        if (!string.IsNullOrEmpty(_tokens.AccessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _tokens.AccessToken);
        }

        using var response = await _http.SendAsync(request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            return;
        }

        await EnsureSuccessAsync(response, cancellationToken);
    }

    private async Task<TResponse> PostJsonAsync<TRequest, TResponse>(
        string url,
        TRequest body,
        CancellationToken cancellationToken)
        where TResponse : class
    {
        using var response = await _http.PostAsJsonAsync(url, body, JsonOptions, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);

        return await response.Content.ReadFromJsonAsync<TResponse>(JsonOptions, cancellationToken)
            ?? throw new ApiException(
                "Сервер вернул пустой ответ.",
                response.StatusCode,
                new Dictionary<string, string[]>());
    }

    private async Task PostJsonAsync<TRequest>(
        string url,
        TRequest body,
        CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsJsonAsync(url, body, JsonOptions, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw await ApiErrorReader.CreateAsync(response, cancellationToken);
        }
    }
}
