# ADR-005: Configuration and secrets

- Status: Accepted
- Date: 2026-11-26

## Context

The system needs secrets: a JWT signing key, a database password and a gateway key that the simulator uses to authenticate telemetry. The repository may become public in the future. A reviewer must be able to run the solution locally with minimal friction, ideally `cp .env.example .env` followed by `docker compose up`.

## Decision

- Code is shared; configuration and secrets come from the environment (Twelve-Factor style).
- Real secrets are never committed. `.env` is git-ignored; the repository contains only `.env.example`.
- `.env.example` contains **development-only** defaults whose names state their purpose, e.g. `JWT_SIGNING_KEY=dev-only-change-me-not-for-production-...`. They protect nothing beyond a local Docker demo.
- **Fail fast on startup:** the backend refuses to start if
  - the signing key is missing,
  - the signing key is shorter than 256 bits (32 bytes), the minimum for HS256,
  - a `dev-only` key is used outside the `Development` environment.

  The same check applies to the gateway key. `ASPNETCORE_ENVIRONMENT` defaults to `Production` when unset, so a missing setting fails safe.
- **Accepted dev-only exception:** `appsettings.Development.json` contains a development connection string (`localhost:5432`, password `dev-only-fleetops`, matching `.env.example`) so that `dotnet run` works without extra setup. Machine-specific overrides (e.g. a different host port) go to `dotnet user-secrets` or the `ConnectionStrings__FleetOps` environment variable; the backend container receives its own connection string from Compose (host `postgres`).
- **Demo credentials** (seeded users such as `admin@fleetops.local`) are documented in the README. They are demo data, not secrets; passwords are stored hashed, and seeding runs only in `Development`.

## Alternatives Considered

- **Commit real-looking secrets in `appsettings.json`:** zero friction, but leaks into Git history permanently and normalizes an unsafe practice.
- **Require the reviewer to generate keys manually:** safest, but adds setup friction to an assignment that must run with clear, short instructions.
- **`dotnet user-secrets`:** good for local non-container development, but does not flow into Docker Compose without extra steps.
- **Secret manager (Azure Key Vault, AWS Secrets Manager, Kubernetes Secrets):** the right choice for a real deployment; out of scope since there is no cloud deployment.

## Rationale

- Git history is permanent and public repositories are scanned automatically for leaked keys.
- Each environment should have its own values so that one leak does not compromise others, and keys can be rotated without code changes.
- Labeled dev-only defaults keep local setup to one copy command while making misuse visible; the startup check turns a dangerous misconfiguration into an immediate, obvious failure.

## Consequences

- An integration test starts the application in `Production` with a `dev-only` key and asserts that startup fails.
- README documents the copy step, the environment variables and the demo credentials.
- A production deployment would source secrets from a secret manager; noted under "intentionally left out".
