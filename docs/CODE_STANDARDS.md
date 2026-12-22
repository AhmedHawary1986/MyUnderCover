# Code standards

1. Keep it simple, do not overcomplicate.
2. Comments only when necessary.
3. Be concise: a short README and no emojis.
4. IMPORTANT: avoid overly defensive code. Handle exceptions only when necessary.
5. Use the .NET CLI: ALWAYS `dotnet run`, `dotnet build`, `dotnet test`, and `dotnet format`.
6. C#: enable nullable reference types (`<Nullable>enable</Nullable>`) and implicit usings; treat warnings as errors in CI/checks.
7. TypeScript: strict mode, never `any`.

## Structure

Code that works but breaks these rules is not finished. The rules marked (checked) fail `npm run check`.

8. One responsibility per class or component. Keep API calls, orchestration, business rules and display apart. Files stay under 300 lines in C# and 250 in TypeScript (checked).
9. One typed client per backend: `agent/Api/UnderCoverApiClient.cs`, `evals/Langfuse/LangfuseApiClient.cs` and `dashboard/src/api/client.ts`. It holds every URL, and a refusal always throws with the backend's reason. Never pass a raw `HttpClient` around, never call `fetch` elsewhere, and never ignore a response status (checked for URLs, `HttpClient` and `fetch`).
10. Define each request, response and status once. No private copies of the same record, and no status strings typed inline: use the enums in `agent/Api/`, the constants in `backend/Models/Statuses.cs` and the unions in `dashboard/src/api/types.ts`.
11. Backend endpoints live in `backend/Endpoints/`, grouped by subject, as named methods. `Program.cs` only wires things up (checked). Every refusal carries a reason.
12. No inline styles in the dashboard: use a class from `styles.css` (checked). Show the user when something they asked for fails.

## Agents

13. `agent/Harness/` runs any agent: the model loop, limits, retries, cost. It knows nothing about claims (checked).
14. `agent/Tools/` and `evals/Tools/` hold every tool as an ordinary static method (checked). A tool gets its state from a context object through its `IServiceProvider` parameter, which the model never sees. No local functions that capture state.
15. Instructions give the agent a goal, what a good result looks like and its limits. They never list steps to follow (checked: no numbered steps, at most 450 words). If the order must be fixed, or a rule must always hold, write it in code.
