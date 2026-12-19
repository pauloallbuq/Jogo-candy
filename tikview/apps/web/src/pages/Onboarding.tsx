import { Navigate, useNavigate } from 'react-router';
import { useAuth } from '@/auth/AuthProvider';
import { ProfileForm } from '@/components/ProfileForm';
import { AuthLayout } from './AuthLayout';

export function OnboardingPage() {
  const { me } = useAuth();
  const navigate = useNavigate();
  if (!me) return null;
  if (me.onboarded) return <Navigate to="/app" replace />;
  return (
    <AuthLayout title="Complete seu perfil" subtitle="Escolha como você será encontrado no Tikview.">
      <ProfileForm me={me} submitLabel="Continuar" onSaved={() => navigate('/app', { replace: true })} />
    </AuthLayout>
  );
}
