import { defineConfig } from '@playwright/test';

export default defineConfig({
  testDir: './tests',
  fullyParallel: false,
  workers: 1, 
  retries: 0,
  use: {
    baseURL: process.env.BASE_URL || 'http://localhost:5251',
    trace: 'on-first-retry',
  },
  webServer: [
    {
      
      command: 'dotnet run --project ../backend/src/FourLingo.Api --urls http://localhost:5182 > backend.log 2>&1',
      url: 'http://localhost:5182/health',
      reuseExistingServer: !process.env.CI,
      timeout: 120 * 1000,
    },
    {
      
      command: 'dotnet run --project ./FourLingo.Web --urls http://localhost:5251',
      url: 'http://localhost:5251',
      reuseExistingServer: !process.env.CI,
      timeout: 120 * 1000,
    },
  ],
});
