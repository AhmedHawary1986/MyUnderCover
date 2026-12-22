# Status

## Built

After the harness review (`docs/HUMAN_REVIEW_HARNESS.md`), the code was reorganized without changing what the product does. See "Review of the harness" below.

The claims pilot (`docs/PLAN.md`) and the work to get ready for harder claims (`docs/PLAN_HARNESS.md`) are complete. In the live trial on December 19, 2026, a run capped at five claims on the default model decided all five as our handlers did, in two minutes and for $0.018.

- `backend/`: ASP.NET Core Web API (.NET 9) + EF Core (SQL Server) with migrations applied on start, idempotent seeder from `data/` (never reading `data/evals/` or `data/security/`), OpenAPI with `operationId` and summaries on every endpoint, and the $1,000.00 payout sign-off rule enforced in the backend. It serves `data/claims_manual.md` and `data/policy_wording.md` to the agent one section at a time.
- `agent/`: .NET 9 UnderCover Agent using `Microsoft.Extensions.AI` against OpenRouter (`deepseek/deepseek-v4.1-flash` with low reasoning effort by default, or `MODEL_NAME`), with tools `get_claim`, `get_policy`, `get_claim_history`, `read_section`, `record_decision`, and `pay_claim`. Every tool call and result is recorded as a step on the claim. The tools use strict schemas (structured output), and requests go only to providers that support every parameter sent (`provider.require_parameters`). The model, provider and cost OpenRouter reports for each model call are recorded on the claim.
- Agent structure: `Api/` is the only code that calls the backend, `Harness/` runs any agent and knows nothing about claims, and `Tools/` holds every tool. `AgentRunner`, `QueueAgent` and `ClaimAgent` hold the business logic.
- Queue agent and helpers: `QueueAgent` plans the run as a to-do list, chooses the order and hands each claim to a `ClaimAgent` helper with a conversation of its own, which reports back in one line. A helper that errors, takes over five minutes or records no decision fails that attempt, and an approved payout it did not pay is paid by the code. `AgentRunner` starts another pass when a claim within the cap is still waiting or the queue agent fails, and stops with exit code 1 after three passes with no progress.
- Langfuse tracing: off unless `LANGFUSE_ENABLED=true`, which then needs `LANGFUSE_BASE_URL`, `LANGFUSE_PUBLIC_KEY` and `LANGFUSE_SECRET_KEY` (the agent stops at start-up when one is missing). Each run is one trace: an `agent_run` span with what the run was asked to do, how it ended (a run that stops with claims waiting is a warning) and its log lines as events. Inside it, the harness traces each agent conversation as an `invoke_agent` span with its model calls (prompts, replies, token usage and OpenRouter's cost) and tool calls, and marks a conversation that fails or times out as an error. The traces go to Langfuse's OpenTelemetry endpoint in the session `run-<id>`.
- Evals: `evals/` ports the Week 2 Day 1 lab of the Python project. It runs two experiments on the 25 claims in `data/evals/harder`, one where the agent works out each payout itself and one where it uses the `calculate_payout` tool, UnderCover's payout rules in code. It scores decision accuracy, accuracy (payout within a dollar), precision, recall, Cohen's kappa, the cost of mistakes, the straight-through rate and the model cost, and prints a confusion matrix, the mistakes and a comparison. With `LANGFUSE_ENABLED=true`, it also saves the claims as the dataset `harder-claims` and each run as an experiment with its traces and scores. Langfuse Cloud removed the call that linked traces to a dataset in November 2026, so it builds the experiment from attributes that every span in a trace carries (`TraceContextProcessor`). The product agent does not have the payout tool yet. A live run on the 5 tiny claims on December 22, 2026 matched our handlers on all five in both experiments, for $0.02 in total. The full 25 have not been run yet.
- `shared/`: the `.env` loader that the backend and the agent both use.
- `dashboard/`: React + Vite + TypeScript dashboard in UnderCover brand styling (light and dark mode) with Queue (`/`), Claim detail (`/claims/:claimId`) with live polling and handler sign-off, and read-only Instructions (`/instructions`).
- Queue filter: the queue can be filtered by status, with a count for each. The claim page leads with the decision, payout and sign-off, then the customer's file, with the policy and the agent check beside them.
- Watching a run: the queue page shows the latest run with its model, cap, status, to-do list and summary, and refreshes every two seconds. The claim page lists the sections of the manual and the wording the agent read and groups its steps by attempt. The instructions page shows the instructions for running the queue and for working a claim.
- Agent check: the queue and claim pages show the model, provider and cost for each claim, and whether the agent's decision and payout both match the handlers' own in `data/evals/decisions.json`. The comparison comes from `GET /api/evaluations`, which covers decided claims only and is not among the agent's tools.
- LLM against handlers: the queue shows the LLM's decision and payout next to the handlers' own from `data/evals/decisions.json` for every claim, and the time the LLM took on each claim (the sum of its model calls). The header counts correct and wrong claims; a claim is correct when the decision and the payout both match.
- Model runs: each agent run (the whole queue, or one claim) is logged in the `ModelRuns` table with the model, cap, status, summary, start and finish times, total cost, total LLM time in milliseconds, claims decided and correct claims. The backend fills it in as the run goes; the agent never sees the answers.
- Runs, to-do lists and failures: a run has an optional cap on its claims, a status, a summary and a to-do list stored in `TodoItems`. The backend enforces the cap, keeps each claim's to-do item in step with the claim, puts a claim that fails back in the queue, leaves one that fails twice for a handler, and refuses late answers from an earlier attempt. Starting a run stops the one before it and puts back any claim it left in progress.
- `e2e/`: Playwright end-to-end tests running against a fresh `UnderCover_E2E` SQL Server database.

## Review of the harness

What the review found, and what changed on December 20, 2026:

- The agent had 25 hard-coded URLs in three classes. They are now in one typed client, and every refusal throws an `ApiException`.
- The harness, tools and business rules are separate. Tools get their state from `RunContext` or `ClaimContext` through `IServiceProvider`.
- Both instructions are now goals instead of numbered steps. A live trial on five claims matched our handlers on all five, in 90 seconds of model time and for $0.017.
- The backend had the same faults: endpoints written inline in a 579-line `Program.cs`, repeated status strings and refusals without a reason. Endpoints are now grouped in `backend/Endpoints/`.
- The dashboard had them too: one file for types, calls and formatting, a 350-line claim page with inline styles, and a sign-off that failed silently. All are fixed.

How it happened: every check measured behavior (tests, coverage, formatting) and none looked at structure. `docs/CODE_STANDARDS.md` had no structure rules, the plan's criteria were all about behavior, and `docs/PROCESS.md` had no review step. All three gaps are closed, and `agent.Tests/ArchitectureTests.cs` and ESLint now fail the build for most of these faults.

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
- Run the agent on the whole queue, or on at most five claims with the rest left waiting:
  ```powershell
  dotnet run --project agent
  dotnet run --project agent -- --cap 5
  ```
- Run the agent on one claim:
  ```powershell
  dotnet run --project agent -- CLM-1001
  ```
- Run the experiments on the harder claims (calls the model), on 5 claims, or averaged over several runs:
  ```powershell
  dotnet run --project evals
  dotnet run --project evals -- --tiny
  dotnet run --project evals -- --times 3
  ```
- Run all checks (.NET format/build/tests + 80% coverage, dashboard format/lint/typecheck/tests + 80% coverage, Playwright E2E):
  ```powershell
  npm run check
  ```
- Compare model runs:
  ```powershell
  sqlcmd -S "EG-CXZ4ML3\SQLEXPRESS" -d UnderCover -E -C -Q "SELECT * FROM ModelRuns ORDER BY Id"
  ```
- Put every claim back in the queue for another model run, keeping the `ModelRuns` log (needs `npm run dev` running):
  ```powershell
  npm run reseed
  ```
- Reset the local database (re-seeds on next backend start):
  ```powershell
  sqlcmd -S "(localdb)\mssqllocaldb" -Q "IF DB_ID('UnderCover') IS NOT NULL BEGIN ALTER DATABASE UnderCover SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE UnderCover; END"
  ```
