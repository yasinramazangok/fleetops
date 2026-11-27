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

export function AuthProvider({ children }: { children: ReactNode }) {
  const [state, setState] = useState<AuthState>({ status: 'loading' });

  const signOut = useCallback(async () => {
    setAccessToken(null);
    setState({ status: 'signedOut' });
    await clearSession();
  }, []);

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

export function useAuth(): AuthContextValue {
  const value = useContext(AuthContext);
  if (!value) {
    throw new Error('useAuth must be used inside <AuthProvider>.');
  }
  return value;
}
