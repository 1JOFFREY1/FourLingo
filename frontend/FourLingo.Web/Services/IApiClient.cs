namespace FourLingo.Web.Services;

public interface IApiClient
{
    Task<T?> GetJsonAsync<T>(string url, CancellationToken cancellationToken = default);

    Task<string> GetStringAsync(string url, CancellationToken cancellationToken = default);
}
