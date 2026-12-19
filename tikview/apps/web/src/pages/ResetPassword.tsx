import { useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router';
import { useAuth } from '@/auth/AuthProvider';
import { Button } from '@/components/ui/Button';
import { Alert, FullPageSpinner } from '@/components/ui/feedback';
import { Input } from '@/components/ui/Input';
import { supabase } from '@/lib/supabase';
import { translateAuthError } from '@/lib/translate-auth-error';
import { AuthLayout } from './AuthLayout';

/** Página aberta pelo link de recuperação: o Supabase cria uma sessão temporária a partir da URL. */
export function ResetPasswordPage() {
  const { session, initializing } = useAuth();
  const navigate = useNavigate();
  const [password, setPassword] = useState('');
  const [confirm, setConfirm] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  if (initializing) return <FullPageSpinner />;

  const onSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    if (password.length < 8) return setError('A senha deve ter pelo menos 8 caracteres.');
    if (password !== confirm) return setError('As senhas não coincidem.');
    setLoading(true);
    const { error: err } = await supabase!.auth.updateUser({ password });
    setLoading(false);
    if (err) return setError(translateAuthError(err.message));
    navigate('/app', { replace: true });
  };

  return (
    <AuthLayout title="Nova senha">
      {!session ? (
        <Alert>Link inválido ou expirado. Solicite uma nova recuperação de senha.</Alert>
      ) : (
        <form onSubmit={onSubmit} className="space-y-4">
          {error && <Alert>{error}</Alert>}
          <Input label="Nova senha" type="password" autoComplete="new-password" value={password} onChange={(e) => setPassword(e.target.value)} />
          <Input label="Confirmar nova senha" type="password" autoComplete="new-password" value={confirm} onChange={(e) => setConfirm(e.target.value)} />
          <Button type="submit" className="w-full" loading={loading} disabled={!password || !confirm}>
            Salvar nova senha
          </Button>
        </form>
      )}
    </AuthLayout>
  );
}
