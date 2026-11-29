# ADR-006: Database — PostgreSQL with EF Core

- Status: Accepted
- Date: 2026-11-26

## Context

FleetOps stores users, drones, access assignments, current drone state, flights and a growing stream of telemetry. Data must survive backend restarts. The data is relational (users ↔ assignments ↔ drones ↔ flights ↔ telemetry) and some rules depend on database guarantees: uniqueness for idempotent ingestion and safe concurrent updates of current state.

## Decision

- PostgreSQL (official Docker image) as the single database.
- Entity Framework Core with the Npgsql provider for data access, using code-first migrations.
- Migrations are applied automatically at startup in `Development` (so `docker compose up` yields a ready system); seed data runs only in `Development`. Both are switched on by `Database:MigrateOnStartup=true`, which `appsettings.Development.json` sets; the backend refuses to start if the flag is set outside `Development`. The seed runs only into an empty `users` table.
- `drone_states.version` is configured as a concurrency token so two concurrent updates of the same drone cannot silently overwrite each other.
- Integration tests run against a real PostgreSQL instance (Testcontainers), not an in-memory provider.

## Alternatives Considered

- **SQL Server:** first-class with EF Core, but a heavier container and no advantage here.
- **SQLite:** simplest setup, but weaker concurrency and type semantics (e.g. `timestamptz`), and tests would diverge from the real database.
- **Time-series database (TimescaleDB, InfluxDB) for telemetry:** suited to high-volume telemetry analytics; unnecessary at this scale. TimescaleDB is a PostgreSQL extension, so it remains an upgrade path.
- **Document database (MongoDB):** the model is relational and access rules join across entities.
- **EF Core in-memory provider for tests:** fast, but does not enforce unique constraints or concurrency tokens — exactly the behavior the tests must verify.

## Rationale

- Relational model and constraints match the domain; the unique index `(drone_id, message_id)` makes duplicate detection a database guarantee rather than an application check.
- PostgreSQL is reliable, free, runs identically in Docker locally and in CI, and is listed in the role's stack.
- EF Core keeps queries typed, provides migrations and unit-of-work, and integrates with ASP.NET Core DI. No extra repository layer is added (see ADR-004).

## Consequences

- Docker is required to run the system and the integration tests.
- `telemetry_records` grows without bound; retention and time-based partitioning are documented as out of scope.
- Auto-migration at startup is a development convenience; production would run migrations as a separate deployment step.
