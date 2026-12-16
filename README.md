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

## Solution structure

```text
MyUnderCover/
├── UnderCover.sln                # .NET solution (backend, agent, and their test projects)
├── package.json                  # Root npm workspace: dev, check, and hook scripts
├── dotnet-tools.json             # Local .NET tools (e.g. EF Core CLI)
├── .env.example                  # Template for .env (API key, model, backend URL, DB connection)
│
├── backend/                      # ASP.NET Core minimal API (UnderCover.Backend)
│   ├── Program.cs                # Endpoints: claims queue, claim detail, workflow, payment rule
│   ├── Models/                   # EF Core entities and API DTOs
│   ├── Data/                     # DbContext, database seeder, EF Core migrations
│   ├── Content/                  # Agent instructions and policy wording served to the agent
│   └── appsettings.json          # Connection string and logging config
├── backend.Tests/                # xUnit tests for health, read, and workflow APIs
│
├── agent/                        # UnderCover Agent console app (Microsoft.Extensions.AI + OpenRouter)
│   ├── ClaimAgent.cs             # Agent loop and tools that call the backend API
│   └── Program.cs                # CLI modes: process the queue, or one claim by ID
├── agent.Tests/                  # xUnit tests for the agent
│
├── dashboard/                    # React + Vite claims handler dashboard
│   └── src/
│       ├── api.ts                # Typed API client and formatting helpers
│       ├── App.tsx               # Routes and layout
│       └── pages/                # QueuePage, ClaimPage (detail + sign-off), InstructionsPage
│
├── e2e/                          # Playwright end-to-end tests
├── data/                         # Seed data (claims, customers, policies, plans), evals, security cases
├── docs/                         # Spec, plan, process, tech stack, code standards, brand, status
└── scripts/                      # .NET check runner and git hook installer
```
