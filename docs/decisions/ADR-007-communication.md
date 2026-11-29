# ADR-007: Communication — HTTP ingestion, REST queries, SignalR push

- Status: Accepted
- Date: 2026-11-26

## Context

Two communication areas exist:

1. **Ingestion:** vehicles (here: a simulator acting as a field gateway) send telemetry to the backend. The real device protocol is unknown.
2. **Client communication:** the mobile app loads data on demand and must receive changing vehicle information without manual refresh. Mobile connections drop.

## Decision

- **Ingestion over HTTP:** `POST /api/telemetry`, authenticated with a gateway key. The endpoint is a thin adapter; all rules live in `TelemetryIngestionService` (ADR-004), which is transport-independent.
- **REST for request/response:** login, drone list and detail, flight history, flight tracks, and the snapshot used for resynchronization.
- **SignalR for push:** `DroneStateChanged` events carrying the full current state of one drone, with a monotonically increasing `version`.
- **Snapshot + change stream:** on connect, reconnect and app resume the client fetches a REST snapshot; events update it; the client keeps the state with the highest `version`.
- **Server-managed groups:** the server places each connection in the groups of drones the user may see; clients have no hub methods to join groups.
- Stateful reconnect is not used.

Details: `docs/architecture/api-contract.md`.

## Alternatives Considered

- **MQTT for ingestion:** the IoT standard for constrained, unreliable links (QoS, persistent sessions, small overhead), commonly used between devices/gateways and cloud platforms. Requires a broker and its security setup; the real device protocol is unknown. Because ingestion logic is transport-independent, an MQTT listener can be added later calling the same service.
- **Polling from the mobile app:** simplest, but delayed, wasteful in bandwidth and battery, and scales poorly with clients.
- **Server-Sent Events:** one-way push over HTTP, but no first-party .NET hub abstraction (groups, auth integration, reconnect client) and no native `EventSource` in React Native.
- **Raw WebSockets:** would require building message routing, groups, reconnection and auth integration by hand — what SignalR provides.
- **gRPC streaming:** efficient, but limited support in React Native and more tooling than needed.
- **SignalR stateful reconnect:** replays buffered messages after short disconnects only; a REST snapshot is still needed for long gaps. One mechanism (snapshot) covers both.

## Rationale

- Each mechanism matches its interaction pattern: request/response → REST; server-initiated updates → SignalR; device ingestion → simplest reliable transport given an unknown protocol.
- Full-state events with a version make the client idempotent and order-insensitive; correctness does not depend on never missing a message.
- Server-managed groups enforce authorization at the push channel, not only in the UI.
- SignalR is first-party in ASP.NET Core and has an official JavaScript client that runs in React Native (ADR-002).

## Consequences

- Single backend instance only. Scaling out would require a SignalR backplane (e.g. Redis) or Azure SignalR Service.
- The gateway key is a shared secret (see data model simplifications).
- When access is revoked during an open connection, a short window remains until the client reconnects; REST enforces access on every request.
- The JWT travels in the query string for WebSocket connections; request logging must not record query strings on the hub path.
