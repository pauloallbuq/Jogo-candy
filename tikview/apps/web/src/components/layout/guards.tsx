import type { ReactNode } from 'react';
import { Navigate, useLocation } from 'react-router';
import { useAuth } from '@/auth/AuthProvider';
import { Button } from '@/components/ui/Button';
import { Alert, FullPageSpinner } from '@/components/ui/feedback';
import { ApiError, errorMessage } from '@/lib/api';

/** Exige sessão + perfil carregado. Redireciona para onboarding se ainda não tem username. */
export function RequireAuth({ children, allowNotOnboarded = false }: { children: ReactNode; allowNotOnboarded?: boolean }) {
  const { session, initializing, me, meLoading, meError, refreshMe, signOut } = useAuth();
  const location = useLocation();

  if (initializing) return <FullPageSpinner />;
  if (!session) return <Navigate to="/login" replace state={{ from: location.pathname }} />;
  if (meLoading) return <FullPageSpinner />;
  if (meError || !me) {
    const blocked = meError instanceof ApiError && meError.status === 403;
    return (
      <div className="mx-auto grid min-h-dvh max-w-md place-items-center px-4">
        <div className="w-full space-y-4">
          <Alert>{errorMessage(meError ?? new Error('Perfil indisponível'))}</Alert>
          <div className="flex gap-2">
            {!blocked && <Button onClick={() => void refreshMe()}>Tentar novamente</Button>}
            <Button variant="secondary" onClick={() => void signOut()}>
              Sair
            </Button>
          </div>
        </div>
      </div>
    );
  }
  if (!me.onboarded && !allowNotOnboarded) return <Navigate to="/onboarding" replace />;
  return <>{children}</>;
}

export function RequireAdmin({ children }: { children: ReactNode }) {
  const { me } = useAuth();
  if (me?.role !== 'admin') return <Navigate to="/app" replace />;
  return <>{children}</>;
}

/** Para páginas públicas de auth: quem já está logado vai direto ao app. */
export function GuestOnly({ children }: { children: ReactNode }) {
  const { session, initializing } = useAuth();
  if (initializing) return <FullPageSpinner />;
  if (session) return <Navigate to="/app" replace />;
  return <>{children}</>;
}
