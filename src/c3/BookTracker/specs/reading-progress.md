# Spec: Reading Progress

Status: Draft · Implements: `proposed-issues/reading-progress.md` · Target lab: Day 1 Lab 4 (C4)

---

## 1. Context & scope

BookTracker catalogs books, authors and reviews, but can't record how far a reader has gotten in a
book. This feature adds a **Reading Progress** record that tracks:

- the **current page**,
- the **reading status** (`WantToRead` → `Reading` → `Completed`),
- the **start date** (`StartedOn`) and **finish date** (`FinishedOn`).

There is **exactly one progress record per book**. A book with no record yet is treated as
`WantToRead` at page 0 with no dates (see §2).

**In scope**

- `ReadingProgress` entity, DTOs, and `IReadingProgressService` in **BookTracker.Core**.
- Repository, EF configuration, and the `AddReadingProgress` migration in **BookTracker.Data**.
- `Endpoints/ReadingProgressEndpoints.cs` and DI wiring in **BookTracker.Api**.
- Rule and transition tests in **BookTracker.Tests**.

**Out of scope**

- **Per-user progress.** There are no users; progress belongs to the book.
- **History / audit.** Only the current state is stored. Earlier pages, statuses and dates are
  overwritten and not kept.
- **Partial-page tracking.** Pages are whole integers. No percentages, locations or fractional pages.
- Re-reading or resetting a completed book (follows from "Completed is terminal", §4).
- Reconciling progress when `Book.TotalPages` is edited later.

---

## 2. API contract

Both routes sit under `/api/books/{id:int}/reading-progress`, grouped in
`ReadingProgressEndpoints.cs` with tag `ReadingProgress`. Handlers stay thin: they validate the
shape of the request, call `IReadingProgressService`, and map the result to `TypedResults`. They
accept and return DTOs only, never EF entities.

### DTOs (`BookTracker.Core/Dtos/ReadingProgressDtos.cs`)

```csharp
public enum ReadingStatus { WantToRead, Reading, Completed }

public record ReadingProgressDto(
    int BookId,
    ReadingStatus Status,      // serialized as a string: "WantToRead" | "Reading" | "Completed"
    int CurrentPage,
    int TotalPages,            // read from Book.TotalPages, never stored on the progress record
    DateOnly? StartedOn,       // "yyyy-MM-dd" or null
    DateOnly? FinishedOn);

public record UpdateReadingProgressRequest(
    ReadingStatus Status,
    int? CurrentPage);         // optional; omitted = keep the current page
```

The status enum is serialized with `JsonStringEnumConverter`. A status string that isn't one of
the three values fails binding and returns **400**.

### `GET /api/books/{id}/reading-progress`

| Outcome | Status | Body |
|---|---|---|
| Book exists and has a progress record | **200** | `ReadingProgressDto` |
| Book exists, no progress record yet | **200** | Default `ReadingProgressDto`: `WantToRead`, page `0`, both dates `null`. Nothing is written. |
| Book does not exist | **404** | none |

### `PUT /api/books/{id}/reading-progress`

The record is created on the first PUT for a book and updated after that (upsert).

| Outcome | Status | Body |
|---|---|---|
| Valid update | **200** | Updated `ReadingProgressDto` |
| Invalid page, illegal transition, or record already `Completed` | **400** | `ValidationProblem` with the offending field (`currentPage` or `status`) and a message |
| Book does not exist | **404** | none |

Example:

```http
PUT /api/books/7/reading-progress
Content-Type: application/json

{ "status": "Reading", "currentPage": 42 }
```

```json
200 OK
{ "bookId": 7, "status": "Reading", "currentPage": 42, "totalPages": 320,
  "startedOn": "2026-12-08", "finishedOn": null }
```

---

## 3. Data model & persistence

### Entity (`BookTracker.Core/Entities/ReadingProgress.cs`)

| Property | Type | Notes |
|---|---|---|
| `Id` | `int` | Primary key |
| `BookId` | `int` | FK → `Books.Id`, **unique index**, cascade delete |
| `Book` | `Book?` | Navigation |
| `Status` | `ReadingStatus` | Stored as a **string** via `HasConversion<string>()`, max length 20, required |
| `CurrentPage` | `int` | Required |
| `StartedOn` | `DateOnly?` | Nullable |
| `FinishedOn` | `DateOnly?` | Nullable |

- **One row per `BookId`.** The unique index on `BookId` enforces this in the database, not only in
  code.
- **`TotalPages` is not stored.** It always comes from `Book.TotalPages`, both when validating and
  when building the DTO, so the two values can't drift apart.
- `Status` is stored as a string so the database stays readable and adding or reordering enum
  members doesn't silently remap existing rows.

### EF Core

- Add `DbSet<ReadingProgress> ReadingProgress` to `BookTrackerDbContext` and configure it in
  `OnModelCreating` (unique index, string conversion, FK and cascade delete).
- Generate the migration from `src/c3/BookTracker`:

  ```bash
  dotnet ef migrations add AddReadingProgress --project BookTracker.Data --startup-project BookTracker.Api
  ```

- The migration must create only the `ReadingProgress` table and its index. It must not touch
  existing tables.
- Data access uses async EF LINQ with the `CancellationToken` passed through. No raw SQL.

---

## 4. Business rules

These rules live in `ReadingProgressService` in **BookTracker.Core**. Endpoints don't contain them.
"Today" comes from an injected `TimeProvider`, taken as `DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime)`,
so tests can fix the date.

**R1. Forward-only status.** The order is `WantToRead (0) → Reading (1) → Completed (2)`.

| From \ To | WantToRead | Reading | Completed |
|---|---|---|---|
| *(no record)* / WantToRead | ✅ | ✅ | ❌ skip |
| Reading | ❌ backward | ✅ | ✅ |
| Completed | ❌ | ❌ | ❌ terminal |

A transition to the same status is allowed while the book isn't `Completed`. It is how the page
gets updated (for example `Reading → Reading` with a new `currentPage`).

**R2. Page bounds.** `CurrentPage` must satisfy `0 ≤ CurrentPage ≤ Book.TotalPages`, with both ends
inclusive. This applies to every page the client supplies, whatever the target status.

**R3. Entering `Reading`.** On a transition *into* `Reading` from another status, `StartedOn` is
set to today. `Reading → Reading` doesn't change `StartedOn`.

**R4. Entering `Completed`.** On the transition `Reading → Completed`:
- `FinishedOn` is set to today.
- `CurrentPage` is set to `Book.TotalPages`. A supplied `currentPage` is still bounds-checked
  under R2 and then replaced by `TotalPages`.
- `StartedOn` is kept as it was.

**R5. Terminal.** Once a record is `Completed`, every PUT returns 400 and leaves the record as it
is.

**R6. Order of checks.** Book exists (else 404), then not terminal (R5), then the transition is
legal (R1), then the page is in bounds (R2), then apply R3 and R4 and save. Nothing is written
unless every check passes.

**Service result.** Following `BookMutationResult`, the service returns a
`ReadingProgressResult(Status, Dto, Error)` with status `Success | BookNotFound | Invalid`. The
endpoint maps these to 200, 404 and 400.

---

## 5. Tests required

Add `BookTracker.Tests/ReadingProgressServiceTests.cs`. Use a fixed `TimeProvider` and a book with
`TotalPages = 300`.

**Page bounds (R2)**
1. `CurrentPage = 0` is accepted.
2. `CurrentPage = 300` (equal to TotalPages) is accepted.
3. `CurrentPage = -1` is rejected (400 / `Invalid`).
4. `CurrentPage = 301` is rejected.
5. Omitting `currentPage` keeps the stored page.

**Transitions (R1, R5)**
6. No record → `WantToRead` creates the record with page 0 and no dates.
7. No record → `Reading` is allowed and creates the record.
8. `WantToRead → Reading` is allowed.
9. `Reading → Completed` is allowed.
10. `Reading → Reading` updates the page and leaves `StartedOn` unchanged.
11. `WantToRead → Completed` is rejected (skip).
12. No record → `Completed` is rejected (skip).
13. `Reading → WantToRead` is rejected (backward).
14. `Completed → Reading` and `Completed → WantToRead` are rejected.
15. `Completed → Completed` is rejected (terminal), and the record is unchanged.

**Date stamping and pinning (R3, R4)**
16. Entering `Reading` sets `StartedOn` to the fixed today, and `FinishedOn` stays null.
17. Entering `Completed` sets `FinishedOn` to today and keeps `StartedOn`.
18. Entering `Completed` with `currentPage = 120` stores `CurrentPage = 300`.
19. Entering `Completed` with `currentPage = 999` is rejected (bounds are checked before pinning).

**Persistence and lookup**
20. An unknown book returns `BookNotFound` for both GET and PUT.
21. GET on a book with no record returns the default DTO and writes no row.
22. The DTO's `TotalPages` comes from `Book.TotalPages`.
23. A rejected update leaves the stored record unchanged (no partial writes).
24. Two PUTs for the same book leave one row (upsert, unique `BookId`).

---

## 6. Prohibitions & acceptance

### Prohibitions

- **No skipping to `Completed`.** `Completed` can only be reached from `Reading`.
- **`Completed` is terminal.** No change of status, page or dates after completion.
- **No out-of-bounds pages.** `CurrentPage` is never below 0 or above `Book.TotalPages`, whether
  stored or returned.
- No backward transitions.
- Don't store `TotalPages` on `ReadingProgress`.
- Don't store `Status` as an integer.
- No business rules in endpoint handlers. Don't return EF entities from endpoints.
- No raw or string-built SQL. Don't change the schema outside the `AddReadingProgress` migration.
- Don't read the clock directly (`DateTime.Now` / `DateTime.UtcNow`) in the service. Use
  `TimeProvider`.

### Acceptance

- [ ] `GET` and `PUT /api/books/{id}/reading-progress` behave as described in §2, returning only
      200, 400 and 404.
- [ ] The `AddReadingProgress` migration creates the table with a unique index on `BookId`, a
      string `Status` column and nullable `DateOnly` columns, and nothing else.
- [ ] Rules R1–R6 are enforced in `ReadingProgressService`.
- [ ] All tests in §5 pass, and `dotnet build` and `dotnet test` are green.
- [ ] New endpoints follow `.claude/rules/api-endpoints.md`, and data access follows
      `.claude/rules/data-access.md`.
