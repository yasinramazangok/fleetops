// Session persistence in secure storage (mocked expo-secure-store) and token expiry.
import { afterEach, beforeEach, describe, expect, it, jest } from '@jest/globals';
import * as SecureStore from 'expo-secure-store';

import { clearSession, isExpired, loadSession, saveSession } from '../sessionStore';
import type { Session } from '../types';

jest.mock('expo-secure-store', () => ({
  getItemAsync: jest.fn(),
  setItemAsync: jest.fn(),
  deleteItemAsync: jest.fn(),
}));

const store = jest.mocked(SecureStore);
const KEY = 'fleetops.session';
const NOW = Date.parse('2026-11-28T12:00:00Z');

const session: Session = {
  accessToken: 'token',
  expiresAt: '2026-11-28T13:00:00Z',
  user: { id: 'u1', email: 'operator@fleetops.local', displayName: 'Operatör', role: 'Operator' },
};

afterEach(() => {
  jest.restoreAllMocks();
  jest.clearAllMocks();
});

describe('isExpired', () => {
  beforeEach(() => {
    jest.spyOn(Date, 'now').mockReturnValue(NOW);
  });

  it('is false before expiresAt', () => {
    expect(isExpired({ ...session, expiresAt: '2026-11-28T12:00:01Z' })).toBe(false);
  });

  it('is true exactly at expiresAt', () => {
    expect(isExpired({ ...session, expiresAt: '2026-11-28T12:00:00Z' })).toBe(true);
  });

  it('is true after expiresAt', () => {
    expect(isExpired({ ...session, expiresAt: '2026-11-28T11:59:59Z' })).toBe(true);
  });

  it('is true when expiresAt cannot be parsed', () => {
    expect(isExpired({ ...session, expiresAt: 'not a date' })).toBe(true);
  });
});

describe('loadSession', () => {
  it('reads the session key', async () => {
    store.getItemAsync.mockResolvedValue(null);

    await loadSession();

    expect(store.getItemAsync).toHaveBeenCalledWith(KEY);
  });

  it('is null when nothing is stored', async () => {
    store.getItemAsync.mockResolvedValue(null);

    await expect(loadSession()).resolves.toBeNull();
  });

  it('is null for invalid JSON', async () => {
    store.getItemAsync.mockResolvedValue('{not json');

    await expect(loadSession()).resolves.toBeNull();
  });

  it.each(['accessToken', 'expiresAt', 'user'] as const)('is null when %s is missing', async (field) => {
    const { [field]: _omitted, ...incomplete } = session;
    store.getItemAsync.mockResolvedValue(JSON.stringify(incomplete));

    await expect(loadSession()).resolves.toBeNull();
  });

  it('returns a complete stored session', async () => {
    store.getItemAsync.mockResolvedValue(JSON.stringify(session));

    await expect(loadSession()).resolves.toEqual(session);
  });
});

describe('saveSession / clearSession', () => {
  it('stores the session as JSON under the session key', async () => {
    store.setItemAsync.mockResolvedValue(undefined);

    await saveSession(session);

    expect(store.setItemAsync).toHaveBeenCalledWith(KEY, JSON.stringify(session));
  });

  it('deletes the session key', async () => {
    store.deleteItemAsync.mockResolvedValue(undefined);

    await clearSession();

    expect(store.deleteItemAsync).toHaveBeenCalledWith(KEY);
  });
});
