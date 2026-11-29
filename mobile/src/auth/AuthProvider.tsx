import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react';

import { ApiError, apiRequest, setAccessToken, setUnauthorizedHandler } from '@/api/client';

import { clearSession, isExpired, loadSession, saveSession } from './sessionStore';
import type { Session, User } from './types';

export type AuthState =
  | { status: 'loading' }
  | { status: 'signedOut' }
  | { status: 'signedIn'; session: Session };

type AuthContextValue = {
  state: AuthState;
  signIn: (email: string, password: string) => Promise<void>;
  signOut: () => Promise<void>;
};

const AuthContext = createContext<AuthContextValue | null>(null);

/**
 * Holds the session: restores an unexpired session from secure storage on start and refreshes the user with
 * `/api/auth/me` (a `401` signs out; a network failure keeps the stored session), signs in and out,
 * and signs out on any `401` from an authenticated request.
 */
export function AuthProvider({ children }: { children: ReactNode }) {
  const [state, setState] = useState<AuthState>({ status: 'loading' });

  // Forgets the token and shows the sign-in screen at once, then deletes the stored session.
  const signOut = useCallback(async () => {
    setAccessToken(null);
    setState({ status: 'signedOut' });
    await clearSession();
  }, []);

  // Logs in and stores the session; errors propagate to the sign-in screen.
  const signIn = useCallback(async (email: string, password: string) => {
    const session = await apiRequest<Session>('/api/auth/login', {
      method: 'POST',
      body: { email, password },
      authenticated: false,
    });
    await saveSession(session);
    setAccessToken(session.accessToken);
    setState({ status: 'signedIn', session });
  }, []);

  useEffect(() => {
    setUnauthorizedHandler(() => void signOut());
    return () => setUnauthorizedHandler(null);
  }, [signOut]);

  useEffect(() => {
    let cancelled = false;

    // Restores a stored, unexpired session and refreshes the user; an expired one is deleted.
    async function restore() {
      const stored = await loadSession();
      if (!stored || isExpired(stored)) {
        if (stored) {
          await clearSession();
        }
        if (!cancelled) setState({ status: 'signedOut' });
        return;
      }

      setAccessToken(stored.accessToken);
      try {
        const user = await apiRequest<User>('/api/auth/me');
        if (!cancelled) setState({ status: 'signedIn', session: { ...stored, user } });
      } catch (error) {
        // A 401 has already signed the user out through the client's handler.
        // Any other failure (e.g. backend unreachable) keeps the still-valid stored session.
        if (error instanceof ApiError && error.status === 401) return;
        if (!cancelled) setState({ status: 'signedIn', session: stored });
      }
    }

    void restore();
    return () => {
      cancelled = true;
    };
  }, []);

  return <AuthContext.Provider value={{ state, signIn, signOut }}>{children}</AuthContext.Provider>;
}

/** The auth state and the sign-in/sign-out actions; must be used inside {@link AuthProvider}. */
export function useAuth(): AuthContextValue {
  const value = useContext(AuthContext);
  if (!value) {
    throw new Error('useAuth must be used inside <AuthProvider>.');
  }
  return value;
}
