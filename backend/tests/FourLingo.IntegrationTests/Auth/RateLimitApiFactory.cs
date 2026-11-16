using FourLingo.Api.RateLimiting;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FourLingo.IntegrationTests.Auth;

public sealed class RateLimitApiFactory : ApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<RateLimitOptions>();
            services.AddSingleton(new RateLimitOptions
            {
                LoginPermitLimit = 2,
                RegisterPermitLimit = 1000,
                RefreshPermitLimit = 1000,
                ResendConfirmationPermitLimit = 1000,
                ForgotPasswordPermitLimit = 1000
            });
        });
    }
}
