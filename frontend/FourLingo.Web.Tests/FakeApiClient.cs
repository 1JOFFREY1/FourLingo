namespace FourLingo.Web.Tests;

internal sealed class FakeApiClient : Services.IApiClient
{
    public Task<T?> GetJsonAsync<T>(string url, CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("GetJsonAsync не настроен в этом тесте.");

    public Task<string> GetStringAsync(string url, CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("GetStringAsync не настроен в этом тесте.");

    public Task<TResponse?> PostJsonAsync<TRequest, TResponse>(
        string url,
        TRequest body,
        CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("PostJsonAsync не настроен в этом тесте.");

    public Task PostJsonAsync<TRequest>(string url, TRequest body, CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("PostJsonAsync не настроен в этом тесте.");

    public Task<TResponse?> PatchJsonAsync<TRequest, TResponse>(
        string url,
        TRequest body,
        CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("PatchJsonAsync не настроен в этом тесте.");
}
