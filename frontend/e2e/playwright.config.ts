import { defineConfig } from '@playwright/test';

export default defineConfig({
  testDir: './tests',
  fullyParallel: false,
  workers: 1,
  retries: process.env.CI ? 1 : 0,
  use: {
    baseURL: process.env.BASE_URL || 'http://localhost:5251',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
    video: 'retain-on-failure',
  },
  webServer: [
    {
      command: 'dotnet run --no-build --no-launch-profile --project ../../backend/src/FourLingo.Api --urls http://localhost:5182 > backend.log 2>&1',
      url: 'http://localhost:5182/health',
      reuseExistingServer: !process.env.CI,
      timeout: 240 * 1000,
      env: {
        ASPNETCORE_ENVIRONMENT: 'Development',
        Jwt__SigningKey: 'fourlingo-e2e-test-signing-key-32chars!',
        // appsettings.Development.json has a shared demo OpenRouter key; E2E
        // must stay deterministic and not spend that key.
        Ai__Provider: 'Mock',
        Database__MigrateOnStartup: 'true',
        // The suite creates a fresh user per scenario; production limits would
        // reject the run after 20 registrations per minute. Login stays at 20
        // because auth.e2e.spec.ts verifies the 429/Retry-After behaviour.
        RateLimiting__LoginPermitLimit: '20',
        RateLimiting__RegisterPermitLimit: '1000',
      },
    },
    {
      command: 'dotnet run --no-build --no-launch-profile --project ../FourLingo.Web --urls http://localhost:5251',
      url: 'http://localhost:5251',
      reuseExistingServer: !process.env.CI,
      timeout: 240 * 1000,
    },
  ],
});
