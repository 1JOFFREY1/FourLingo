using FourLingo.Api.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting.Internal;

namespace FourLingo.IntegrationTests.Auth;

public sealed class AuthCookieOptionsTests
{
    [Theory]
    [InlineData("Development", false)]
    [InlineData("Staging", true)]
    [InlineData("Production", true)]
    public void SecureDependsOnEnvironment(string environmentName, bool expected)
    {
        var environment = new HostingEnvironment
        {
            EnvironmentName = environmentName
        };

        var options = AuthCookieOptions.Create(environment, null);

        Assert.Equal(expected, options.Secure);
        Assert.True(options.HttpOnly);
        Assert.Equal(SameSiteMode.Lax, options.SameSite);
        Assert.Equal("/api/v1/auth", options.Path);
    }
}
