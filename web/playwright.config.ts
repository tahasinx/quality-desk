import { defineConfig } from '@playwright/test';

export default defineConfig({
  testDir: 'e2e',
  workers: 1,
  use: { baseURL: 'http://127.0.0.1:5091', launchOptions: { executablePath: process.env.CHROME_PATH || undefined, args: ['--no-proxy-server'] } },
  webServer: {
    // The demo starts afresh with every run.
    command: 'dotnet run --no-launch-profile --project ../src/QualityDesk.Api -- --urls http://127.0.0.1:5091 --Limits:Strict=1000',
    url: 'http://127.0.0.1:5091/health', timeout: 120_000, reuseExistingServer: false,
  },
});
