# PROJECT NAME [PENDING]

## Group Names

- Santiago Chaparro
- Alexandra Suarez
- Lilian Vargas
- Mauricio Reyes

## Getting started

Requires the .NET 10 SDK and the `dotnet-ef` tool.

```bash
dotnet ef database update   # creates recipefy.db (SQLite) and applies every migration
dotnet run
```

Run `dotnet ef database update` once after cloning and again whenever a new migration is added; it is not applied automatically.

### Updating your database after pulling new code

`recipefy.db` is a local SQLite file that is not committed to git. When the data model changes, the change comes as a *migration* in `Migrations/`, and every developer has to apply it to their own database after pulling:

1. Stop the running app (Ctrl+C).
2. Run `dotnet ef database update` from the folder you run the app from.
3. Start the app again with `dotnet run`.

Your existing users and recipes are kept. If you see errors such as `no such table: Recipes` or `no such column: IsPublic`, this step was skipped.

What the current migrations add:

| Migration | What it does to an existing database |
|---|---|
| `InitialIdentity` | Users and sign-in tables. |
| `AddRecipes` | A `Recipes` table. Each recipe belongs to a user. |
| `AddCatalogAndFavorites` | An `IsPublic` column on recipes and a `Favorites` table. **Existing recipes become private**, so nothing is shared by surprise. Edit a recipe and tick "Share to the global catalog" to publish it. |

To start over with an empty database (this deletes all local users and recipes):

```bash
rm -f recipefy.db recipefy.db-shm recipefy.db-wal
dotnet ef database update
```

Each git worktree or clone has its own `recipefy.db` (the file lives in the folder you run the app from), so run `dotnet ef database update` in each one you use.

### Demo data (seed)

When you run the app in Development (`dotnet run` does), it fills in demo accounts and recipes (`Data/SeedData.cs`). All four accounts use the password `Qwerty12345.`:

| Username | Email |
|---|---|
| santi | santi.chaparro280@gmail.com |
| maureyes | maureyes.dev@gmail.com |
| lmvt | lmvt.07@gmail.com |
| nasbf | nasbf@gmail.com |

Each one gets 10 recipes: 8 public (they show in the catalog) and 2 private. The seed only adds what is missing: it never duplicates anything on restart, and it leaves alone any of these accounts that already has recipes. If you already signed up with one of these emails, that account keeps its password and gets the 10 recipes only if it has none. To turn it off, set `Database:Seed` to `false` in `appsettings.Development.json`.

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

