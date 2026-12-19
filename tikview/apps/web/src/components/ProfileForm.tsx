import { useEffect, useState, type FormEvent } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { updateProfileSchema, usernameSchema, type Me, type UpdateProfileInput } from '@tikview/shared';
import { Button } from '@/components/ui/Button';
import { Alert } from '@/components/ui/feedback';
import { Input, Textarea } from '@/components/ui/Input';
import { api, errorMessage } from '@/lib/api';

/** Formulário de perfil (onboarding e edição). Validação no cliente com o mesmo schema da API. */
export function ProfileForm({ me, submitLabel, onSaved }: { me: Me; submitLabel: string; onSaved?: (me: Me) => void }) {
  const qc = useQueryClient();
  const [form, setForm] = useState({
    username: me.username ?? '',
    displayName: me.displayName ?? '',
    tiktokHandle: me.tiktokHandle ?? '',
    bio: me.bio ?? '',
    avatarUrl: me.avatarUrl ?? '',
  });
  const [usernameStatus, setUsernameStatus] = useState<{ state: 'idle' | 'checking' | 'ok' | 'taken'; reason?: string }>({ state: 'idle' });
  const [saved, setSaved] = useState(false);

  // Verificação de disponibilidade do username com debounce
  useEffect(() => {
    const value = form.username.trim().toLowerCase();
    if (!value || value === me.username) return setUsernameStatus({ state: 'idle' });
    const local = usernameSchema.safeParse(value);
    if (!local.success) return setUsernameStatus({ state: 'taken', reason: local.error.issues[0]?.message });
    setUsernameStatus({ state: 'checking' });
    const t = setTimeout(() => {
      api<{ available: boolean; reason?: string }>(`/usernames/${encodeURIComponent(value)}/availability`)
        .then((r) => setUsernameStatus(r.available ? { state: 'ok' } : { state: 'taken', reason: r.reason }))
        .catch(() => setUsernameStatus({ state: 'idle' }));
    }, 400);
    return () => clearTimeout(t);
  }, [form.username, me.username]);

  const mutation = useMutation({
    mutationFn: (input: UpdateProfileInput) => api<Me>('/me', { method: 'PATCH', body: input }),
    onSuccess: (updated) => {
      qc.setQueryData(['me', updated.id], updated);
      void qc.invalidateQueries({ queryKey: ['dashboard'] });
      setSaved(true);
      onSaved?.(updated);
    },
  });

  const parsed = updateProfileSchema.safeParse({
    username: form.username || undefined,
    displayName: form.displayName || undefined,
    tiktokHandle: form.tiktokHandle ? form.tiktokHandle : null,
    bio: form.bio,
    avatarUrl: form.avatarUrl ? form.avatarUrl : null,
  });
  const fieldError = (path: string) => (parsed.success ? undefined : parsed.error.issues.find((i) => i.path[0] === path)?.message);

  const onSubmit = (e: FormEvent) => {
    e.preventDefault();
    setSaved(false);
    if (!parsed.success || !form.username) return;
    mutation.mutate(parsed.data);
  };

  const set = (k: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) => {
    setSaved(false);
    setForm((f) => ({ ...f, [k]: e.target.value }));
  };

  const usernameHint =
    usernameStatus.state === 'checking' ? 'Verificando…' : usernameStatus.state === 'ok' ? '✓ Disponível' : 'Seu endereço público: tikview/@usuario';

  return (
    <form onSubmit={onSubmit} className="space-y-4" noValidate>
      {mutation.isError && <Alert>{errorMessage(mutation.error)}</Alert>}
      {saved && <Alert kind="success">Perfil salvo com sucesso.</Alert>}
      <div className="grid gap-4 sm:grid-cols-2">
        <Input
          label="Nome de usuário"
          required
          autoCapitalize="none"
          value={form.username}
          onChange={set('username')}
          hint={usernameHint}
          error={usernameStatus.state === 'taken' ? usernameStatus.reason : form.username ? fieldError('username') : undefined}
        />
        <Input label="Nome de exibição" maxLength={60} value={form.displayName} onChange={set('displayName')} error={fieldError('displayName')} />
      </div>
      <Input
        label="Usuário do TikTok"
        placeholder="@seuusuario"
        autoCapitalize="none"
        value={form.tiktokHandle}
        onChange={set('tiktokHandle')}
        error={form.tiktokHandle ? fieldError('tiktokHandle') : undefined}
      />
      <Input
        label="URL da foto (opcional)"
        type="url"
        placeholder="https://"
        value={form.avatarUrl}
        onChange={set('avatarUrl')}
        error={form.avatarUrl ? fieldError('avatarUrl') : undefined}
      />
      <Textarea label="Bio" maxLength={280} value={form.bio} onChange={set('bio')} hint={`${form.bio.length}/280`} />
      <Button
        type="submit"
        loading={mutation.isPending}
        disabled={!form.username || !parsed.success || usernameStatus.state === 'taken' || usernameStatus.state === 'checking'}
      >
        {submitLabel}
      </Button>
    </form>
  );
}
