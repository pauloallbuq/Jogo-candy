import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Search } from 'lucide-react';
import { useState, type FormEvent } from 'react';
import { USER_STATUSES, type Me, type UserStatus } from '@tikview/shared';
import { useAuth } from '@/auth/AuthProvider';
import { Avatar } from '@/components/layout/Avatar';
import { Button } from '@/components/ui/Button';
import { Card, CardHeader } from '@/components/ui/Card';
import { Alert, EmptyState, Spinner } from '@/components/ui/feedback';
import { Input } from '@/components/ui/Input';
import { api, errorMessage } from '@/lib/api';
import { formatDateTime, formatPoints } from '@/lib/format';

interface UsersPage { items: Me[]; total: number; page: number; pageSize: number }
interface UserDetail { user: Me; ledger: { cached: number; computed: number; consistent: boolean } }

const STATUS_LABEL: Record<UserStatus, string> = { active: 'Ativo', suspended: 'Suspenso', banned: 'Banido' };

function UserPanel({ userId, onClose }: { userId: string; onClose: () => void }) {
  const qc = useQueryClient();
  const { me } = useAuth();
  const detail = useQuery({ queryKey: ['admin-user', userId], queryFn: () => api<UserDetail>(`/admin/users/${userId}`) });
  const [amount, setAmount] = useState('');
  const [reason, setReason] = useState('');
  const [requestId, setRequestId] = useState(() => crypto.randomUUID());

  const refresh = () => {
    void qc.invalidateQueries({ queryKey: ['admin-user', userId] });
    void qc.invalidateQueries({ queryKey: ['admin-users'] });
    // O usuário ajustado pode ser o próprio admin: mantém saldo do topo/carteira atualizados.
    void qc.invalidateQueries({ queryKey: ['me'] });
    void qc.invalidateQueries({ queryKey: ['wallet'] });
    void qc.invalidateQueries({ queryKey: ['wallet-transactions'] });
    void qc.invalidateQueries({ queryKey: ['dashboard'] });
  };

  const adjust = useMutation({
    mutationFn: () => api(`/admin/users/${userId}/points`, { method: 'POST', body: { amount: Number(amount), reason, requestId } }),
    onSuccess: () => {
      setAmount('');
      setReason('');
      setRequestId(crypto.randomUUID());
      refresh();
    },
  });
  const access = useMutation({
    mutationFn: (patch: { status?: UserStatus; role?: 'user' | 'admin' }) => api(`/admin/users/${userId}`, { method: 'PATCH', body: patch }),
    onSuccess: refresh,
  });

  const onAdjust = (e: FormEvent) => {
    e.preventDefault();
    const n = Number(amount);
    if (!Number.isInteger(n) || n === 0 || reason.trim().length < 5) return;
    if (!window.confirm(`Confirmar ${n > 0 ? 'crédito' : 'débito'} de ${Math.abs(n)} pontos?`)) return;
    adjust.mutate();
  };

  if (detail.isLoading) return <Card><Spinner /></Card>;
  if (detail.isError) return <Card><Alert>{errorMessage(detail.error)}</Alert></Card>;
  const { user, ledger } = detail.data!;
  const isSelf = me?.id === user.id;

  return (
    <Card className="space-y-5">
      <div className="flex items-start justify-between gap-3">
        <div className="flex items-center gap-3">
          <Avatar name={user.displayName || user.email} url={user.avatarUrl} className="size-12" />
          <div className="min-w-0">
            <p className="truncate font-semibold">{user.displayName || user.username || '—'}</p>
            <p className="truncate text-sm text-white/50">{user.email}</p>
          </div>
        </div>
        <Button variant="ghost" size="sm" onClick={onClose}>Fechar</Button>
      </div>

      <dl className="grid grid-cols-2 gap-3 text-sm">
        <div><dt className="text-white/40">Saldo</dt><dd className="font-semibold tabular-nums">{formatPoints(user.pointsBalance)}</dd></div>
        <div>
          <dt className="text-white/40">Ledger</dt>
          <dd className={ledger.consistent ? 'text-emerald-300' : 'text-red-300'}>
            {ledger.consistent ? 'Consistente' : `Divergente (histórico: ${ledger.computed})`}
          </dd>
        </div>
        <div><dt className="text-white/40">Cadastro</dt><dd>{formatDateTime(user.createdAt)}</dd></div>
        <div><dt className="text-white/40">Usuário</dt><dd>{user.username ? `@${user.username}` : '—'}</dd></div>
      </dl>

      {(access.isError || adjust.isError) && <Alert>{errorMessage(access.error ?? adjust.error)}</Alert>}
      {adjust.isSuccess && <Alert kind="success">Ajuste registrado no ledger.</Alert>}

      <div className="grid grid-cols-2 gap-3">
        <label className="space-y-1.5 text-sm">
          <span className="text-white/60">Status</span>
          <select
            disabled={isSelf || access.isPending}
            value={user.status}
            onChange={(e) => access.mutate({ status: e.target.value as UserStatus })}
            className="w-full rounded-lg border border-white/10 bg-ink-850 px-3 py-2 disabled:opacity-50"
          >
            {USER_STATUSES.map((s) => <option key={s} value={s}>{STATUS_LABEL[s]}</option>)}
          </select>
        </label>
        <label className="space-y-1.5 text-sm">
          <span className="text-white/60">Papel</span>
          <select
            disabled={isSelf || access.isPending}
            value={user.role}
            onChange={(e) => access.mutate({ role: e.target.value as 'user' | 'admin' })}
            className="w-full rounded-lg border border-white/10 bg-ink-850 px-3 py-2 disabled:opacity-50"
          >
            <option value="user">Usuário</option>
            <option value="admin">Administrador</option>
          </select>
        </label>
      </div>
      {isSelf && <p className="text-xs text-white/40">Você não pode alterar o próprio status ou papel.</p>}

      <form onSubmit={onAdjust} className="space-y-3 border-t border-white/[0.06] pt-5">
        <p className="text-sm font-semibold">Ajuste manual de pontos</p>
        <Input label="Quantidade (negativo para debitar)" type="number" step={1} value={amount} onChange={(e) => setAmount(e.target.value)} />
        <Input label="Motivo (registrado na auditoria)" value={reason} maxLength={200} onChange={(e) => setReason(e.target.value)} />
        <Button type="submit" loading={adjust.isPending} disabled={!amount || Number(amount) === 0 || !Number.isInteger(Number(amount)) || reason.trim().length < 5}>
          Registrar ajuste
        </Button>
      </form>
    </Card>
  );
}

export function AdminUsersPage() {
  const [search, setSearch] = useState('');
  const [q, setQ] = useState('');
  const [status, setStatus] = useState<UserStatus | ''>('');
  const [page, setPage] = useState(1);
  const [selected, setSelected] = useState<string | null>(null);

  const users = useQuery({
    queryKey: ['admin-users', q, status, page],
    queryFn: () => api<UsersPage>('/admin/users', { query: { q, status, page, pageSize: 20 } }),
    placeholderData: keepPreviousData,
  });
  const totalPages = users.data ? Math.max(1, Math.ceil(users.data.total / users.data.pageSize)) : 1;

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight">Painel administrativo</h1>
        <p className="text-sm text-white/50">Gestão de usuários, acesso e saldos.</p>
      </div>
      <div className="grid gap-6 xl:grid-cols-[1fr_380px]">
        <Card>
          <CardHeader title="Usuários" subtitle={users.data ? `${users.data.total} encontrados` : undefined} />
          <form
            className="mb-4 flex flex-col gap-2 sm:flex-row"
            onSubmit={(e) => {
              e.preventDefault();
              setPage(1);
              setQ(search.trim());
            }}
          >
            <div className="relative flex-1">
              <Search className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-white/30" aria-hidden />
              <input
                aria-label="Buscar usuários"
                placeholder="Buscar por e-mail, usuário ou nome"
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                className="h-11 w-full rounded-xl border border-white/10 bg-ink-850 pl-9 pr-3 text-sm focus:border-brand-500 focus:outline-none"
              />
            </div>
            <select
              aria-label="Filtrar status"
              value={status}
              onChange={(e) => { setPage(1); setStatus(e.target.value as UserStatus | ''); }}
              className="h-11 rounded-xl border border-white/10 bg-ink-850 px-3 text-sm"
            >
              <option value="">Todos</option>
              {USER_STATUSES.map((s) => <option key={s} value={s}>{STATUS_LABEL[s]}</option>)}
            </select>
            <Button type="submit" variant="secondary">Buscar</Button>
          </form>

          {users.isLoading ? (
            <div className="grid place-items-center py-10"><Spinner /></div>
          ) : users.isError ? (
            <Alert>{errorMessage(users.error)}</Alert>
          ) : users.data!.items.length === 0 ? (
            <EmptyState title="Nenhum usuário encontrado" />
          ) : (
            <>
              <ul className="divide-y divide-white/[0.06]">
                {users.data!.items.map((u) => (
                  <li key={u.id}>
                    <button
                      onClick={() => setSelected(u.id)}
                      className={`flex w-full items-center gap-3 rounded-xl px-2 py-3 text-left hover:bg-white/[0.03] ${selected === u.id ? 'bg-brand-500/10' : ''}`}
                    >
                      <Avatar name={u.displayName || u.email} url={u.avatarUrl} />
                      <div className="min-w-0 flex-1">
                        <p className="truncate text-sm font-medium">
                          {u.displayName || u.username || u.email}
                          {u.role === 'admin' && <span className="ml-2 rounded bg-brand-500/20 px-1.5 py-0.5 text-[10px] uppercase text-brand-200">admin</span>}
                        </p>
                        <p className="truncate text-xs text-white/40">{u.email}</p>
                      </div>
                      <div className="text-right text-xs">
                        <p className="font-semibold tabular-nums">{formatPoints(u.pointsBalance)} pts</p>
                        <p className={u.status === 'active' ? 'text-emerald-300' : 'text-red-300'}>{STATUS_LABEL[u.status]}</p>
                      </div>
                    </button>
                  </li>
                ))}
              </ul>
              <div className="mt-4 flex items-center justify-between text-sm text-white/50">
                <span>Página {page} de {totalPages}</span>
                <div className="flex gap-2">
                  <Button variant="secondary" size="sm" disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>Anterior</Button>
                  <Button variant="secondary" size="sm" disabled={page >= totalPages} onClick={() => setPage((p) => p + 1)}>Próxima</Button>
                </div>
              </div>
            </>
          )}
        </Card>
        {selected ? (
          <UserPanel key={selected} userId={selected} onClose={() => setSelected(null)} />
        ) : (
          <Card className="hidden h-fit xl:block">
            <EmptyState title="Selecione um usuário" description="Veja detalhes, altere status e ajuste pontos." />
          </Card>
        )}
      </div>
    </div>
  );
}
