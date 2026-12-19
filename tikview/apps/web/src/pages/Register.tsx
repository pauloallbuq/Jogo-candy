import { useState, type FormEvent } from 'react';
import { Link, useNavigate } from 'react-router';
import { Button } from '@/components/ui/Button';
import { Alert } from '@/components/ui/feedback';
import { Input } from '@/components/ui/Input';
import { supabase } from '@/lib/supabase';
import { translateAuthError } from '@/lib/translate-auth-error';
import { AuthLayout } from './AuthLayout';

export function RegisterPage() {
  const navigate = useNavigate();
  const [form, setForm] = useState({ name: '', email: '', password: '', confirm: '' });
  const [accepted, setAccepted] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const set = (k: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement>) => setForm((f) => ({ ...f, [k]: e.target.value }));

  const onSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    if (form.password.length < 8) return setError('A senha deve ter pelo menos 8 caracteres.');
    if (form.password !== form.confirm) return setError('As senhas não coincidem.');
    setLoading(true);
    const { data, error: err } = await supabase!.auth.signUp({
      email: form.email.trim(),
      password: form.password,
      options: {
        data: { display_name: form.name.trim() },
        emailRedirectTo: `${window.location.origin}/onboarding`,
      },
    });
    setLoading(false);
    if (err) return setError(translateAuthError(err.message));
    if (data.session) {
      navigate('/onboarding', { replace: true });
    } else {
      setSuccess('Conta criada! Enviamos um link de confirmação para o seu e-mail. Confirme para entrar.');
    }
  };

  return (
    <AuthLayout
      title="Criar conta"
      subtitle="Descubra criadores e divulgue seu conteúdo."
      footer={
        <>
          Já tem conta?{' '}
          <Link to="/login" className="font-semibold text-brand-300 hover:text-brand-200">
            Entrar
          </Link>
        </>
      }
    >
      {success ? (
        <div className="space-y-4">
          <Alert kind="success">{success}</Alert>
          <Button variant="secondary" className="w-full" onClick={() => navigate('/login')}>
            Ir para o login
          </Button>
        </div>
      ) : (
        <form onSubmit={onSubmit} className="space-y-4" noValidate>
          {error && <Alert>{error}</Alert>}
          <Input label="Nome" autoComplete="name" required maxLength={60} value={form.name} onChange={set('name')} />
          <Input label="E-mail" type="email" autoComplete="email" required value={form.email} onChange={set('email')} />
          <Input label="Senha" type="password" autoComplete="new-password" required hint="Mínimo de 8 caracteres" value={form.password} onChange={set('password')} />
          <Input label="Confirmar senha" type="password" autoComplete="new-password" required value={form.confirm} onChange={set('confirm')} />
          <label className="flex items-start gap-2.5 text-sm text-white/60">
            <input type="checkbox" className="mt-0.5 size-4 accent-brand-500" checked={accepted} onChange={(e) => setAccepted(e.target.checked)} />
            Li e aceito os termos de uso e a política de privacidade do Tikview.
          </label>
          <Button type="submit" className="w-full" loading={loading} disabled={!accepted || !form.name || !form.email || !form.password}>
            Criar conta
          </Button>
        </form>
      )}
    </AuthLayout>
  );
}
