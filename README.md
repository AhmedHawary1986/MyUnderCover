# UnderCover (.NET Edition)

Travel insurance claims platform and AI agent built with ASP.NET Core (.NET 9), Microsoft SQL Server, `Microsoft.Extensions.AI`, React/Vite, and Playwright.

## Quick start

```powershell
dotnet restore
npm install
npm run dev
```

Set `OPENROUTER_API_KEY` in `.env` (see `.env.example`), then run the agent:

```powershell
dotnet run --project agent
dotnet run --project agent -- CLM-1001
```

Run all checks:

```powershell
npm run check
```

See `docs/STATUS.md` for full details.
