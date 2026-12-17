# Status

## Built

The claims pilot is complete:

- `backend/`: ASP.NET Core Web API (.NET 9) + EF Core (SQL Server) with `InitialCreate` migration, idempotent seeder from `data/` (never reading `data/evals/` or `data/security/`), OpenAPI with `operationId` and summaries on every endpoint, and the $1,000.00 payout sign-off rule enforced in the backend. It serves the agent the short policy wording (`backend/Content/policy_wording_short.md`, a copy of `data/policy_wording_short.md`).
- `agent/`: .NET 9 UnderCover Agent using `Microsoft.Extensions.AI` against OpenRouter (`openai/gpt-6-luna` with low reasoning effort by default, or `MODEL_NAME`), with tools `get_claim`, `get_policy`, `get_claim_history`, `record_decision`, and `pay_claim`. Every tool call and result is recorded as a step on the claim. The cost OpenRouter reports for each model call is added to the claim's total.
- `dashboard/`: React + Vite + TypeScript dashboard in UnderCover brand styling (light and dark mode) with Queue (`/`), Claim detail (`/claims/:claimId`) with live polling and handler sign-off, and read-only Instructions (`/instructions`).
- Agent check: the queue and claim pages show each claim's model cost and whether the agent's decision and payout both match the handlers' own in `data/evals/decisions.json`. The comparison comes from `GET /api/evaluations`, which covers decided claims only and is not among the agent's tools.
- `e2e/`: Playwright end-to-end tests running against a fresh `UnderCover_E2E` SQL Server database.

## Commands

- Install everything (including git pre-commit hook):
  ```powershell
  dotnet restore
  npm install
  ```
- Start backend and dashboard:
  ```powershell
  npm run dev
  ```
- Run the agent on every waiting claim in queue order:
  ```powershell
  dotnet run --project agent
  ```
- Run the agent on one claim:
  ```powershell
  dotnet run --project agent -- CLM-1001
  ```
- Run all checks (.NET format/build/tests + 80% coverage, dashboard format/lint/typecheck/tests + 80% coverage, Playwright E2E):
  ```powershell
  npm run check
  ```
- Reset the local database (re-seeds on next backend start):
  ```powershell
  sqlcmd -S "(localdb)\mssqllocaldb" -Q "IF DB_ID('UnderCover') IS NOT NULL BEGIN ALTER DATABASE UnderCover SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE UnderCover; END"
  ```
