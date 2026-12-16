# Code standards

1. Keep it simple, do not overcomplicate.
2. Comments only when necessary.
3. Be concise: a short README and no emojis.
4. IMPORTANT: avoid overly defensive code. Handle exceptions only when necessary.
5. Use the .NET CLI: ALWAYS `dotnet run`, `dotnet build`, `dotnet test`, and `dotnet format`.
6. C#: enable nullable reference types (`<Nullable>enable</Nullable>`) and implicit usings; treat warnings as errors in CI/checks.
7. TypeScript: strict mode, never `any`.
