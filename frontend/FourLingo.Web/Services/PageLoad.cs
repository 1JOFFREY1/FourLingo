namespace FourLingo.Web.Services;

public static class PageLoad
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

    public const string TimeoutMessage = "Сервер не ответил за 10 секунд. Попробуйте ещё раз.";
    public const string NetworkMessage = "Не удалось связаться с сервером. Проверьте, запущен ли API.";
    public const string EmptyMessage = "Сервер вернул пустой ответ. Попробуйте ещё раз.";

    public static async Task<LoadResult<T>> RunAsync<T>(
        Func<CancellationToken, Task<T>> action,
        T? current = default,
        TimeSpan? timeout = null)
    {
        try
        {
            using var cts = new CancellationTokenSource(timeout ?? DefaultTimeout);
            var value = await action(cts.Token);
            return LoadResult<T>.Success(value);
        }
        catch (OperationCanceledException)
        {
            return LoadResult<T>.Failure(TimeoutMessage, current);
        }
        catch (ApiException ex)
        {
            return LoadResult<T>.Failure(ex.Message, current, ex);
        }
        catch (HttpRequestException)
        {
            return LoadResult<T>.Failure(NetworkMessage, current);
        }
    }

    public static async Task<LoadResult<T>> RunAsync<T>(
        Func<CancellationToken, Task<T?>> action,
        Func<T?, (bool Ok, T Value, string? Error)> map,
        T? current = default,
        TimeSpan? timeout = null)
    {
        try
        {
            using var cts = new CancellationTokenSource(timeout ?? DefaultTimeout);
            var raw = await action(cts.Token);
            var (ok, value, error) = map(raw);
            return ok
                ? LoadResult<T>.Success(value)
                : LoadResult<T>.Failure(error ?? EmptyMessage, current);
        }
        catch (OperationCanceledException)
        {
            return LoadResult<T>.Failure(TimeoutMessage, current);
        }
        catch (ApiException ex)
        {
            return LoadResult<T>.Failure(ex.Message, current, ex);
        }
        catch (HttpRequestException)
        {
            return LoadResult<T>.Failure(NetworkMessage, current);
        }
    }

    public static string Message(Exception ex) => ex switch
    {
        OperationCanceledException => TimeoutMessage,
        ApiException api => api.Message,
        HttpRequestException => NetworkMessage,
        _ => ex.Message
    };
}

#pragma warning disable CA1000
public readonly record struct LoadResult<T>(LoadStatus Status, T? Value, string? Error, ApiException? Exception)
{
    public bool IsSuccess => Status == LoadStatus.Success;
    public bool IsError => Status == LoadStatus.Error;

    public static LoadResult<T> Loading(T? current = default) => new(LoadStatus.Loading, current, null, null);

    public static LoadResult<T> Success(T value) => new(LoadStatus.Success, value, null, null);

    public static LoadResult<T> Failure(string error, T? current = default, ApiException? exception = null) =>
        new(LoadStatus.Error, current, error, exception);
}
#pragma warning restore CA1000
