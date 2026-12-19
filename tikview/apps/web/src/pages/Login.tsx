import { useState, type FormEvent } from 'react';
import { Link, useLocation, useNavigate } from 'react-router';
import { Button } from '@/components/ui/Button';
import { Alert } from '@/components/ui/feedback';
import { Input } from '@/components/ui/Input';
import { supabase } from '@/lib/supabase';
import { translateAuthError } from '@/lib/translate-auth-error';
import { AuthLayout } from './AuthLayout';

export function LoginPage() {
  const navigate = useNavigate();
  const location = useLocation();
  const from = (location.state as { from?: string } | null)?.from ?? '/app';
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const onSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    setLoading(true);
    const { error: err } = await supabase!.auth.signInWithPassword({ email: email.trim(), password });
    setLoading(false);
    if (err) return setError(translateAuthError(err.message));
    navigate(from, { replace: true });
  };

  return (
    <AuthLayout
      title="Entrar"
      subtitle="Bem-vindo de volta ao Tikview."
      footer={
        <>
          Não tem conta?{' '}
          <Link to="/cadastro" className="font-semibold text-brand-300 hover:text-brand-200">
            Criar conta
          </Link>
        </>
      }
    >
      <form onSubmit={onSubmit} className="space-y-4" noValidate>
        {error && <Alert>{error}</Alert>}
        <Input label="E-mail" type="email" autoComplete="email" required value={email} onChange={(e) => setEmail(e.target.value)} />
        <Input label="Senha" type="password" autoComplete="current-password" required value={password} onChange={(e) => setPassword(e.target.value)} />
        <div className="flex justify-end">
          <Link to="/recuperar-senha" className="text-sm text-white/60 hover:text-white">
            Esqueci minha senha
          </Link>
        </div>
        <Button type="submit" className="w-full" loading={loading} disabled={!email || !password}>
          Entrar
        </Button>
      </form>
    </AuthLayout>
  );
}
