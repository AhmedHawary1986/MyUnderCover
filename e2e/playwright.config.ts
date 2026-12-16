import { defineConfig } from "@playwright/test";

export default defineConfig({
  testDir: "./tests",
  use: {
    baseURL: "http://localhost:5173",
  },
  webServer: [
    {
      command: "dotnet run --project ../backend/UnderCover.Backend.csproj --urls http://localhost:5000",
      url: "http://localhost:5000/api/health",
      reuseExistingServer: true,
      timeout: 120000,
    },
    {
      command: "npm --prefix ../dashboard run dev",
      url: "http://localhost:5173",
      reuseExistingServer: true,
      timeout: 60000,
    },
  ],
});
