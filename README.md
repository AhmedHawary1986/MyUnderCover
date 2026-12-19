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
dotnet run --project agent               # the whole queue
dotnet run --project agent -- --cap 5    # at most five claims
dotnet run --project agent -- CLM-1001   # one claim
```

Put every claim back in the queue, with `npm run dev` running:

```powershell
npm run reseed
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
│   ├── Program.cs                # Endpoints: claims, documents, decisions, payment rule
│   ├── RunEndpoints.cs           # Endpoints: runs, to-do lists, starting and failing a claim
│   ├── Models/                   # EF Core entities and API DTOs
│   ├── Data/                     # DbContext, database seeder, document sections, EF Core migrations
│   ├── Content/                  # Instructions for running the queue and working a claim
│   └── appsettings.json          # Connection string and logging config
├── backend.Tests/                # xUnit tests for health, read, and workflow APIs
│
├── agent/                        # UnderCover Agent console app (Microsoft.Extensions.AI + OpenRouter)
│   ├── AgentRunner.cs            # Starts, recovers and finishes a run
│   ├── QueueAgent.cs             # Plans the run and hands out claims
│   ├── ClaimAgent.cs             # Works one claim in a fresh conversation
│   └── Program.cs                # Commands: the queue, a capped run, or one claim
├── agent.Tests/                  # xUnit tests for the agent
│
├── dashboard/                    # React + Vite claims handler dashboard
│   └── src/
│       ├── api.ts                # Typed API client and formatting helpers
│       ├── RunPanel.tsx          # The current run and its to-do list
│       ├── AgentSteps.tsx        # Sections read, and steps by attempt
│       ├── App.tsx               # Routes and layout
│       └── pages/                # QueuePage, ClaimPage (detail + sign-off), InstructionsPage
│
├── e2e/                          # Playwright end-to-end tests
├── data/                         # Seed data (claims, customers, policies, plans), evals, security cases
├── docs/                         # Spec, plan, process, tech stack, code standards, brand, status
└── scripts/                      # .NET check runner, reseeding and git hook installer
```
