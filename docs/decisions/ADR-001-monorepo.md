# ADR-001: Single repository (monorepo)

- Status: Accepted
- Date: 2026-11-26

## Context

FleetOps consists of a backend service, a mobile application and a telemetry simulator. All three are developed by one person, share a single API contract (REST endpoints, SignalR messages, telemetry payload) and are delivered together as one assignment submission. The reviewer should be able to inspect and run the whole solution with minimal effort.

## Decision

Keep backend, mobile app, simulator and documentation in a single GitHub repository (`fleetops`) with top-level folders `backend/`, `mobile/`, `simulator/` and `docs/`.

## Alternatives Considered

- **Separate repositories per component** (e.g. backend, mobile, docs): clearer ownership and independent release cycles, but adds cross-repository coordination, contract version drift and a more complex setup for the reviewer.

## Rationale

- One owner and one shared contract: a contract change updates backend, mobile and simulator in a single commit.
- One link, one clone, one README and one `docker compose up` for the reviewer.
- One place for CI and one issue list: one workflow per component (`.github/workflows/backend-ci.yml`, `simulator-ci.yml`, `mobile-ci.yml`), each triggered only by changes under its own folder.
- Repository structure should follow team structure. With a single owner there is nothing to gain from splitting.

## Consequences

- Components must not import each other's code directly; they communicate only through the API contract, so the repository can be split later without untangling dependencies.
- Each component keeps its own build and test commands.
- If separate teams or independent release cycles emerge (e.g. a dedicated mobile team publishing through app stores), the mobile app can be moved to its own repository with history preserved (e.g. `git filter-repo`). This would be an adaptation to new conditions, not repayment of technical debt.
