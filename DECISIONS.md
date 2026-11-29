# Technical Decisions

Short answers to the four questions in the assignment. The detailed decisions are recorded as ADRs in [docs/decisions](docs/decisions), the data model and ingestion rules in [docs/architecture/data-model.md](docs/architecture/data-model.md), and the API in [docs/architecture/api-contract.md](docs/architecture/api-contract.md).

## 1. What would I clarify with the product or operations team before implementation?

- **Permissions — first, because the brief speaks of an operations team, and the people in it may have different roles:** who should see which vehicles — per assigned vehicle, per team or region — and whether an operator may see unassigned vehicles read-only.
- **How telemetry reaches us:** directly from the vehicles or through a field gateway, and over which protocol (HTTP, MQTT). This decides the backend's entry point; without an answer I assumed a trusted gateway sending over HTTP.
- **What information they need, and how often:** which fields matter to the operations team and how fresh "live" has to be (every second, every few seconds?).
- **When a vehicle counts as having a connection problem:** after how many seconds without data the team wants to be warned. I chose 10 s and 60 s myself.
- **Platforms:** Android, iOS or both.
- **Session length:** how long a signed-in user should stay signed in (for example one shift).
- **Interface language and design:** which language the team works in and any design or branding expectations.

## 2. What assumptions did I make, and why?

- **Two roles, Admin and Operator.** I kept permissions simple for the scope of the assignment: an Admin sees every vehicle, an Operator only the vehicles assigned to them.
- **Telemetry arrives at a field gateway, which forwards it to the server over HTTP.** The gateway is treated as trusted and authenticates with one shared key; the simulator plays its role.
- **The network is unreliable:** messages can be duplicated, delayed or arrive out of order, and connections drop. So every message has an id (a duplicate changes nothing), a late message is stored in the history but never overwrites the current state, and the server decides where flights start and end instead of trusting a flight id from the device.
- **A flight is one cycle:** the drone takes off from its station, follows a route and returns to the station.
- **Connection thresholds: 10 s without data → "weak connection", 60 s → "no connection".** I picked these for the demo: telemetry arrives every 2 s, so 10 s means about five messages in a row are missing — a reasonable point to warn, and quick enough to see in a demo. Real values have to be agreed with the operations team.
- **A session lasts one shift (8 hours).**
- **The team works in Turkey,** so the interface is in Turkish; code and documentation are in English.
- **One domain: agricultural UAVs (spraying and mapping),** because it fits the role and the assignment asks to keep things simple.

## 3. What are the main components, and why did I structure them this way?

- **Backend — ASP.NET Core Web API on .NET 10.** A mature platform for business applications, with a large community and long-developed libraries; authentication, dependency injection, background services and real-time messaging (SignalR) are built in. One project with feature folders (Auth, Drones, Flights, Telemetry, Connectivity, Realtime). From Clean Architecture I kept the main rule — business logic does not depend on the transport — but not the rest of the ceremony, because this is a small demo without many business rules. For example there is no repository layer: EF Core's DbContext is already an abstraction over the database.
- **Database — PostgreSQL with EF Core.** Identity (drones), current state (drone_states), history (telemetry_records, flights) and access (drone_assignments) are separate tables: the frequently changing current state is kept apart from the append-only history, so the list screen reads one row per drone instead of searching the history.
- **Real-time updates — SignalR.** A framework built on WebSockets, and Microsoft's official JavaScript client runs in React Native. Every state carries a `version` number that increases whenever the drone's current state changes — on each new in-order telemetry message, and when the connectivity service marks a drone as stale or offline. The phone receives states from two sources, a REST snapshot and SignalR events, and always keeps the one with the higher version.
- **Mobile — React Native with Expo.** Cross-platform: one codebase for Android and iOS, with native components. Microsoft's official SignalR client works in React Native, while Flutter would need a third-party SignalR library. Expo speeds up development with ready tooling (routing, secure storage, running on a phone with Expo Go).
- **Simulator — a separate .NET console app that plays the field gateway.** Real drones would send data over LTE or to a gateway via MQTT; building that was out of proportion for a simple solution. So I assume the data has reached a trusted gateway, and the simulator sends it to the backend over HTTP. The backend still validates every message. The simulator talks to the backend only through the API, like a real gateway would.
- **Monorepo, Docker Compose and CI.** A production-ready, scalable system was not asked for, so I kept the setup simple. One repository keeps all parts in one place. Docker Compose starts the database, backend and simulator with one command, so a reviewer can run everything quickly. The assignment asks for tests, so each part has a test project and its own CI workflow; since I work trunk-based, master must always be in a working state, and CI checks every change before it is merged.

## 4. What did I intentionally leave out or simplify?

The assignment asks for a simple, working solution rather than a production-ready product, and five days is not enough to build these well, so I left them out:

- **MQTT and real hardware** — the simulator sends over HTTP as a stand-in for a field gateway.
- **Admin management** — creating, editing or removing drones, changing assignments, managing users; the demo data comes from the seed.
- **Offline mode** in the mobile app.
- **HTTPS** — the demo runs over plain HTTP on the local network.
- **One shared gateway key** instead of a key per device or gateway; a real system would issue per-device credentials that can be rotated and revoked.
- **No token revocation:** a JWT stays valid until it expires (8 h); production would use short-lived access tokens, refresh tokens and a revocation list.
- **Component and end-to-end tests on mobile** — the mobile tests cover the pure logic; the screens were checked by hand on an Android emulator, an Android phone and an iPhone.
- **Publishing to the app stores** — the app runs in Expo Go.

## What is incomplete, and how I would continue

- **Admin assignment endpoints and the `AccessChanged` event** (planned as "should have"), and **drone create / edit / delete**: I gave the time to the monitoring features. With more time: admin-only endpoints; after an assignment changes, the server sends `AccessChanged` to that user, and the app reconnects so its SignalR groups are recalculated, then reloads the list.
- **Unexpected errors in Production return an empty 500** instead of the standard JSON error body (ProblemDetails) the API uses everywhere else. I would add a global exception handler (`app.UseExceptionHandler()`), so every unexpected error is logged and returned in the same format.
- **A flight stays open if a drone goes silent mid-flight;** it closes only with the next landing message. I would close it as "interrupted" after the drone has been offline for a while.
- **The "airborne" counter also counts drones that lost their connection** (it uses the last known status). I would show them separately.
- **Message validation runs in the HTTP endpoint;** a second transport such as MQTT must call it too, or I would move validation into the ingestion service.
- **Scale:** an admin receives one message per drone when connecting; for a large fleet I would send these as one batch, page the drone list, and use a SignalR backplane when running more than one server.
- **Unused packages from the Expo template** are still in the mobile project; I didn't remove them after the code freeze.
