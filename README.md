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
