# ADR-004: Backend structure — single project, feature-based folders

- Status: Accepted
- Date: 2026-11-26

## Context

The backend has a small number of capabilities: authentication, drone queries, telemetry ingestion, flight history and real-time delivery. The assignment explicitly warns against unnecessary complexity, but also asks for maintainability and for the solution to accommodate change (e.g. a real device protocol replacing the simulator's HTTP ingestion).

## Decision

Use a single ASP.NET Core project (`FleetOps.Api`) organized by feature, plus a test project:

```
backend/
  src/FleetOps.Api/
    Features/
      Auth/          login and /me endpoints, login and token services
      Drones/        drone endpoints, drone query service, DroneAccess (the access rule)
      Telemetry/     ingestion endpoint, TelemetryMessage (contract + validation), TelemetryIngestionService
      Flights/       flight history and track endpoints, flight query service
      Connectivity/  staleness service and its background monitor (no endpoints)
    Realtime/        SignalR hub and notifier
    Data/            DbContext, entities, migrations, seed
    Common/          email normalization, startup configuration checks
  tests/FleetOps.Api.Tests/
```

Within each feature, endpoints are thin transport adapters; business rules live in services. Endpoints handle HTTP concerns (binding, authentication, mapping results to status codes) and delegate to the service.

## Alternatives Considered

- **Clean / Onion Architecture (separate Domain, Application, Infrastructure, Api projects):** strong isolation for large, long-lived systems. At this scope it adds projects, interfaces and mapping layers without a matching benefit — the kind of complexity the assignment asks to avoid.
- **Classic layered folders (Controllers / Services / Repositories):** simple, but spreads each feature across several folders and encourages a generic repository layer on top of EF Core that adds little.

## Rationale

- Keeps the core principle of Clean Architecture — business logic independent of transport — without its ceremony.
- Transport independence is concrete: `TelemetryIngestionService` does not know whether telemetry arrived over HTTP. A future MQTT listener would call the same service; validation, ordering, idempotency, persistence and broadcasting are not duplicated. Validation is defined once, on the message record (`TelemetryMessage.Validate`), and is called by the HTTP endpoint before the service; the service expects a validated message, so a second transport must call `Validate` as well (and do its own sender authentication, as the endpoint does with the gateway key).
- Services can be unit-tested without HTTP; endpoints are covered by integration tests through `WebApplicationFactory`.
- A feature's code is found in one place, which keeps the codebase easy to navigate for a reviewer.

## Consequences

- EF Core `DbContext` is used directly in services (no repository abstraction). Accepted: EF Core already provides unit of work and repository patterns; the integration tests run against PostgreSQL.
- If the domain grows, `Domain` and `Application` can be extracted into separate projects along the existing feature boundaries.
- Discipline is required: no business rules inside endpoint handlers or the SignalR hub.
