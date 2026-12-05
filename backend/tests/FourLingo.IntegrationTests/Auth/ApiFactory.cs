using FourLingo.Api.RateLimiting;
using FourLingo.Application.Abstractions;
using FourLingo.Application.Ai;
using FourLingo.Infrastructure.Ai;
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
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                // Tests must not depend on a developer's user-secrets or a real
                // OpenRouter key: the deterministic provider is part of the contract.
                ["Ai:Provider"] = "Mock"
            }));
        builder.ConfigureServices(services =>
        {
            // The test host must never depend on a developer's AI user-secrets
            // or make a real network call: force the deterministic provider.
            services.RemoveAll<IConversationService>();
            services.AddScoped<IConversationService, MockConversationService>();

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
