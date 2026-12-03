namespace FourLingo.Web.Tests;

internal sealed class FakeApiClient : Services.IApiClient
{
    public Func<string, object?>? GetJsonHandler { get; set; }

    public Func<string, Task<object?>>? GetJsonAsyncHandler { get; set; }

    public Func<string, object?, Task<object?>>? PostJsonHandler { get; set; }

    public Func<string, object?, Task<object?>>? PatchJsonHandler { get; set; }

    public Func<string, Task<object?>>? PostAsyncHandler { get; set; }

    public Func<string, object?, Task<object?>>? PutJsonHandler { get; set; }

    public Func<string, Task>? DeleteHandler { get; set; }

    public List<string> PostedUrls { get; } = new();

    public List<string> PutUrls { get; } = new();

    public List<object?> PutRequests { get; } = new();

    public List<object?> PostedRequests { get; } = new();

    public List<object?> PatchedRequests { get; } = new();

    public List<string> DeletedUrls { get; } = new();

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
        PostedUrls.Add(url);
        PostedRequests.Add(body);

        var value = PostJsonHandler is null
            ? throw new InvalidOperationException("PostJsonAsync не настроен в этом тесте.")
            : await PostJsonHandler(url, body);

        return (TResponse?)value;
    }

    public async Task<TResponse?> PostAsync<TResponse>(string url, CancellationToken cancellationToken = default)
    {
        PostedUrls.Add(url);

        var value = PostAsyncHandler is null
            ? throw new InvalidOperationException("PostAsync не настроен в этом тесте.")
            : await PostAsyncHandler(url);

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

    public async Task<TResponse?> PutJsonAsync<TRequest, TResponse>(
        string url,
        TRequest body,
        CancellationToken cancellationToken = default)
    {
        PutUrls.Add(url);
        PutRequests.Add(body);

        var value = PutJsonHandler is null
            ? throw new InvalidOperationException("PutJsonAsync не настроен в этом тесте.")
            : await PutJsonHandler(url, body);

        return (TResponse?)value;
    }

    public async Task DeleteAsync(string url, CancellationToken cancellationToken = default)
    {
        DeletedUrls.Add(url);

        if (DeleteHandler is not null)
        {
            await DeleteHandler(url);
        }
    }
}
