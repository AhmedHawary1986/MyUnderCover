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

To trace the agent in Langfuse, set `LANGFUSE_ENABLED=true` with `LANGFUSE_BASE_URL`, `LANGFUSE_PUBLIC_KEY` and `LANGFUSE_SECRET_KEY` in `.env`.

Compare the agent working out payouts itself with the agent using a payout tool, on 25 harder claims (this calls the model):

```powershell
dotnet run --project evals                # all 25 claims
dotnet run --project evals -- --tiny      # 5 claims
dotnet run --project evals -- --times 3   # average over 3 runs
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
├── UnderCover.sln                # .NET solution (backend, agent, evals and the test projects)
├── package.json                  # Root npm workspace: dev, check, and hook scripts
├── dotnet-tools.json             # Local .NET tools (e.g. EF Core CLI)
├── .env.example                  # Template for .env (API key, model, backend URL, DB connection, Langfuse)
│
├── backend/                      # ASP.NET Core minimal API (UnderCover.Backend)
│   ├── Program.cs                # Startup
│   ├── Endpoints/                # Claims, agent work, payments, runs, to-do lists, documents, reference data
│   ├── Models/                   # EF Core entities, statuses and API DTOs
│   ├── Data/                     # DbContext, database seeder, document sections, EF Core migrations
│   ├── Content/                  # Instructions for running the queue and working a claim
│   └── appsettings.json          # Connection string and logging config
├── backend.Tests/                # xUnit tests for health, read, and workflow APIs
│
├── agent/                        # UnderCover Agent console app (Microsoft.Extensions.AI + OpenRouter)
│   ├── Api/                      # Typed client for the backend
│   ├── Harness/                  # The agent loop: limits, retries, strict tools, model cost
│   ├── Tools/                    # The tools of the queue agent and the claim agent
│   ├── AgentRunner.cs            # Starts, recovers and finishes a run
│   ├── QueueAgent.cs             # Plans the run and hands out claims
│   ├── ClaimAgent.cs             # Works one claim in a fresh conversation
│   └── Program.cs                # Commands: the queue, a capped run, or one claim
├── agent.Tests/                  # xUnit tests for the agent and the evals, and the architecture rules
│
├── evals/                        # Experiments on the harder claims, scored against the handlers
│   ├── Payout/                   # UnderCover's payout rules
│   ├── Tools/                    # record_decision and calculate_payout
│   ├── Scoring/                  # Accuracy, precision, recall, kappa, cost of mistakes
│   ├── Langfuse/                 # Dataset, experiment runs and scores in Langfuse
│   ├── EvalAgent.cs              # Decides one claim, with or without the payout tool
│   ├── ExperimentRunner.cs       # Runs an experiment on every claim
│   └── Program.cs                # Runs and compares the two experiments
│
├── shared/                       # Code the backend and the agent both use
│
├── dashboard/                    # React + Vite claims handler dashboard
│   └── src/
│       ├── api/                  # Typed API client
│       ├── claim/                # The parts of the claim page
│       ├── components/           # Run panel, claims table, badges
│       ├── pages/                # QueuePage, ClaimPage, InstructionsPage
│       ├── format.ts             # Labels, money and dates
│       └── App.tsx               # Routes and layout
│
├── e2e/                          # Playwright end-to-end tests
├── data/                         # Seed data (claims, customers, policies, plans), evals, security cases
├── docs/                         # Spec, plan, process, tech stack, code standards, brand, status
└── scripts/                      # .NET check runner, reseeding and git hook installer
```
