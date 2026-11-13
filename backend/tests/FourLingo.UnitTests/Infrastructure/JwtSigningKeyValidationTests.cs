using FourLingo.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting.Internal;

namespace FourLingo.UnitTests.Infrastructure;

public sealed class JwtSigningKeyValidationTests
{
    [Fact]
    public void ProductionWithoutKeyThrows()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => AddInfrastructure("Production", null));

        Assert.Contains("Jwt:SigningKey", exception.Message);
    }

    [Fact]
    public void DevelopmentWithoutKeyThrows()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => AddInfrastructure("Development", null));

        Assert.Contains("Jwt:SigningKey", exception.Message);
    }

    [Fact]
    public void ShortKeyThrows()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => AddInfrastructure("Development", "short-key"));

        Assert.Contains("at least 32 bytes", exception.Message);
    }

    [Fact]
    public void ValidKeyDoesNotThrow()
    {
        var services = AddInfrastructure(
            "Development",
            "test-fourlingo-signing-key-0123456789abcdef");

        Assert.NotEmpty(services);
    }

    private static IServiceCollection AddInfrastructure(
        string environmentName,
        string? signingKey)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = "Data Source=:memory:",
                ["Jwt:SigningKey"] = signingKey
            })
            .Build();

        var environment = new HostingEnvironment
        {
            EnvironmentName = environmentName
        };

        return new ServiceCollection()
            .AddInfrastructure(configuration, environment);
    }
}
