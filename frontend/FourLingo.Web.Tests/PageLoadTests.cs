using System.Net;
using FourLingo.Web.Services;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class PageLoadTests
{
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    [Fact]
    public async Task RunAsync_ReturnsSuccess()
    {
        var result = await PageLoad.RunAsync(_ => Task.FromResult("ok"));

        Assert.Equal(LoadStatus.Success, result.Status);
        Assert.Equal("ok", result.Value);
        Assert.Null(result.Error);
        Assert.Null(result.Exception);
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task RunAsync_Timeout_ReturnsTimeoutMessageAndKeepsCurrent()
    {
        var result = await PageLoad.RunAsync<string>(_ => throw new OperationCanceledException(), "last");

        Assert.Equal(LoadStatus.Error, result.Status);
        Assert.Equal("last", result.Value);
        Assert.Equal(PageLoad.TimeoutMessage, result.Error);
        Assert.Null(result.Exception);
    }

    [Fact]
    public async Task RunAsync_HttpRequestException_ReturnsNetworkMessageAndKeepsCurrent()
    {
        var result = await PageLoad.RunAsync<string>(_ => throw new HttpRequestException("boom"), "last");

        Assert.Equal(LoadStatus.Error, result.Status);
        Assert.Equal("last", result.Value);
        Assert.Equal(PageLoad.NetworkMessage, result.Error);
        Assert.Null(result.Exception);
    }

    [Fact]
    public async Task RunAsync_ApiException_ReturnsApiMessageAndException()
    {
        var apiEx = new ApiException("bad", HttpStatusCode.BadRequest, NoErrors, "code");

        var result = await PageLoad.RunAsync<string>(_ => throw apiEx, "last");

        Assert.Equal(LoadStatus.Error, result.Status);
        Assert.Equal("last", result.Value);
        Assert.Equal("bad", result.Error);
        Assert.Same(apiEx, result.Exception);
    }

    [Fact]
    public async Task RunAsync_MapNull_ReturnsEmptyMessageAndFallback()
    {
        var result = await PageLoad.RunAsync(
            _ => Task.FromResult<string?>(null),
            raw => raw is null
                ? (false, default(string)!, PageLoad.EmptyMessage)
                : (true, raw, (string?)null),
            "last");

        Assert.Equal(LoadStatus.Error, result.Status);
        Assert.Equal("last", result.Value);
        Assert.Equal(PageLoad.EmptyMessage, result.Error);
    }

    [Fact]
    public async Task RunAsync_MapSuccess_ReturnsMappedValue()
    {
        var result = await PageLoad.RunAsync(
            _ => Task.FromResult<string?>("value"),
            raw => raw is null
                ? (false, default(string)!, PageLoad.EmptyMessage)
                : (true, raw, (string?)null),
            "last");

        Assert.Equal(LoadStatus.Success, result.Status);
        Assert.Equal("value", result.Value);
        Assert.Null(result.Error);
    }
}
