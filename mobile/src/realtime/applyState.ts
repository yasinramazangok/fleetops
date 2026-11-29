// The one rule for every state source (REST snapshot, REST detail, SignalR event):
// keep the state with the highest version. Arrival order does not matter (api-contract.md §3).

import type { DroneState, DroneSummary } from '@/drones/types';

/** Latest known state per drone id. */
export type HeldStates = Readonly<Record<string, DroneState>>;

/** Keeps `incoming` only if its version is newer than the held one; otherwise returns `held` unchanged (same reference). */
export function applyState(held: HeldStates, incoming: DroneState): HeldStates {
  const current = held[incoming.droneId];
  if (current !== undefined && incoming.version <= current.version) {
    return held;
  }
  return { ...held, [incoming.droneId]: incoming };
}

/**
 * Applies every state of a `GET /api/drones` snapshot. The snapshot defines which drones are visible,
 * so states of drones missing from it are dropped. A drone without state keeps what is held.
 */
export function applySnapshot(held: HeldStates, drones: readonly DroneSummary[]): HeldStates {
  const visible = new Set(drones.map((d) => d.id));
  let next: HeldStates = held;
  if (Object.keys(held).some((id) => !visible.has(id))) {
    next = Object.fromEntries(Object.entries(held).filter(([id]) => visible.has(id)));
  }
  for (const drone of drones) {
    if (drone.state) {
      next = applyState(next, drone.state);
    }
  }
  return next;
}
