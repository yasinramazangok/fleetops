import * as SecureStore from 'expo-secure-store';

import type { Session } from './types';

const SESSION_KEY = 'fleetops.session';

/** The session saved in secure storage, or null if there is none or it is unreadable or incomplete. */
export async function loadSession(): Promise<Session | null> {
  const raw = await SecureStore.getItemAsync(SESSION_KEY);
  if (!raw) {
    return null;
  }
  try {
    const session = JSON.parse(raw) as Session;
    return session.accessToken && session.expiresAt && session.user ? session : null;
  } catch {
    return null;
  }
}

/** Saves the session (token, expiry, user) with expo-secure-store, never in plain storage. */
export function saveSession(session: Session): Promise<void> {
  return SecureStore.setItemAsync(SESSION_KEY, JSON.stringify(session));
}

/** Deletes the stored session. */
export function clearSession(): Promise<void> {
  return SecureStore.deleteItemAsync(SESSION_KEY);
}

/** True if the token's expiry has passed, or cannot be read. */
export function isExpired(session: Session): boolean {
  const expiresAt = Date.parse(session.expiresAt);
  return Number.isNaN(expiresAt) || expiresAt <= Date.now();
}
