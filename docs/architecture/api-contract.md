# API Contract

Status: Accepted (2026-11-26)

Three surfaces: telemetry ingestion (gateway → backend), REST (mobile → backend), SignalR (backend → mobile). Errors use RFC 9457 `ProblemDetails`. JSON uses camelCase; timestamps are ISO 8601 UTC.

## 1. Telemetry ingestion

```
POST /api/telemetry
X-Gateway-Key: <key>
```

```json
{
  "messageId": "6f1c2b9e-0d4a-4d7e-9a51-2f0f3c1e8a77",
  "serialNumber": "FO-UAV-0001",
  "recordedAt": "2026-11-27T10:05:02Z",
  "latitude": 36.8121,
  "longitude": 34.6415,
  "altitudeM": 42.5,
  "speedMps": 8.3,
  "headingDeg": 270,
  "batteryPct": 81,
  "status": "InFlight"
}
```

`status`: `Idle` | `TakingOff` | `InFlight` | `Returning` | `Landing`

| Case | Response |
|---|---|
| Accepted | `200 { "result": "accepted" }` |
| Duplicate `messageId` | `200 { "result": "duplicate" }` — safe retries |
| Older than current state | `200 { "result": "outOfOrder" }` — stored in history, current state unchanged |
| Invalid payload | `400` ProblemDetails with field errors |
| Missing / wrong gateway key | `401` |
| Unknown serial number | `422` |

A user JWT does not count: without a valid gateway key the response is `401` (ADR-008).

The checks run in the order key (`401`) → payload (`400`) → serial number (`422`). If a concurrent update of the same drone's state still conflicts after one internal retry, the request fails with `500`; resending the same `messageId` is safe.

Rules: see `data-model.md` → "Telemetry ingestion rules".

## 2. REST (JWT bearer)

| Method | Path | Returns | Roles | Scope |
|---|---|---|---|---|
| POST | `/api/auth/login` | `{ accessToken, expiresAt, user }` | anonymous | Must |
| GET | `/api/auth/me` | `user { id, email, displayName, role }` | any | Must |
| GET | `/api/drones` | `DroneSummary[]` (visible drones + current state) | any | Must |
| GET | `/api/drones/{id}` | `DroneDetail` (identity + current state) | any | Must |
| GET | `/api/drones/{id}/flights?limit=20` | `FlightSummary[]`, newest first | any | Must |
| GET | `/api/flights/{id}/track` | `TrackPoint[]` ordered by `recordedAt` | any | Must |
| PUT | `/api/drones/{id}/assignments/{userId}` | `204` | Admin | Should |
| DELETE | `/api/drones/{id}/assignments/{userId}` | `204` | Admin | Should |

Rules:
- Visibility: Admin sees all drones; Operator sees assigned drones only. One access rule in the backend serves both REST and SignalR.
- A drone (or its flight) the user may not see returns **`404`, not `403`**, so existence is not disclosed.
- Access token lifetime: 8 hours. No refresh tokens. On `401` the app returns to the login screen.
- `POST /api/auth/login`: `400` with field errors if `email` or `password` is missing; `401` with the same message for an unknown email and a wrong password. The email is matched case-insensitively.
- `GET /api/auth/me`: `401` if the token's user no longer exists.
- `GET /api/drones` is ordered by `name`.
- `GET /api/drones/{id}/flights`: `limit` defaults to 20 and must be 1–100, otherwise `400` with a `limit` field error. In-progress flights are included.
- A token that is valid but has no readable `sub` or `role` claim gets `401`.

### Update 2026-11-29: assignment endpoints not built

The two Should endpoints (`PUT` / `DELETE /api/drones/{id}/assignments/{userId}`) were not built. Admin management actions are out of scope for this delivery (decided 2026-11-28); assignments come from the Development seed (`data-model.md` → `users`).

### Shapes

```jsonc
// DroneState (used in REST and SignalR)
{
  "droneId": "uuid",
  "version": 1234,                 // increments on every state change
  "operationalStatus": "InFlight",
  "connectivityStatus": "Online",  // Online | Stale | Offline
  "latitude": 36.81, "longitude": 34.64,
  "altitudeM": 42.5, "speedMps": 8.3, "headingDeg": 270,
  "batteryPct": 81,
  "lastTelemetryAt": "…",          // device time
  "lastReceivedAt": "…",           // server time
  "currentFlightId": "uuid | null"
}

// DroneSummary / DroneDetail
{ "id": "uuid", "name": "UAV-01", "serialNumber": "FO-UAV-0001", "model": "…",
  "homeLatitude": 36.8, "homeLongitude": 34.6, "state": DroneState | null }

// FlightSummary
{ "id": "uuid", "droneId": "uuid", "startedAt": "…", "endedAt": "… | null", "status": "InProgress | Completed" }

// TrackPoint
{ "recordedAt": "…", "latitude": 0, "longitude": 0, "altitudeM": 0, "speedMps": 0, "batteryPct": 0, "status": "…" }
```

## 3. SignalR

```
Hub: /hubs/fleet
Auth: JWT (client accessTokenFactory → access_token query string)
```

Server → client:

| Event | Payload | Scope |
|---|---|---|
| `DroneStateChanged` | full `DroneState` | Must |
| `AccessChanged` | none | Should |

Client → server: **none.** Clients cannot join groups.

### Groups (server-managed)

- In `OnConnectedAsync`, the server reads the user from the token: an operator's connection joins `drone:{id}` for every visible drone; an admin's connection joins only `admins` (every broadcast targets `admins`, and SignalR does not de-duplicate across groups, so joining both would deliver each event twice).
- Broadcast of a drone's state goes to `drone:{id}` (operators assigned to it) and `admins`.
- After joining its groups, the connection receives a `DroneStateChanged` with the current state of every visible drone that has one, so a change committed while the connection was being set up is not missed (duplicates with the snapshot are discarded by the version check).

### Reconnection and state synchronization

- The client uses automatic reconnect. A reconnect is a new connection, so `OnConnectedAsync` rebuilds groups with current permissions.
- On `onreconnected`, on first connect, and when the app returns to the foreground, the client fetches a full snapshot via `GET /api/drones`. This covers anything missed while disconnected, for short and long gaps alike.
- **Ordering:** the client applies a state (from snapshot or event) only if its `version` is greater than the one it holds. Arrival order between snapshot and events does not matter.
- While automatic reconnect is running, the app shows a "reconnecting" banner. If automatic reconnect gives up (`onclose`), the app shows "Connection lost — data may be outdated" and keeps retrying in the background: after 2 s, then doubling up to every 30 s, and at once when the app returns to the foreground. (The banner texts are Turkish in the app; see `mobile/src/strings.ts`.)
- A `401` during negotiate signs the user out, like a `401` on REST.
- Stateful reconnect (.NET 8+) is **not** used: it only covers short gaps; the snapshot covers both, with one mechanism.
- Access revoked while connected (Should): the server sends `AccessChanged` to the user; the client restarts its connection so groups are rebuilt. A short window remains during which events for the revoked drone may still arrive; REST enforces access on every request.

### Update 2026-11-29: `AccessChanged` not built

The `AccessChanged` event (Should) and the client's restart on it were not built, because nothing changes assignments at runtime (no assignment endpoints, see §2). Admin management actions are out of scope for this delivery (decided 2026-11-28). Groups are still rebuilt from current permissions on every new connection, including each reconnect.

### Tests

- Integration test: connect with the .NET SignalR client to the in-memory server as an operator; assert events for an unassigned drone are not received.
- Demo: toggle airplane mode on the phone; the banner appears, then state resynchronizes on reconnect.
