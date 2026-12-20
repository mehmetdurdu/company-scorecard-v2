import { useQueryClient } from '@tanstack/react-query';
import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import * as api from './apiClient';

type Status = 'checking' | 'authenticated' | 'anonymous';

type AuthState = {
  status: Status;
  /** S-8: the session could not be renewed; shown once on the sign-in screen. */
  sessionExpired: boolean;
  signIn: (email: string, password: string) => Promise<void>;
  signOut: () => Promise<void>;
};

const AuthContext = createContext<AuthState | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient();
  const [status, setStatus] = useState<Status>(() => (api.hasAccessToken() ? 'authenticated' : 'checking'));
  const [sessionExpired, setSessionExpired] = useState(false);

  useEffect(() => {
    api.setSessionExpiredHandler(() => {
      queryClient.clear();
      setSessionExpired(true);
      setStatus('anonymous');
    });
    if (status === 'checking') {
      // A reload keeps the cookie but loses the in-memory token: try one silent refresh.
      void api.refresh().then((ok) => setStatus(ok ? 'authenticated' : 'anonymous'));
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps -- runs once on mount
  }, []);

  const signIn = useCallback(async (email: string, password: string) => {
    await api.login(email, password);
    setSessionExpired(false);
    setStatus('authenticated');
  }, []);

  const signOut = useCallback(async () => {
    try {
      await api.logout();
    } finally {
      queryClient.clear();
      setSessionExpired(false);
      setStatus('anonymous');
    }
  }, [queryClient]);

  const value = useMemo(
    () => ({ status, sessionExpired, signIn, signOut }),
    [status, sessionExpired, signIn, signOut],
  );
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthState {
  const context = useContext(AuthContext);
  if (!context) throw new Error('useAuth outside AuthProvider');
  return context;
}
