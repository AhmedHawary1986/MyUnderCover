# Tech stack

- `backend/`: ASP.NET Core Web API (.NET 9) with Entity Framework Core and Microsoft SQL Server (`Microsoft.EntityFrameworkCore.SqlServer`). Every API operation has an OpenAPI `operationId`, a one-line summary description, and no optional inputs. Paying a claim is a separate operation that takes the amount.
- `agent/`: .NET 9 console/library project using `Microsoft.Extensions.AI` (with OpenAI-compatible client pointed at OpenRouter), with two agents in one program and no agent framework. `QueueAgent` plans and runs the queue. It hands each claim to `ClaimAgent`, whose entry point `RunAsync(string claimId, string threadId)` works one claim in a new conversation. `AgentRunner` starts and finishes runs and recovers when a pass fails. The agents reach claims, documents and their instructions only through the backend's API. They use `deepseek/deepseek-v4.1-flash` with low reasoning effort by default, or the model in the environment variable `MODEL_NAME` if set, such as `openrouter/free`.
- `dashboard/`: React, Vite and TypeScript.
- `e2e/`: Playwright tests.
- `data/`: the business data the backend starts from. The backend serves the claims manual and the policy wording from here, one section or topic at a time, and the agent looks them up by section id. There is no search index. The agent never sees `data/evals/`, which holds the answer key.

.NET 9 SDK with a root solution file (`UnderCover.sln`). Microsoft SQL Server (LocalDB, SQL Server Express, or SQL Server container) configured via `ConnectionStrings__DefaultConnection` in `.env` or `appsettings.Development.json`. Node 22+. The OpenRouter key is `OPENROUTER_API_KEY` in `.env`.
