---
paths:
  - "BookTracker.Api/Data/**/*.cs"
---
# API Data access conventions
- Parameterized queries / EF LINQ only: never build SQL by string concatenation.
- Async all the way: use the async EF APIs and thread `CancellationToken` through.
- Schema changes go through EF Core migrations: in `BookTracker.Data`.
