# PROJECT NAME [PENDING]

## Group Names

- Santiago Chaparro
- Alexandra Suarez
- Lilian Vargas
- Mauricio Reyes

## Getting started

Requires the .NET 10 SDK and the `dotnet-ef` tool.

```bash
dotnet ef database update   # creates recipefy.db (SQLite) and applies the Identity migration
dotnet run
```

Run `dotnet ef database update` once after cloning and again whenever a new migration is added; it is not applied automatically.

## End-to-end tests

Playwright (C#) tests in `tests/Recipefy.EndToEnd` drive the real app in a browser: sign-up, sign-in, sign-out and protected routes, plus a smoke test of the public pages. Each run starts the app on a free port with a throwaway SQLite database, so your own `recipefy.db` is never touched.

First time only, install the test browser:

```bash
dotnet build tests/Recipefy.EndToEnd
pwsh tests/Recipefy.EndToEnd/bin/Debug/net10.0/playwright.ps1 install chromium
```

No PowerShell? Use the Node driver that Playwright bundles instead:

```bash
node tests/Recipefy.EndToEnd/bin/Debug/net10.0/.playwright/package/cli.js install chromium
```

Run the tests:

```bash
dotnet test tests/Recipefy.EndToEnd
```

