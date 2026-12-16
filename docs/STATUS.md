# Status

## Built so far

- **Phase 1 (Foundations and data)**:
  - Git repository initialized with pre-commit hook (`scripts/install-hooks.mjs`) running `check:dotnet` and `check:dashboard`.
  - `.NET` 80% line coverage enforced (`scripts/check-dotnet.mjs`); ESLint and Prettier configured for `dashboard/`.
  - Business data copied to `data/` (25 claims in `data/claims.json`).
  - `.env` loader added to `backend/` and `agent/`.
  - `Microsoft.Extensions.AI` and `Microsoft.Extensions.AI.OpenAI` upgraded to 11.1.0.
  - Local `dotnet-ef` tool manifest (`dotnet-tools.json`) and per-test-class SQL Server database fixture (`UnderCoverApiFactory`).
- **Phase 2 (Domain model, seeding and the read API)**:
  - EF Core entities (`CompanySettings`, `Plan`, `AddOn`, `Handler`, `Customer`, `Policy`, `Claim`, `ClaimStep`, `ClaimDecision`, `ClaimPayment`) and `InitialCreate` migration.
  - Idempotent `DatabaseSeeder` loading only the 6 operational data files from `data/` (never `evals/` or `security/`).
  - Read endpoints: `ListClaims`, `GetClaim`, `GetPolicy`, `GetClaimHistory`, `GetPolicyWording`, `GetAgentInstructions`, `ListHandlers`, all with OpenAPI `operationId` and summary.
- **Phase 3 (Workflow API and payment rule)**:
  - Workflow endpoints: `StartClaim`, `RecordStep`, `RecordDecision`, `PayClaim`, `SignOffClaim`.
  - Backend enforces the $1,000.00 payout approval limit (`awaiting_sign_off`), blocks premature/duplicate/mismatched payments with 409, and pays on handler sign-off.

## Commands

- `dotnet restore` and `npm install` — install dependencies and git pre-commit hook
- `npm run dev` — start backend and dashboard
- `npm run check` — run all .NET, dashboard, and Playwright checks
