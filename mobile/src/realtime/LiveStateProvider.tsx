import {
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
  type HubConnection,
  type ILogger,
} from '@microsoft/signalr';
import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from 'react';
import { AppState } from 'react-native';

import { getAccessToken } from '@/api/client';
import { describeLoadError } from '@/api/loadError';
import { useAuth } from '@/auth/AuthProvider';
import { apiUrl } from '@/config';
import { fetchDrones } from '@/drones/api';
import type { DroneState, DroneSummary } from '@/drones/types';
import { strings } from '@/strings';

import { applySnapshot, applyState, type HeldStates } from './applyState';
import { SignOutOnUnauthorizedHttpClient } from './signalrHttpClient';

const HUB_PATH = '/hubs/fleet';

// Background retries after automatic reconnect has given up: 2 s, 4 s, 8 s, 16 s, then every 30 s.
const RETRY_BASE_MS = 2_000;
const RETRY_MAX_MS = 30_000;

export type ConnectionStatus = 'connecting' | 'connected' | 'reconnecting' | 'disconnected';

type LiveStateValue = {
  /** Visible drones (identity, order) from the last snapshot. Null until the first one arrives. */
  drones: DroneSummary[] | null;
  /** Latest state per drone id; read states from here, not from `drones`. */
  states: HeldStates;
  /** Why the last snapshot failed; null after a successful one. */
  snapshotError: string | null;
  connection: ConnectionStatus;
  /** Fetches `GET /api/drones` and applies it through the version rule. */
  refreshSnapshot: () => Promise<void>;
  /** Applies a state from another REST response through the version rule. */
  applyDroneState: (state: DroneState | null) => void;
};

const LiveStateContext = createContext<LiveStateValue | null>(null);

// SignalR's own log output. Development only, warnings and errors only, with credentials masked.
const logger: ILogger = {
  log(level, message) {
    if (!__DEV__ || level < LogLevel.Warning) return;
    const safe = message
      .replace(/access_token=[^&\s'"]+/g, 'access_token=***')
      .replace(/Bearer\s+[^\s'"]+/g, 'Bearer ***');
    console.warn(`[realtime] ${safe}`);
  },
};

/**
 * The app's live drone state while signed in: a REST snapshot plus `DroneStateChanged` events
 * from `/hubs/fleet`, merged by version (ADR-007, api-contract.md §3).
 */
export function LiveStateProvider({ children }: { children: ReactNode }) {
  const { state: auth } = useAuth();
  const token = auth.status === 'signedIn' ? auth.session.accessToken : null;

  const [drones, setDrones] = useState<DroneSummary[] | null>(null);
  const [states, setStates] = useState<HeldStates>({});
  const [snapshotError, setSnapshotError] = useState<string | null>(null);
  const [connection, setConnection] = useState<ConnectionStatus>('connecting');

  // Changes on sign-out, so a response for the previous session is discarded.
  const sessionRef = useRef(0);

  // Loads the snapshot; a response that arrives after sign-out is ignored.
  const refreshSnapshot = useCallback(async () => {
    const session = sessionRef.current;
    try {
      const snapshot = await fetchDrones();
      if (session !== sessionRef.current) return;
      setDrones(snapshot);
      setStates((held) => applySnapshot(held, snapshot));
      setSnapshotError(null);
    } catch (e) {
      if (session !== sessionRef.current) return;
      setSnapshotError(describeLoadError(e, strings.drones.loadFailed));
    }
  }, []);

  // Merges a state from a REST response (e.g. drone detail) by version.
  const applyDroneState = useCallback((state: DroneState | null) => {
    if (state) setStates((held) => applyState(held, state));
  }, []);

  useEffect(() => {
    if (!token) return;

    const session = startSession({ setStates, setConnection, refreshSnapshot });

    return () => {
      sessionRef.current += 1;
      session.stop();
      setDrones(null);
      setStates({});
      setSnapshotError(null);
      setConnection('connecting');
    };
  }, [token, refreshSnapshot]);

  return (
    <LiveStateContext.Provider
      value={{ drones, states, snapshotError, connection, refreshSnapshot, applyDroneState }}
    >
      {children}
    </LiveStateContext.Provider>
  );
}

/** The live drones, states and connection status; must be used inside {@link LiveStateProvider}. */
export function useLiveState(): LiveStateValue {
  const value = useContext(LiveStateContext);
  if (!value) {
    throw new Error('useLiveState must be used inside <LiveStateProvider>.');
  }
  return value;
}

type HubCallbacks = {
  setStates: (update: (held: HeldStates) => HeldStates) => void;
  setConnection: (status: ConnectionStatus) => void;
  refreshSnapshot: () => Promise<void>;
};

/**
 * Loads the first snapshot right away, so screens do not wait for the hub, then connects to the hub
 * and keeps the connection up until `stop()`.
 */
function startSession(callbacks: HubCallbacks): { stop: () => void } {
  void callbacks.refreshSnapshot();
  // Without a backend URL the snapshot has already reported the configuration error.
  return apiUrl ? connectToHub(apiUrl, callbacks) : { stop: () => {} };
}

/**
 * One SignalR connection with automatic reconnect plus a background retry loop after it gives up. Refetches
 * the snapshot on connect, on reconnect and when the app returns to the foreground (api-contract.md §3, "Reconnection and state synchronization").
 */
function connectToHub(baseUrl: string, { setStates, setConnection, refreshSnapshot }: HubCallbacks) {
  let stopped = false;
  let retryTimer: ReturnType<typeof setTimeout> | null = null;
  let retryAttempt = 0;

  const connection: HubConnection = new HubConnectionBuilder()
    .withUrl(`${baseUrl}${HUB_PATH}`, {
      // Read on every (re)connect, so a retry always uses the current token.
      accessTokenFactory: () => getAccessToken() ?? '',
      httpClient: new SignOutOnUnauthorizedHttpClient(logger),
    })
    .withAutomaticReconnect()
    .configureLogging(logger)
    .build();

  // Also delivers the current states the server sends right after connecting.
  connection.on('DroneStateChanged', (state: DroneState) => setStates((held) => applyState(held, state)));

  connection.onreconnecting(() => setConnection('reconnecting'));
  connection.onreconnected(() => {
    setConnection('connected');
    void refreshSnapshot();
  });
  // Automatic reconnect gave up (or the connection closed for good): keep trying in the background.
  connection.onclose(() => {
    if (stopped) return;
    setConnection('disconnected');
    scheduleRetry();
  });

  // Starts the connection if it is down; on failure marks it disconnected and schedules a retry.
  async function start() {
    if (stopped || connection.state !== HubConnectionState.Disconnected) return;
    try {
      await connection.start();
    } catch {
      // A 401 has already signed the user out through the HTTP client; stopping then ends this loop.
      if (stopped) return;
      setConnection('disconnected');
      scheduleRetry();
      return;
    }
    if (stopped) return;
    retryAttempt = 0;
    setConnection('connected');
    void refreshSnapshot();
  }

  // Cancels a pending retry, if any.
  function clearRetry() {
    if (retryTimer !== null) {
      clearTimeout(retryTimer);
      retryTimer = null;
    }
  }

  // Next start attempt with exponential backoff (2 s doubling, at most 30 s).
  function scheduleRetry() {
    clearRetry();
    const delay = Math.min(RETRY_BASE_MS * 2 ** retryAttempt, RETRY_MAX_MS);
    retryAttempt += 1;
    retryTimer = setTimeout(() => {
      retryTimer = null;
      void start();
    }, delay);
  }

  // Back in the foreground: resynchronize, and reconnect now instead of waiting for the next retry.
  const appState = AppState.addEventListener('change', (next) => {
    if (next !== 'active') return;
    void refreshSnapshot();
    if (connection.state === HubConnectionState.Disconnected) {
      clearRetry();
      retryAttempt = 0;
      void start();
    }
  });

  void start();

  return {
    // Ends the session: no more retries or foreground handling, and the connection is closed.
    stop() {
      stopped = true;
      clearRetry();
      appState.remove();
      void connection.stop();
    },
  };
}
