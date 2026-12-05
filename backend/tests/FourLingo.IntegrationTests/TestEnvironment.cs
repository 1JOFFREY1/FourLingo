using System.Runtime.CompilerServices;

namespace FourLingo.IntegrationTests;

internal static class TestEnvironment
{
    // The API reads Jwt:SigningKey in AddInfrastructure before the host is
    // built, so WebApplicationFactory's ConfigureAppConfiguration is too late.
    // An environment variable is part of the initial configuration and is
    // therefore visible from the first configuration read. This is a
    // throwaway test key, not a secret.
    [ModuleInitializer]
    internal static void Initialize()
    {
        Environment.SetEnvironmentVariable(
            "Jwt__SigningKey",
            "fourlingo-integration-test-signing-key-2026");
    }
}