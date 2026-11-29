# ADR-008: Authentication and authorization

- Status: Accepted
- Date: 2026-11-26

## Context

Employees of an operations team use the mobile app; each must see only the vehicles they are permitted to see, and this must be enforced by the backend, not only by the UI. Telemetry senders (gateways) are machines, not users. The detailed permission model was not specified; a clarification question was sent and the assumption below is used meanwhile.

## Decision

**Users**
- No self-signup: this is an internal operations tool; accounts are created by administrators (or come from corporate SSO in a real deployment). Demo users are seeded in `Development` (1 Admin, 2 Operators).
- Passwords are hashed with ASP.NET Core `PasswordHasher`.
- `POST /api/auth/login` issues a JWT (HS256) with the claims `sub` (user id), `email`, `role` and `jti`; issuer `fleetops`, audience `fleetops-mobile`, validated with 30 s clock skew; lifetime 8 hours (one shift). No refresh tokens. Emails are stored trimmed and lower-cased, so login is case-insensitive; an unknown email and a wrong password give the same `401`.

**Authorization model (assumption)**
- `Admin`: sees all drones; may assign and unassign drones (Should).
- `Operator`: sees only drones assigned to them via `drone_assignments`.
- One access rule in the backend (`DroneAccess.VisibleDrones(user)`, which returns a composable query of the drones the user may see) is used by every REST query and by the SignalR hub when building groups. Queries filter by it in the database, not after loading.
- Not-permitted resources return `404` to avoid disclosing existence.

**Machines**
- Gateways authenticate with a gateway key header on the ingestion endpoint only. Gateway credentials cannot call user endpoints, and user tokens cannot submit telemetry.

### Update 2026-11-29: admin assignment actions not built

- The Should items were not built: there are no assign/unassign endpoints, and no `AccessChanged` event (see `api-contract.md`). Admin management actions are out of scope for this delivery (decided 2026-11-28).
- Assignments come from the Development seed (operator1 → UAV-01, UAV-02, UAV-05; operator2 → UAV-03, UAV-04). The access model itself is unchanged: Admin sees all drones, Operator only assigned ones.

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
