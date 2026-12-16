import { defineConfig } from "@playwright/test";

const e2eConnectionString =
  "Server=(localdb)\\mssqllocaldb;Database=UnderCover_E2E;Trusted_Connection=True;TrustServerCertificate=True;";

export default defineConfig({
  testDir: "./tests",
  workers: 1,
  use: {
    baseURL: "http://localhost:5173",
  },
  webServer: [
    {
      command:
        'sqlcmd -S "(localdb)\\mssqllocaldb" -Q "IF DB_ID(\'UnderCover_E2E\') IS NOT NULL BEGIN ALTER DATABASE UnderCover_E2E SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE UnderCover_E2E; END" && dotnet run --project ../backend/UnderCover.Backend.csproj --urls http://localhost:5000',
      url: "http://localhost:5000/api/health",
      reuseExistingServer: false,
      timeout: 120000,
      env: {
        ...process.env,
        ConnectionStrings__DefaultConnection: e2eConnectionString,
      },
    },
    {
      command: "npm --prefix ../dashboard run dev",
      url: "http://localhost:5173",
      reuseExistingServer: true,
      timeout: 60000,
    },
  ],
});
