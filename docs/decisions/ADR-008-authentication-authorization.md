# ADR-008: Authentication and authorization

- Status: Accepted
- Date: 2026-11-26

## Context

Employees of an operations team use the mobile app; each must see only the vehicles they are permitted to see, and this must be enforced by the backend, not only by the UI. Telemetry senders (gateways) are machines, not users. The detailed permission model was not specified; a clarification question was sent and the assumption below is used meanwhile.

## Decision

**Users**
- No self-signup: this is an internal operations tool; accounts are created by administrators (or come from corporate SSO in a real deployment). Demo users are seeded in `Development` (1 Admin, 2 Operators).
- Passwords are hashed with ASP.NET Core `PasswordHasher`.
- `POST /api/auth/login` issues a JWT (HS256) with user id and role claims; lifetime 8 hours (one shift). No refresh tokens.

**Authorization model (assumption)**
- `Admin`: sees all drones; may assign and unassign drones (Should).
- `Operator`: sees only drones assigned to them via `drone_assignments`.
- One access rule in the backend (e.g. a `DroneAccess` service exposing the set of visible drone ids for a user) is used by every REST query and by the SignalR hub when building groups. Queries filter by this set in the database, not after loading.
- Not-permitted resources return `404` to avoid disclosing existence.

**Machines**
- Gateways authenticate with a gateway key header on the ingestion endpoint only. Gateway credentials cannot call user endpoints, and user tokens cannot submit telemetry.

## Alternatives Considered

- **ASP.NET Core Identity (full):** user management, lockout, tokens; more surface than needed for seeded users and a JWT login.
- **External identity provider (Keycloak, Microsoft Entra ID, Auth0):** the right choice for a real company (SSO, MFA, central offboarding); adds infrastructure beyond this scope.
- **Supabase Auth:** managed auth with a hosted dependency; not needed for a self-contained local solution.
- **Pure role-based access (no assignments):** simpler, but cannot express "operator X is responsible for these drones".
- **Refresh tokens:** better UX for long sessions; out of scope, 8-hour tokens cover a shift.

## Rationale

- Combines roles (coarse) with assignments (per-resource), matching how field operations teams assign operators to vehicles.
- A single access rule prevents REST and SignalR from drifting apart.
- Separating human and machine authentication limits the impact of a leaked credential.

## Consequences

- Integration tests must cover: operator cannot list/get/see flights of unassigned drones (REST, `404`); operator does not receive SignalR events for unassigned drones; telemetry endpoint rejects missing/invalid gateway keys; user tokens are rejected on ingestion.
- Token revocation before expiry is not supported (no refresh/blacklist); documented.
- Access changes during an open SignalR connection apply after the client reconnects (see ADR-007).
