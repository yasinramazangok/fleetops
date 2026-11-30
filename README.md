# FleetOps

FleetOps monitors a fleet of agricultural UAVs (drones). It has three parts: a backend service, a mobile app and a telemetry simulator. The simulator generates the drones' telemetry and sends it to the backend, playing the role of the field gateway. The mobile UI is in Turkish. Code, comments and docs are in English.

**Components:** simulator → `POST /api/telemetry` → ASP.NET Core backend (PostgreSQL, SignalR `/hubs/fleet`) → Expo mobile app (REST + SignalR).
**Background:** [ADRs](docs/decisions/) · [data model](docs/architecture/data-model.md) · [API contract](docs/architecture/api-contract.md) · [DECISIONS.md](DECISIONS.md)

---

## Prerequisites

- **Git**, to clone the repository.
- **Docker Desktop**, running.
- **Node.js LTS**, for the mobile app.
- One of these:
  - **Expo Go** on a phone that is on the same Wi-Fi as your computer, or
    - On iPhone, a free Expo account is required: sign in with `npx expo login` and with the same account in Expo Go. Not needed on Android.
  - an **Android emulator** with a *Google Play* system image (Android Studio → Device Manager).
- **.NET 10 SDK**, only if you want to run the tests or run the backend without Docker.

## Quick start

No `.env` file and no edits are needed. Every setting has a dev-only default.

**0. Clone the repository:**

```bash
git clone https://github.com/yasinramazangok/fleetops.git
cd fleetops
```

**1. Start the backend, the database and the simulator** from the repo root:

```bash
docker compose up --build
```

Wait until the `backend` container is *healthy* and the simulator logs lines like these:

```
… FO-UAV-0001 TakingOff 200 accepted
```

Drones start 25 s apart. `FO-UAV-0005` joins only after 120 s: it starts with no data and then comes online.

**2. Start the mobile app** in a second terminal:

```bash
cd mobile
npm install
npx expo start
```

In the terminal where Expo is running, press **`a`** to open the app on Android (this also starts the Android emulator if none is running), or scan the QR code with your phone (see [Phone and emulator notes](#phone-and-emulator-notes)).

The bottom line of the sign-in screen shows the backend URL the app uses, e.g. `Sunucu: http://192.168.1.20:5210 (Metro adresinden)`. *Metro adresinden* means the URL was derived from the Metro host, so no configuration is needed.

## Demo users

All three users have the password **`FleetOps123!`**.

| E-mail | Role | Sees |
|---|---|---|
| `admin@fleetops.local` | Admin | all drones (UAV-01 … UAV-05) |
| `operator1@fleetops.local` | Operator | UAV-01, UAV-02, UAV-05 |
| `operator2@fleetops.local` | Operator | UAV-03, UAV-04 |

These are dev-only demo data. They are seeded only in Development, into an empty database.

## What to look at

1. **Drone list.** It shows status, connectivity, battery and last seen, with counters at the top. Values update live, without refreshing.
2. **Drone detail.** It shows the current state, a map marker with the home point, the live track of the active flight and the recent flights.
3. **Flight detail.** It shows a summary (duration, points, max altitude, battery) and the track on a map.
4. **Simulator scenarios.** They are deterministic: the same seed gives the same events.
   - **Signal loss.** The first gap comes 60 s after the simulator starts, then one every 3 min. The drones take turns in fleet order. Each gap lasts 20 s. After 10 s without data the drone shows **"Zayıf bağlantı"**, and it returns to *Bağlı* when its messages resume. Log tags: `[signal lost 20 s]`, `[signal back]`.
   - **Low battery.** UAV-03 has a worn battery: it charges to 55 % and drains 5× faster. It returns early at about 24 % (the threshold is 25 %). Log tag: `[low battery → return]`.
   - **Duplicate and out-of-order messages.** Each has a 1 % chance per drone per tick. The backend ignores a duplicate. A late message goes into the history only. Log tags: `[duplicate]`, `[held back]`, `[late]`.
5. **Permissions.** Sign in as `operator1`, `operator2` and `admin`: each sees different drones (operator1: UAV-01, UAV-02, UAV-05; operator2: UAV-03, UAV-04; admin: all five). This is enforced on the backend: on REST, another drone or its flights return `404`; on SignalR, a user receives events only for the drones they may see.
6. **Connection banner.** Run `docker compose stop backend`. The app shows *"Yeniden bağlanıyor…"* and then *"Bağlantı koptu — veriler güncel olmayabilir."* Run `docker compose start backend` and the app reconnects and reloads the data on its own.

To follow the simulator log:

```bash
docker compose logs -f simulator
```

## Phone and emulator notes

- **Android emulator:** an emulator window that Expo starts may not pass AltGr keys. Then you can't type "@" on a Turkish keyboard: use the on-screen keyboard or paste it.
- **Black or old screen in the emulator:** close it and start it with Cold Boot (Android Studio → Device Manager → ⋮ → *Cold Boot Now*).
- **Android Expo Go, first launch:** it asks for the *nearby devices* / local network permission. Allow it, otherwise it cannot reach Metro.
- **iOS (Expo Go):**
  - Sign in to the same free Expo account in Expo Go and in the CLI (`npx expo login`). Otherwise Expo Go refuses to open the project.
  - Scan the QR code with the Camera app.
  - Allow the *Local Network* prompt.
- **Windows firewall:** allow Docker Desktop (port 5210) and Node/Metro (port 8081) on *Private* networks. A guest Wi-Fi, or any Wi-Fi with client isolation, blocks the phone from reaching your computer.
- **`npx expo start --tunnel`:** the app can't derive the backend URL. Copy `mobile/.env.example` to `mobile/.env`, set `EXPO_PUBLIC_API_URL=http://<your-LAN-IP>:5210` and restart Expo.
- **`npx expo start --localhost` on an emulator:** also run `adb reverse tcp:5210 tcp:5210`.

## Troubleshooting

- **`failed to connect to the docker API`:** Docker Desktop is not running. Start it, wait until it reports that it is running, then retry.

## Configuration

`docker-compose.yml` has a dev-only default for every setting. A `.env` file only overrides values:

```bash
cp .env.example .env
```

| Variable | Default | Purpose |
|---|---|---|
| `BACKEND_HOST_PORT` | `5210` | Backend host port |
| `POSTGRES_HOST_PORT` | `15432` | PostgreSQL host port |
| `POSTGRES_DB` / `POSTGRES_USER` / `POSTGRES_PASSWORD` | `fleetops` / `fleetops` / `dev-only-…` | Database |
| `JWT_SIGNING_KEY` | `dev-only-…` | JWT signing key (HS256, ≥ 32 bytes) |
| `GATEWAY_KEY` | `dev-only-…` | Shared key for the simulator (gateway) |
| `SIM_SEED` | `20261129` | Same seed → same scenario events |
| `SIM_SCENARIOS` | `on` | `off` sends the plain flight cycle |
| `SIM_INTERVAL_MS` | `2000` | Send interval per drone (minimum 200) |

The backend refuses dev-only keys outside Development and stops at startup ([ADR-005](docs/decisions/ADR-005-configuration-and-secrets.md)).

**Ports**

| Port | Service | Bound to |
|---|---|---|
| 5210 | Backend (container port 8080) | all interfaces, so a phone on the LAN can reach it |
| 15432 | PostgreSQL | `127.0.0.1` only |
| 8081 | Metro (Expo dev server) | started by `npx expo start` |

**Port already in use.** Find the process holding the port (Windows, PowerShell):

```powershell
Get-NetTCPConnection -LocalPort 5210 | Select-Object OwningProcess
Get-Process -Id <pid>        # see what it is, then stop it
```

Or move the backend to another port, for example `BACKEND_HOST_PORT=5211` in `.env`. The app derives `:5210`, so then also set `EXPO_PUBLIC_API_URL=http://<your-LAN-IP>:5211` in `mobile/.env`.

**Reset the data.** The seed runs only into an empty database, so to start over:

```bash
docker compose down -v
```

## Running without Docker (optional)

Run only PostgreSQL in Compose, and the backend and the simulator with the .NET 10 SDK:

```bash
docker compose stop backend simulator   # frees the ports if Compose was used before
docker compose up -d postgres

# Backend (Git Bash): Development, port 5210 on all interfaces so a phone on the LAN can reach it.
# Migrations and the seed run on startup.
dotnet run --project backend/src/FleetOps.Api --launch-profile http --urls http://0.0.0.0:5210
```

Simulator (Git Bash), in a second terminal:

```bash
API_BASE_URL=http://localhost:5210 \
GATEWAY_KEY=dev-only-gateway-key-not-for-production-0000000000 \
dotnet run --project simulator/FleetOps.Simulator
```

> The `VAR=value command` syntax above works only in Git Bash. In Windows PowerShell, set each variable first (`$env:API_BASE_URL = "http://localhost:5210"`, `$env:GATEWAY_KEY = "…"`) and then run `dotnet run --project simulator/FleetOps.Simulator`.

To send requests by hand, use [`backend/src/FleetOps.Api/FleetOps.Api.http`](backend/src/FleetOps.Api/FleetOps.Api.http), which works in VS Code REST Client, Rider or Visual Studio.

## Tests

| Part | Command | Tests |
|---|---|---|
| Backend | `dotnet test backend/FleetOps.slnx` | 80 |
| Simulator | `dotnet test simulator/FleetOps.Simulator.slnx` | 34 |
| Mobile | `cd mobile && npm test` | 123 |

- **Backend:** the integration tests start a real PostgreSQL with Testcontainers, so Docker must be running. They cover ingestion rules, authorization (REST and SignalR), connectivity transitions and the startup configuration checks.
- **Simulator:** unit tests of the scenario decisions, the flight model and the retry policy. They need no backend.
- **Mobile:** unit tests of the app's logic (no UI tests). Also run `npx tsc --noEmit` and `npx expo lint`.
- **CI:** three GitHub Actions workflows in [`.github/workflows/`](.github/workflows/). Each one runs only when files of its own component change.

## Platform support

The app was tested on Android (emulator and a physical phone) and iOS (iPhone 13), both in Expo Go. iOS differs in a few ways:

- it shows Apple Maps instead of Google Maps;
- a pressed item dims instead of showing the Material ripple;
- it uses the system font.

A standalone or release build would need a Google Maps API key (Android), HTTPS and `EXPO_PUBLIC_API_URL`.

## Project structure

```
backend/      ASP.NET Core API (feature folders), EF Core migrations + seed, integration tests
simulator/    .NET console app acting as the field gateway for 5 drones, unit tests
mobile/       Expo (React Native, TypeScript) app, unit tests
docs/         architecture (data model, API contract) and ADRs
.github/      CI workflows (backend, simulator, mobile)
docker-compose.yml, .env.example
README.md     this file
DECISIONS.md  technical decisions, assumptions and trade-offs
CLAUDE.md     working instructions for the AI coding assistant (Claude Code) used during development
```

## Screenshots

<table>
  <tr>
    <td align="center">
      <img src="docs/screenshots/fleet-admin-ios.png" width="240" alt="Admin drone list on iOS"><br>
      Admin sees all five drones (iOS)
    </td>
    <td align="center">
      <img src="docs/screenshots/fleet-operator2-android.jpeg" width="240" alt="Operator 2 drone list on Android"><br>
      Operator 2 sees only permitted drones (Android)
    </td>
    <td align="center">
      <img src="docs/screenshots/drone-detail-ios.png" width="240" alt="Drone detail on iOS"><br>
      Drone detail with live state and map (iOS)
    </td>
  </tr>
</table>
