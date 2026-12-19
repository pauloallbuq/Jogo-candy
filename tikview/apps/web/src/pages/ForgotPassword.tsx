import { useState, type FormEvent } from 'react';
import { Link } from 'react-router';
import { Button } from '@/components/ui/Button';
import { Alert } from '@/components/ui/feedback';
import { Input } from '@/components/ui/Input';
import { supabase } from '@/lib/supabase';
import { translateAuthError } from '@/lib/translate-auth-error';
import { AuthLayout } from './AuthLayout';

export function ForgotPasswordPage() {
  const [email, setEmail] = useState('');
  const [sent, setSent] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const onSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    setLoading(true);
    const { error: err } = await supabase!.auth.resetPasswordForEmail(email.trim(), {
      redirectTo: `${window.location.origin}/redefinir-senha`,
    });
    setLoading(false);
    if (err) return setError(translateAuthError(err.message));
    setSent(true);
  };

  return (
    <AuthLayout
      title="Recuperar senha"
      subtitle="Enviaremos um link para você criar uma nova senha."
      footer={
        <Link to="/login" className="font-semibold text-brand-300 hover:text-brand-200">
          Voltar ao login
        </Link>
      }
    >
      {sent ? (
        <Alert kind="success">Se houver uma conta com este e-mail, você receberá o link em instantes.</Alert>
      ) : (
        <form onSubmit={onSubmit} className="space-y-4">
          {error && <Alert>{error}</Alert>}
          <Input label="E-mail" type="email" autoComplete="email" required value={email} onChange={(e) => setEmail(e.target.value)} />
          <Button type="submit" className="w-full" loading={loading} disabled={!email}>
            Enviar link
          </Button>
        </form>
      )}
    </AuthLayout>
  );
}
