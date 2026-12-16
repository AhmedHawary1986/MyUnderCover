# UnderCover (.NET)

Travel insurance claims platform and AI agent built with ASP.NET Core Web API (.NET 9), Microsoft SQL Server, React + Vite + TypeScript, and Playwright.

## Setup

1. Copy `.env.example` to `.env` and set `OPENROUTER_API_KEY` and `ConnectionStrings__DefaultConnection`.
2. Restore dependencies:

```powershell
dotnet restore
npm install
```

## Run

```powershell
npm run dev
```

- Backend API: `http://localhost:5000`
- Dashboard: `http://localhost:5173`

Run the agent:

```powershell
dotnet run --project agent
dotnet run --project agent -- CLM-1001
```

## Checks

```powershell
npm run check
```
