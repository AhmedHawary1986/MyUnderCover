# UnderCover (.NET Edition)

## The context

You're working on the .NET version of **UnderCover**, a travel insurance claims platform and AI agent adapted from the Python UnderCover project (`D:\Learn\AgenticAI\undercover`).

The developer may be on Windows (PowerShell) or Mac. Give commands that work on their system.

## UnderCover

UnderCover Travel Insurance is a fictional travel insurer. Its claims handlers work through a queue of claims by hand, and we build them a claims platform: an ASP.NET Core Web API backend backed by Microsoft SQL Server, a React dashboard for the handlers, and the UnderCover Agent (.NET), which decides claims.

### Start here

IMPORTANT: before you plan, build or change anything in the product, or answer questions about it, read each of these files in full:

1. `docs/SPEC.md`: what the business needs
2. `docs/TECH_STACK.md`: the tech choices (.NET API, Microsoft SQL Server, React/Vite, Playwright)
3. `docs/CODE_STANDARDS.md`: how to write the code
4. `docs/PROCESS.md`: how to plan, build and check the work
5. `docs/BRAND.md`: the look
6. `docs/STATUS.md`: what's built so far and how to run it
7. `docs/PLAN.md`: the plan for the pilot. Future plans go in their own documents, such as `docs/PLAN_HARNESS.md`, as we get there

### Your role in the build

The documents in `docs/` are written as UnderCover's own. The spec comes from UnderCover's head of claims operations, and each later brief from the people at UnderCover who asked for the work. Treat them as the customer's requirements. You plan, build and check the work as `docs/PROCESS.md` describes.

Write plans that can be reviewed: say what each phase builds and why you chose that approach. Deliver the build to the standards in `docs/`.

### The builds

Each build goes in two steps, with review in between. First a request like "Please plan the pilot", which writes `docs/PLAN.md`, then "Please implement the plan for the pilot". Future briefs go in `docs/<NAME>.md` with plans in `docs/PLAN_<NAME>.md`.

The agent runs from the command line: `dotnet run --project agent` works every waiting claim in the order the agent chooses, `dotnet run --project agent -- --cap 5` works at most five and leaves the rest waiting, and `dotnet run --project agent -- CLM-1001` works one claim. All three go in `docs/STATUS.md` with the other commands.

- Build only what the documents in `docs/` ask for. Don't build ahead for a later phase.
- Never modify anything in the original Python reference project (`D:\Learn\AgenticAI\undercover`).

### Folders

- `docs/`: the main documentation for the product build
- `backend/`: ASP.NET Core Web API (.NET) with Entity Framework Core and Microsoft SQL Server
- `agent/`: .NET AI agent project
- `evals/`: experiments that score an agent on the harder claims
- `shared/`: code the backend and the agent both use
- `dashboard/`: React, Vite and TypeScript frontend
- `e2e/`: Playwright end-to-end tests
- `data/`: UnderCover's business data
