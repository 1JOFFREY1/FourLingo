using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Auth;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class ApiClientTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly TokenStore _tokens = new();
    private readonly FakeAuthApiClient _authApi = new();

    private static HttpResponseMessage Json(HttpStatusCode status, object body)
        => new(status) { Content = JsonContent.Create(body, options: JsonOptions) };

    private static HttpResponseMessage Unauthorized()
        => new(HttpStatusCode.Unauthorized);

    private ApiClient Build(StubHandler handler)
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        return new ApiClient(http, _tokens, _authApi);
    }

    [Fact]
    public async Task Get_SuccessFirstTry_DoesNotRefresh()
    {
        var handler = new StubHandler(_ => Json(HttpStatusCode.OK, new Dictionary<string, string> { ["value"] = "ok" }));
        _tokens.Set("access");

        var result = await Build(handler).GetJsonAsync<Dictionary<string, string>>("api/data");

        Assert.Equal("ok", result!["value"]);
        Assert.Single(handler.Requests);
        Assert.Equal(0, _authApi.RefreshCalls);
    }

    [Fact]
    public async Task Get_Unauthorized_RefreshesOnceAndRetriesWithNewToken()
    {
        var calls = 0;
        var handler = new StubHandler(_ => Interlocked.Increment(ref calls) == 1
            ? Unauthorized()
            : Json(HttpStatusCode.OK, new Dictionary<string, string> { ["value"] = "ok" }));
        _tokens.Set("old");
        _authApi.RefreshHandler = _ => Task.FromResult<RefreshResponse?>(new RefreshResponse("new", "Bearer", 900));

        var result = await Build(handler).GetJsonAsync<Dictionary<string, string>>("api/data");

        Assert.Equal("ok", result!["value"]);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(1, _authApi.RefreshCalls);
        Assert.Equal("new", _tokens.AccessToken);
        Assert.Equal("new", handler.Requests[1].Headers.Authorization!.Parameter);
    }

    [Fact]
    public async Task Get_UnauthorizedAndRefreshReturnsNull_ThrowsSessionExpiredAndClearsToken()
    {
        var handler = new StubHandler(_ => Unauthorized());
        _tokens.Set("old");
        _authApi.RefreshHandler = _ => Task.FromResult<RefreshResponse?>(null);

        var ex = await Assert.ThrowsAsync<ApiException>(
            () => Build(handler).GetJsonAsync<Dictionary<string, string>>("api/data"));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
        Assert.Contains("Сессия истекла", ex.Message);
        Assert.Null(_tokens.AccessToken);
        Assert.Equal(1, _authApi.RefreshCalls);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Get_UnauthorizedAndRefreshThrowsTransientApiException_PropagatesWithoutLogout()
    {
        var handler = new StubHandler(_ => Unauthorized());
        _tokens.Set("old");
        _authApi.RefreshHandler = _ => Task.FromException<RefreshResponse?>(
            new ApiException("Сервер недоступен", HttpStatusCode.InternalServerError, new Dictionary<string, string[]>()));

        var ex = await Assert.ThrowsAsync<ApiException>(
            () => Build(handler).GetJsonAsync<Dictionary<string, string>>("api/data"));

        Assert.Equal(HttpStatusCode.InternalServerError, ex.StatusCode);
        Assert.Equal("old", _tokens.AccessToken);
        Assert.Equal(1, _authApi.RefreshCalls);
    }

    [Fact]
    public async Task Get_UnauthorizedAndRefreshThrowsHttpRequestException_PropagatesWithoutLogout()
    {
        var handler = new StubHandler(_ => Unauthorized());
        _tokens.Set("old");
        _authApi.RefreshHandler = _ => Task.FromException<RefreshResponse?>(new HttpRequestException("network down"));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => Build(handler).GetJsonAsync<Dictionary<string, string>>("api/data"));

        Assert.Equal("old", _tokens.AccessToken);
        Assert.Equal(1, _authApi.RefreshCalls);
    }

    [Fact]
    public async Task Get_UnauthorizedAndRefreshThrowsNonTransientApiException_ThrowsSessionExpiredAndClearsToken()
    {
        var handler = new StubHandler(_ => Unauthorized());
        _tokens.Set("old");
        _authApi.RefreshHandler = _ => Task.FromException<RefreshResponse?>(
            new ApiException("Неверный refresh", HttpStatusCode.BadRequest, new Dictionary<string, string[]>()));

        var ex = await Assert.ThrowsAsync<ApiException>(
            () => Build(handler).GetJsonAsync<Dictionary<string, string>>("api/data"));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
        Assert.Contains("Сессия истекла", ex.Message);
        Assert.Null(_tokens.AccessToken);
    }

    [Fact]
    public async Task Get_UnauthorizedWithoutAccessToken_ReturnsResponseWithoutRefresh()
    {
        var handler = new StubHandler(_ => Unauthorized());

        var ex = await Assert.ThrowsAsync<ApiException>(
            () => Build(handler).GetJsonAsync<Dictionary<string, string>>("api/data"));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
        Assert.Equal(0, _authApi.RefreshCalls);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Get_ConcurrentUnauthorized_RefreshesOnlyOnce()
    {
        var handler = new StubHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath.Contains("data", StringComparison.Ordinal))
            {
                return request.Headers.Authorization?.Parameter == "new"
                    ? Json(HttpStatusCode.OK, new Dictionary<string, string> { ["value"] = "ok" })
                    : Unauthorized();
            }

            return Json(HttpStatusCode.OK, new Dictionary<string, string>());
        });
        _tokens.Set("old");
        _authApi.RefreshHandler = _ =>
        {
            Interlocked.Increment(ref _refreshCount);
            return Task.FromResult<RefreshResponse?>(new RefreshResponse("new", "Bearer", 900));
        };

        var client = Build(handler);
        var first = client.GetJsonAsync<Dictionary<string, string>>("api/data");
        var second = client.GetJsonAsync<Dictionary<string, string>>("api/data");
        var results = await Task.WhenAll(first, second);

        Assert.All(results, r => Assert.Equal("ok", r!["value"]));
        Assert.Equal(1, _refreshCount);
        Assert.Equal(1, _authApi.RefreshCalls);
        Assert.Equal("new", _tokens.AccessToken);
    }

    private int _refreshCount;

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public List<HttpRequestMessage> Requests { get; } = new();

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) => _handler = handler;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            lock (Requests)
            {
                Requests.Add(request);
            }

            return Task.FromResult(_handler(request));
        }
    }
}