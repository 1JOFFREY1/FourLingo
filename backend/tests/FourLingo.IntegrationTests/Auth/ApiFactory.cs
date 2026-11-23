using FourLingo.Api.RateLimiting;
using FourLingo.Application.Abstractions;
using FourLingo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FourLingo.IntegrationTests.Auth;

public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath = Path.Combine(
        Path.GetTempPath(),
        $"fourlingo-tests-{Guid.NewGuid():N}.db");

    protected string DatabasePath => _databasePath;

    public CapturingEmailSender EmailSender =>
        Services.GetRequiredService<CapturingEmailSender>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        // The development key is not committed (issue #53); tests provide their
        // own throwaway key so the JWT validation in AddInfrastructure passes.
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SigningKey"] = "fourlingo-integration-test-signing-key-2026"
            }));

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();
            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite($"Data Source={_databasePath}"));

            services.RemoveAll<RateLimitOptions>();
            services.AddSingleton(new RateLimitOptions
            {
                LoginPermitLimit = 1000,
                RegisterPermitLimit = 1000,
                RefreshPermitLimit = 1000,
                ResendConfirmationPermitLimit = 1000,
                ForgotPasswordPermitLimit = 1000
            });

            services.RemoveAll<IEmailSender>();
            services.AddSingleton<CapturingEmailSender>(provider =>
                new CapturingEmailSender(
                    provider.GetRequiredService<IEmailLinkBuilder>()));
            services.AddSingleton<IEmailSender>(provider =>
                provider.GetRequiredService<CapturingEmailSender>());
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        foreach (var path in new[] { _databasePath, $"{_databasePath}-shm", $"{_databasePath}-wal" })
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
            }
        }
    }
}
