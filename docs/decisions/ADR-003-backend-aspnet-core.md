# ADR-003: Backend — ASP.NET Core on .NET 10 (C#)

- Status: Accepted
- Date: 2026-11-26

## Context

FleetOps needs a backend service that exposes REST endpoints to the mobile app, accepts telemetry from a simulator, enforces authentication and resource-level authorization, persists data, and pushes changing vehicle information to connected clients in real time. The assignment leaves language and framework open. The job posting emphasizes C#/.NET, REST APIs and relational databases.

## Decision

Implement the backend as an ASP.NET Core Web API in C#, targeting .NET 10 (current LTS).

Database, data access and real-time delivery are recorded in separate ADRs.

## Alternatives Considered

- **Node.js (e.g. Fastify + Prisma):** fast to build with prior experience, same language as the mobile client. Weaker alignment with the role's stack; real-time would rely on a third-party library (e.g. Socket.IO).
- **Java (Spring Boot):** mature and capable, but no advantage here and no alignment with the role.
- **Go:** strong for high-throughput ingestion, but less built-in support for the auth, ORM and real-time needs of this scope.

## Rationale

- Built-in, mature support for what the problem needs: authentication (JWT bearer), endpoint authorization (`RequireAuthorization`; roles and assignments are applied by the access rule, see ADR-008), dependency injection, `ProblemDetails` / `ValidationProblem` results for explicit request validation, structured logging, background services (`BackgroundService` for stale-telemetry detection) and real-time messaging (SignalR, first-party).
- `async`/`await` with asynchronous I/O suits concurrent telemetry ingestion and database access.
- Integration testing with `WebApplicationFactory` allows testing the full HTTP pipeline, including authorization, in-process.
- .NET 10 is an LTS release, appropriate for a codebase meant to be maintained.
- Aligns with the role's stack, so the solution and its trade-offs can be discussed in the team's own terms.

## Consequences

- Backend and mobile use different languages (C# / TypeScript); the API contract must be documented explicitly. It is written down in `docs/architecture/api-contract.md` (REST, SignalR and ingestion), with `FleetOps.Api.http` for manual requests; no OpenAPI document is generated.
- The simulator can be a small .NET console app sharing the language but not code with the backend (see ADR-001: components communicate only through the contract).
