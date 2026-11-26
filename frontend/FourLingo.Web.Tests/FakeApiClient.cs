namespace FourLingo.Web.Tests;

internal sealed class FakeApiClient : Services.IApiClient
{
    public Func<string, object?>? GetJsonHandler { get; set; }

    public Func<string, Task<object?>>? GetJsonAsyncHandler { get; set; }

    public Func<string, object?, Task<object?>>? PostJsonHandler { get; set; }

    public Func<string, object?, Task<object?>>? PatchJsonHandler { get; set; }

    public List<object?> PostedRequests { get; } = new();

    public List<object?> PatchedRequests { get; } = new();

    public async Task<T?> GetJsonAsync<T>(string url, CancellationToken cancellationToken = default)
    {
        if (GetJsonAsyncHandler is not null)
        {
            return (T?)await GetJsonAsyncHandler(url);
        }

        var handler = GetJsonHandler
            ?? throw new InvalidOperationException("GetJsonAsync не настроен в этом тесте.");

        return (T?)handler(url);
    }

    public Task<string> GetStringAsync(string url, CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("GetStringAsync не настроен в этом тесте.");

    public async Task<TResponse?> PostJsonAsync<TRequest, TResponse>(
        string url,
        TRequest body,
        CancellationToken cancellationToken = default)
    {
        PostedRequests.Add(body);

        var value = PostJsonHandler is null
            ? throw new InvalidOperationException("PostJsonAsync не настроен в этом тесте.")
            : await PostJsonHandler(url, body);

        return (TResponse?)value;
    }

    public Task PostJsonAsync<TRequest>(string url, TRequest body, CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("PostJsonAsync не настроен в этом тесте.");

    public async Task<TResponse?> PatchJsonAsync<TRequest, TResponse>(
        string url,
        TRequest body,
        CancellationToken cancellationToken = default)
    {
        PatchedRequests.Add(body);

        var value = PatchJsonHandler is null
            ? throw new InvalidOperationException("PatchJsonAsync не настроен в этом тесте.")
            : await PatchJsonHandler(url, body);

        return (TResponse?)value;
    }

    public Task<TResponse?> PutJsonAsync<TRequest, TResponse>(
        string url,
        TRequest body,
        CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("PutJsonAsync не настроен в этом тесте.");
}
