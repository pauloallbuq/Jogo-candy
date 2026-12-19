import { createContext, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import type { Session } from '@supabase/supabase-js';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import type { Me } from '@tikview/shared';
import { api } from '@/lib/api';
import { supabase } from '@/lib/supabase';

interface AuthContextValue {
  session: Session | null;
  /** true enquanto a sessão inicial do Supabase está sendo carregada. */
  initializing: boolean;
  me: Me | undefined;
  meLoading: boolean;
  meError: unknown;
  refreshMe: () => Promise<unknown>;
  signOut: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session | null>(null);
  const [initializing, setInitializing] = useState(true);
  const qc = useQueryClient();

  useEffect(() => {
    if (!supabase) {
      setInitializing(false);
      return;
    }
    supabase.auth.getSession().then(({ data }) => {
      setSession(data.session);
      setInitializing(false);
    });
    const { data: sub } = supabase.auth.onAuthStateChange((_event, s) => {
      setSession(s);
      if (!s) qc.clear();
    });
    return () => sub.subscription.unsubscribe();
  }, [qc]);

  const meQuery = useQuery({
    queryKey: ['me', session?.user.id],
    queryFn: () => api<Me>('/me'),
    enabled: Boolean(session),
    staleTime: 30_000,
  });

  const value = useMemo<AuthContextValue>(
    () => ({
      session,
      initializing,
      me: meQuery.data,
      meLoading: meQuery.isLoading,
      meError: meQuery.error,
      refreshMe: () => meQuery.refetch(),
      signOut: async () => {
        await supabase?.auth.signOut();
        qc.clear();
      },
    }),
    [session, initializing, meQuery, qc],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth deve ser usado dentro de <AuthProvider>');
  return ctx;
}
