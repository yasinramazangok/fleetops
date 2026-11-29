# FleetOps — guidance for Claude Code

FleetOps is a UAV fleet monitoring platform built as a five-day technical assignment: a backend service, a mobile app and a telemetry simulator. Telemetry is simulated. The goal is a **small, coherent, working, tested** solution — not an enterprise platform.

Read before writing code:
- `docs/architecture/data-model.md` — tables, telemetry ingestion rules, connectivity rules
- `docs/architecture/api-contract.md` — ingestion endpoint, REST endpoints, SignalR events, reconnection behavior
- `docs/decisions/ADR-*.md` — accepted decisions and their reasons

These documents are the source of truth. **Do not change a decision silently.** If implementation reveals a problem with a decision, stop and explain it so the document can be updated first.

## Stack

| Part | Technology |
|---|---|
| Backend | ASP.NET Core, C#, .NET 10, Minimal APIs grouped per feature |
| Database | PostgreSQL + EF Core (Npgsql), code-first migrations |
| Real-time | SignalR hub `/hubs/fleet` |
| Auth | JWT bearer (HS256), roles `Admin` / `Operator` + drone assignments |
| Simulator | .NET 10 console app, sends telemetry over HTTP |
| Mobile | React Native (Expo) + TypeScript, `@microsoft/signalr`, `react-native-maps` |
| Tests | xUnit, `WebApplicationFactory`, Testcontainers (PostgreSQL) |
| Local run | Docker Compose: postgres + backend + simulator; `docker compose up --build`, no `.env` needed |

## Repository layout

```
backend/
  src/FleetOps.Api/                               Dockerfile (build context: backend/)
    Features/{Auth,Drones,Telemetry,Flights}/   endpoints (thin) + services (rules); Drones/DroneAccess = the access rule
    Features/Connectivity/                        staleness service + background monitor (no endpoints)
    Realtime/                                     FleetHub, SignalR notifier
    Data/                                         DbContext, entities, migrations, seed
    Common/                                       email normalization, startup configuration checks
    FleetOps.Api.http                             manual requests (the contract itself is docs/architecture/api-contract.md; no OpenAPI)
  tests/FleetOps.Api.Tests/
simulator/
  FleetOps.Simulator/                             Program (HTTP + loop), Fleet, DroneSimulation, ScenarioDirector, RetryPolicy, TelemetryMessage, Dockerfile (context: simulator/)
  FleetOps.Simulator.Tests/
mobile/
docs/
docker-compose.yml
.env.example
```

Components never reference each other's code. They communicate only through the API contract.

## Rules

**Architecture**
- Single backend project, feature folders (ADR-004). No Clean/Onion multi-project split, no generic repository layer, no MediatR, no AutoMapper.
- Endpoints are thin: bind, authorize, call a service, map the result to HTTP. Business rules live in services. The SignalR hub contains no business rules.
- `TelemetryIngestionService` must not depend on HTTP types (transport-independent).
- Use `DbContext` directly in services. Use `version` on `drone_states` as an EF concurrency token.
- One access rule (drone visibility per user) used by every REST query and by the hub when assigning groups. Filter in the database query. Not-permitted resources return `404`.

**Security**
- Never commit secrets. Configuration comes from environment variables; `.env` is git-ignored and optional. `docker-compose.yml` has the same `dev-only-…` defaults as `.env.example` (`${VAR:-default}`); keep both in step.
- Fail fast at startup: missing key, key < 32 bytes, or a `dev-only` key outside Development → throw.
- Do not log tokens, passwords, gateway keys, or query strings on `/hubs/fleet`.
- Gateway key protects only `POST /api/telemetry`; user JWTs are not accepted there.

**Data and time**
- All timestamps UTC (`DateTimeOffset` / `timestamptz`).
- Migrations and seed run automatically only in Development: they run when `Database:MigrateOnStartup` is `true` (set in `appsettings.Development.json`), and startup throws if the flag is set outside Development. Seed creates users, drones and assignments only — no drone_states; a drone has no state until its first telemetry.

**Code style**
- English for code, comments, commit messages and docs. User-facing mobile text is Turkish, kept in one place (`mobile/src/strings.ts`); the seeded drone model names are Turkish display data as well.
- Nullable reference types on, warnings treated seriously; `async` all the way; pass `CancellationToken`.
- Errors as `ProblemDetails` (framework `AddProblemDetails` + `UseStatusCodePages`; endpoints return `TypedResults.Problem` / `ValidationProblem`).
- Keep it simple and readable; no speculative abstractions.
- Every method has a short doc comment (what it does, and why/which rule where it matters); names stay descriptive and comments don't restate the code.

**Tests (required for rules, not optional)**
- Ingestion: validation, unknown drone, duplicate → idempotent, out-of-order → history only, flight open/close.
- Authorization: operator cannot see unassigned drones/flights (REST `404`); operator receives no SignalR events for unassigned drones; telemetry rejects missing/wrong gateway key and user tokens.
- Connectivity: Online → Stale → Offline transitions.
- Startup config check fails for a `dev-only` key in Production.
- Integration tests use a real PostgreSQL via Testcontainers, not the in-memory provider.
- Run: `dotnet test backend/FleetOps.slnx` (Docker must be running). CI in `.github/workflows/backend-ci.yml`.

## Simulator

- Acts as a field gateway for 5 drones (serials `FO-UAV-0001` … `0005`), sends one message per drone every ~2 s to `POST /api/telemetry` with `X-Gateway-Key`.
- `FO-UAV-0005` joins late: it sends nothing for the first 120 s after the simulator starts, to show a newly registered drone coming online (no state until its first message).
- Flight lifecycle per drone: `Idle → TakingOff → InFlight → Returning → Landing → Idle`; position moves along a simple path around the home point; battery decreases; altitude/speed go to 0 when idle.
- Scenarios (on by default, `SIM_SCENARIOS=off` for the plain cycle), each tagged in the output line: low battery → early return (`FO-UAV-0003` has a worn battery: charges to 55 %, drains 5× faster, returns at 25 %, recharges in Idle); signal loss on a fixed schedule (first gap 60 s after start, then every 3 min, rotating through the joined drones in fleet order; the drone stops sending for 20 s, then resumes; one drone at a time; the flight model keeps running); occasional random duplicate (resend same `messageId`); occasional random out-of-order (hold a message back, send it after the next one). Signal-loss schedule and duration and the duplicate/out-of-order chances (1 % each per drone and tick) are named constants in `ScenarioDirector`; the battery profiles, low-battery threshold and phase timings in `DroneSimulation`; the late join, the worn-battery drone and the per-drone start stagger (25 s) in `Fleet`.
- Deterministic: signal loss by schedule; duplicate/out-of-order from one `Random` seeded from `SIM_SEED`; same seed → same scenario decisions in the same order. Decision logic (`ScenarioDirector`, `DroneSimulation`, `RetryPolicy`) has no HTTP; `Program.cs` only executes it.
- Retries network errors, timeouts and 5xx with the same `messageId`, up to 3 times (0.5 s, 1 s, 2 s); never 4xx. A drone whose previous send is still running skips that tick, so one drone's retries never delay the others.
- Configuration via environment: `API_BASE_URL`, `GATEWAY_KEY`, `SIM_INTERVAL_MS` (default 2000, minimum 200), `SIM_SEED` (default fixed), `SIM_SCENARIOS` (`on`/`off`). A missing or invalid value is reported and the simulator exits with code 1.
- In Compose: `API_BASE_URL=http://backend:8080`, starts after the backend healthcheck (`/health`) passes; stops cleanly on SIGTERM.
- Tests: `simulator/FleetOps.Simulator.slnx` (unit tests only, no backend); CI in `.github/workflows/simulator-ci.yml`.

## Mobile

- Screens: Login → Drone list (status, connectivity, battery, last seen; optional counters) → Drone detail (state + map marker + flights) → Flight detail (track on map / list).
- Backend URL: `EXPO_PUBLIC_API_URL` if set; otherwise, in development, derived from the Metro host Expo Go loaded the bundle from (`Constants.expoConfig.hostUri` → `http://<host>:5210`). Never hard-coded `localhost`. `mobile/.env` is optional.
- Token stored with `expo-secure-store`. On `401` → back to login.
- Real-time: one SignalR connection after login; `withAutomaticReconnect`; fetch snapshot (`GET /api/drones`) on connect, on `onreconnected` and on app foreground; apply a state only if its `version` is greater than the stored one. Banners (Turkish text in `strings.realtime`): "reconnecting" while automatic reconnect runs, "Connection lost — data may be outdated" after it gives up (`onclose`); the app then keeps retrying in the background (2 s, doubling, at most 30 s) and retries at once when it returns to the foreground.
- No hard-coded sample data presented as live data.
- Tests: Jest + `jest-expo`, unit tests of pure logic only (no component, snapshot or E2E tests), in `__tests__/` folders next to the code — never under `src/app/` (expo-router would treat them as routes). Import `describe`/`it`/`expect`/`jest` from `@jest/globals` (TypeScript 6 does not load `@types/*` globals). Inject `now` or stub `Date.now`; mock native modules (`expo-secure-store`, `expo-constants`); no timers or network. Builders in `src/testing/fixtures.ts`. From `mobile/`: `npm test`, `npx tsc --noEmit`, `npx expo lint`. CI in `.github/workflows/mobile-ci.yml`.

## Workflow

- Commit small, focused changes with Conventional Commits (`feat:`, `fix:`, `test:`, `docs:`, `chore:`). Default branch is `master`.
- ADR files in `docs/decisions/` may be untracked; when a change implements an ADR, include that ADR file in the same commit.
- Before finishing a task: build, run tests, and state what was verified and what was not.
