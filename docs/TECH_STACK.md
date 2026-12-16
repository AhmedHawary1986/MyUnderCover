# Tech stack

- `backend/`: ASP.NET Core Web API (.NET 9) with Entity Framework Core and Microsoft SQL Server (`Microsoft.EntityFrameworkCore.SqlServer`). Every API operation has an OpenAPI `operationId`, a one-line summary description, and no optional inputs. Paying a claim is a separate operation that takes the amount.
- `agent/`: .NET 9 console/library project using `Microsoft.Extensions.AI` (with OpenAI-compatible client pointed at OpenRouter), with one entry point `RunAsync(string claimId, string threadId)` that takes a claim id and a thread id. It reaches claims and its instructions only through the backend's API. It uses `openai/gpt-6-luna` with low reasoning effort by default, or the model in the environment variable `MODEL_NAME` if set, such as `openrouter/free`.
- `dashboard/`: React, Vite and TypeScript.
- `e2e/`: Playwright tests.
- `data/`: the business data the backend starts from. The agent never sees `data/evals/`, which holds the answer key.

.NET 9 SDK with a root solution file (`UnderCover.sln`). Microsoft SQL Server (LocalDB, SQL Server Express, or SQL Server container) configured via `ConnectionStrings__DefaultConnection` in `.env` or `appsettings.Development.json`. Node 22+. The OpenRouter key is `OPENROUTER_API_KEY` in `.env`.
