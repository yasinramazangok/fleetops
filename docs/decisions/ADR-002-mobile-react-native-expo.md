# ADR-002: Mobile client — React Native (Expo) with TypeScript

- Status: Accepted
- Date: 2026-11-26

## Context

The assignment requires a mobile application that uses the backend and receives changing vehicle information in real time. The backend uses SignalR for real-time delivery. The timeframe is five calendar days, of which roughly three and a half remain for implementation. The developer has React and TypeScript experience but no prior mobile development experience. The job posting lists Flutter as a preferred skill.

## Decision

Build the mobile client with React Native using Expo and TypeScript.

## Alternatives Considered

- **Flutter (Dart):** listed as preferred in the job posting and a strong cross-platform framework. Rejected for this delivery because there is no official Microsoft SignalR client for Dart (only community packages), and learning Dart plus Flutter's UI model would consume a significant part of the timeframe.
- **Native Android (Kotlin) / iOS (Swift):** single-platform, higher setup cost, no existing experience.

## Rationale

- Real-time delivery and reconnection are core requirements. Microsoft's official JavaScript/TypeScript SignalR client (`@microsoft/signalr`) runs in React Native, so this critical path relies on an officially maintained library.
- Existing React and TypeScript knowledge transfers directly (components, hooks, state, typing), reducing the learning curve to mobile-specific concepts.
- Expo simplifies setup and lets a reviewer run the app on a device (Expo Go) or an emulator.
- Map support is available via `react-native-maps`.

## Consequences

- The Flutter preference is acknowledged openly in the technical decisions document (`DECISIONS.md`).
- The backend stays client-agnostic: REST and SignalR form the contract, so a Flutter client could connect without backend changes.
- The mobile app must reach the backend via a configurable address (LAN IP), not `localhost`, which a physical device cannot resolve to the development machine.
- After a SignalR reconnect, the client re-fetches current state via REST, because messages sent while disconnected are not replayed.
