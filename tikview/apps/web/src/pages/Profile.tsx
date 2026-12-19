import { ExternalLink } from 'lucide-react';
import { Link } from 'react-router';
import { useState } from 'react';
import { useAuth } from '@/auth/AuthProvider';
import { ProfileForm } from '@/components/ProfileForm';
import { Card, CardHeader } from '@/components/ui/Card';
import { formatDateTime } from '@/lib/format';
import { supabase } from '@/lib/supabase';
import { translateAuthError } from '@/lib/translate-auth-error';

function ResetPasswordButton({ email }: { email: string }) {
  const [state, setState] = useState<'idle' | 'sending' | 'sent' | 'error'>('idle');
  const [msg, setMsg] = useState('');
  const send = async () => {
    setState('sending');
    const { error } = await supabase!.auth.resetPasswordForEmail(email, { redirectTo: `${window.location.origin}/redefinir-senha` });
    if (error) {
      setMsg(translateAuthError(error.message));
      return setState('error');
    }
    setState('sent');
  };
  if (state === 'sent') return <span className="text-emerald-300">Link enviado para seu e-mail.</span>;
  return (
    <>
      <button type="button" onClick={send} disabled={state === 'sending'} className="text-brand-300 hover:text-brand-200 disabled:opacity-50">
        {state === 'sending' ? 'Enviando…' : 'Enviar link de redefinição'}
      </button>
      {state === 'error' && <p className="mt-1 text-xs text-red-400">{msg}</p>}
    </>
  );
}

export function ProfilePage() {
  const { me } = useAuth();
  if (!me) return null;
  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold tracking-tight">Meu perfil</h1>
          <p className="text-sm text-white/50">Conta criada em {formatDateTime(me.createdAt)}</p>
        </div>
        {me.username && (
          <Link to={`/@${me.username}`} className="inline-flex items-center gap-1.5 text-sm font-medium text-brand-300 hover:text-brand-200">
            Ver perfil público <ExternalLink className="size-4" aria-hidden />
          </Link>
        )}
      </div>
      <div className="grid gap-6 lg:grid-cols-[1fr_320px]">
        <Card>
          <CardHeader title="Informações públicas" subtitle="Visíveis para outros usuários do Tikview." />
          <ProfileForm key={me.id} me={me} submitLabel="Salvar alterações" />
        </Card>
        <Card className="h-fit">
          <CardHeader title="Conta" />
          <dl className="space-y-3 text-sm">
            <div>
              <dt className="text-white/40">E-mail</dt>
              <dd className="break-all">{me.email}</dd>
            </div>
            <div>
              <dt className="text-white/40">Tipo de conta</dt>
              <dd>{me.role === 'admin' ? 'Administrador' : 'Usuário'}</dd>
            </div>
            <div>
              <dt className="text-white/40">Senha</dt>
              <dd>
                <ResetPasswordButton email={me.email} />
              </dd>
            </div>
          </dl>
        </Card>
      </div>
    </div>
  );
}
