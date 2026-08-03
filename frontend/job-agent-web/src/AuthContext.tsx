import { createContext, useContext, useMemo, useState } from 'react';

type AuthState = { token: string; email: string; roles: string[] };
type AuthContextValue = { auth: AuthState | null; setAuth: (value: AuthState) => void; logout: () => void };
const AuthContext = createContext<AuthContextValue | null>(null);
const storageKey = 'jobagent.auth';

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [auth, setState] = useState<AuthState | null>(() => {
    const raw = sessionStorage.getItem(storageKey); return raw ? JSON.parse(raw) as AuthState : null;
  });
  const value = useMemo(() => ({
    auth,
    setAuth: (next: AuthState) => { sessionStorage.setItem(storageKey, JSON.stringify(next)); setState(next); },
    logout: () => { sessionStorage.removeItem(storageKey); setState(null); },
  }), [auth]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
export function useAuth() {
  const value = useContext(AuthContext);
  if (!value) throw new Error('useAuth must be used inside AuthProvider');
  return value;
}
