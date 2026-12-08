# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project description

**Purpose:** BookTracker is a REST API for tracking books and their authors. Each book belongs to one author, and an author
can have many books. It's the sample app for the .NET AI with Claude Workshop. This directory is checkpoint **c0**, where
the workshop starts. Sibling checkpoints `src/c1`–`src/c10` are the same solution after each lab. Edit only the
checkpoint you were asked to work on.

**Stack:**
- **.NET 10** (`net10.0`, with nullable reference types and implicit usings turned on)
- **ASP.NET Core Minimal API** (no controllers)
- **EF Core 10** with **SQLite**
- **xUnit** for tests

## Commands

Run from this directory (`src/c0/BookTracker`):

```bash
# Build
dotnet build BookTracker.sln

# Test (all tests, or one test with --filter)
dotnet test BookTracker.sln
dotnet test BookTracker.sln --filter "FullyQualifiedName~BookServiceTests.CreateAsync_WithUnknownAuthor_ReturnsAuthorNotFound"

# Run (http://localhost:5255)
dotnet run --project BookTracker.Api

# Migrations: add a new one (needs: dotnet tool install --global dotnet-ef)
dotnet ef migrations add <Name> --project BookTracker.Data --startup-project BookTracker.Api
```

Migrations, including the seed data, are applied automatically at startup (`db.Database.Migrate()` in `Program.cs`).
The SQLite file `booktracker.db` is gitignored. The connection string is `ConnectionStrings:BookTracker` in
`BookTracker.Api/appsettings.json`.

Note: the README says OpenAPI is served at `/openapi`, but `Program.cs` doesn't register OpenAPI in this checkpoint.

## Architecture

Project dependency structure:

```text
BookTracker.Core    ← depends on nothing
BookTracker.Data    → Core
BookTracker.Api     → Core, Data
BookTracker.Tests   → Core, Data, Api
```

`Core` defines the repository interfaces, and `Data` implements them, so the domain layer stays free of EF Core.

- **Core**: entities, DTO records (`Dtos/`), service interfaces and implementations (`Services/`), and repository
  interfaces (`Interfaces/IBookRepository`, `IAuthorRepository`). It has no EF Core dependency.
- **Data**: `BookTrackerDbContext`, the repository implementations, migrations, and `SeedData` (applied through
  `HasData`, so changing the seed data needs a migration). `AddBookTrackerData(connectionString)` in
  `DependencyInjection.cs` registers the DbContext and repositories. `BookTrackerDbContextFactory` is for the
  `dotnet ef` design-time tools only.
- **Api**: `Program.cs` registers the services and calls `Map*Endpoints()`. Each endpoint group is an extension method
  in `Endpoints/` that uses `MapGroup` and returns typed `Results<...>` built with `TypedResults`.

Request flow: endpoint → `I*Service` (maps entities to DTOs and enforces domain rules) → `I*Repository` → EF Core.
Services return outcome types instead of throwing, and endpoints `switch` on them to choose the HTTP status:
- `BookMutationResult` / `BookMutationStatus`: create/update returns a 404 for a missing book and a `ValidationProblem`
  (400) on `authorId` for a missing author.
- `AuthorDeleteStatus`: deleting an author returns a 409 if the author still has books (the FK also uses `DeleteBehavior.Restrict`).

Data model: each `Book` has exactly one `Author` (through `AuthorId`), and an author has many books. `BookDto` embeds an `AuthorDto`.

Tests are unit tests of the services against hand-written in-memory fakes of the repository interfaces (see
`BookServiceTests.cs`). `Program` is a `public partial class`, so integration tests can use `WebApplicationFactory<Program>`
(the `Mvc.Testing` package is already referenced).

## Conventions

- Endpoints never return EF entities. They return DTO records from `BookTracker.Core/Dtos`.
- Keep endpoints thin: parse → validate → call a service → map → typed `Results<...>`.
- All data access is async. Pass the `CancellationToken` all the way through.
- Use parameterized queries only. No SQL built by string concatenation.
- Wire every new endpoint group's `Map…Endpoints` call in `Program.cs`.
- Make schema changes through EF Core migrations in `BookTracker.Data`.

## Intentional teaching gaps

This checkpoint contains deliberate flaws that workshop attendees find and fix in the labs: missing validation, a SQL
injection hole in `BookRepository.SearchByTitleAsync` (it uses `FromSqlRaw` with interpolation), and missing
observability. Reading Progress is intentionally missing because Lab 4 (`c4`) builds it. Don't fix these gaps unless
you're asked to. You can point them out.
