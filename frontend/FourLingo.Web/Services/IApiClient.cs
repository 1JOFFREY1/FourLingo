namespace FourLingo.Web.Services;

public interface IApiClient
{
    Task<T?> GetJsonAsync<T>(string url, CancellationToken cancellationToken = default);

    Task<string> GetStringAsync(string url, CancellationToken cancellationToken = default);

    Task<TResponse?> PostJsonAsync<TRequest, TResponse>(
        string url,
        TRequest body,
        CancellationToken cancellationToken = default);

    Task PostJsonAsync<TRequest>(
        string url,
        TRequest body,
        CancellationToken cancellationToken = default);

    Task<TResponse?> PostAsync<TResponse>(string url, CancellationToken cancellationToken = default);

    Task<TResponse?> PatchJsonAsync<TRequest, TResponse>(
        string url,
        TRequest body,
        CancellationToken cancellationToken = default);

    Task<TResponse?> PutJsonAsync<TRequest, TResponse>(
        string url,
        TRequest body,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(string url, CancellationToken cancellationToken = default);
}
