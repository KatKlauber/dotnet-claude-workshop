---
paths:
  - "BookTracker.Api/Endpoints/**/*.cs"
---
# API endpoint conventions
- Keep endpoints thin: business logic lives in Core services.
- Accept and return DTOs, never EF entities.
- Validate inputs at the endpoint level before they reach the data layer.
- Async all the way: thread the CancellationToken through.