# Status

## Built

The claims pilot is complete:

- `backend/`: ASP.NET Core Web API (.NET 9) + EF Core (SQL Server) with `InitialCreate` migration, idempotent seeder from `data/` (never reading `data/evals/` or `data/security/`), OpenAPI with `operationId` and summaries on every endpoint, and the $1,000.00 payout sign-off rule enforced in the backend. It serves the agent the short policy wording (`backend/Content/policy_wording_short.md`, a copy of `data/policy_wording_short.md`).
- `agent/`: .NET 9 UnderCover Agent using `Microsoft.Extensions.AI` against OpenRouter (`openai/gpt-6-luna` with low reasoning effort by default, or `MODEL_NAME`), with tools `get_claim`, `get_policy`, `get_claim_history`, `record_decision`, and `pay_claim`. Every tool call and result is recorded as a step on the claim. The tools use strict schemas (structured output), and requests go only to providers that support every parameter sent (`provider.require_parameters`). The model, provider and cost OpenRouter reports for each model call are recorded on the claim.
- `dashboard/`: React + Vite + TypeScript dashboard in UnderCover brand styling (light and dark mode) with Queue (`/`), Claim detail (`/claims/:claimId`) with live polling and handler sign-off, and read-only Instructions (`/instructions`).
- Agent check: the queue and claim pages show the model, provider and cost for each claim, and whether the agent's decision and payout both match the handlers' own in `data/evals/decisions.json`. The comparison comes from `GET /api/evaluations`, which covers decided claims only and is not among the agent's tools.
- LLM against handlers: the queue shows the LLM's decision and payout next to the handlers' own from `data/evals/decisions.json` for every claim, and the time the LLM took on each claim (the sum of its model calls). The header counts correct and wrong claims; a claim is correct when the decision and the payout both match.
- Model runs: each agent run (the whole queue, or one claim) is logged in the `ModelRuns` table with the model, start time, total cost, total LLM time in milliseconds, claims decided and correct claims. The backend fills it in as the run goes; the agent never sees the answers.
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
- Compare model runs:
  ```powershell
  sqlcmd -S "EG-CXZ4ML3\SQLEXPRESS" -d UnderCover -E -C -Q "SELECT * FROM ModelRuns ORDER BY Id"
  ```
- Put every claim back in the queue for another model run, keeping the `ModelRuns` log:
  ```powershell
  sqlcmd -S "EG-CXZ4ML3\SQLEXPRESS" -d UnderCover -E -C -Q "DELETE FROM ClaimSteps; DELETE FROM ClaimPayments; DELETE FROM ClaimDecisions; UPDATE Claims SET Status='waiting', CurrentThreadId=NULL, ModelCost=NULL, ModelDurationMs=NULL, ModelsUsed='[]', ModelRunId=NULL"
  ```
- Reset the local database (re-seeds on next backend start):
  ```powershell
  sqlcmd -S "(localdb)\mssqllocaldb" -Q "IF DB_ID('UnderCover') IS NOT NULL BEGIN ALTER DATABASE UnderCover SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE UnderCover; END"
  ```
