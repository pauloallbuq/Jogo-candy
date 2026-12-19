import { useQuery } from '@tanstack/react-query';
import { Activity, Coins, TrendingDown, TrendingUp } from 'lucide-react';
import { Link } from 'react-router';
import type { Me, PointTransactionDTO } from '@tikview/shared';
import { TransactionList } from '@/components/TransactionList';
import { Card, CardHeader } from '@/components/ui/Card';
import { Alert, EmptyState, Spinner } from '@/components/ui/feedback';
import { api, errorMessage } from '@/lib/api';
import { formatPoints, timeAgo } from '@/lib/format';

interface DashboardData {
  user: Me;
  wallet: { balance: number; totalEarned: number; totalSpent: number };
  recentTransactions: PointTransactionDTO[];
  activities: { id: string; kind: string; message: string; createdAt: string }[];
}

function Stat({ label, value, icon: Icon, accent }: { label: string; value: string; icon: typeof Coins; accent?: boolean }) {
  return (
    <Card className={accent ? 'bg-gradient-to-br from-brand-600/30 to-brand-900/20 ring-1 ring-brand-500/30' : ''}>
      <div className="flex items-center justify-between">
        <p className="text-sm text-white/60">{label}</p>
        <Icon className="size-5 text-brand-300" aria-hidden />
      </div>
      <p className="mt-3 text-3xl font-bold tabular-nums tracking-tight">{value}</p>
    </Card>
  );
}

export function DashboardPage() {
  const q = useQuery({ queryKey: ['dashboard'], queryFn: () => api<DashboardData>('/dashboard') });

  if (q.isLoading) return <div className="grid place-items-center py-20"><Spinner /></div>;
  if (q.isError) return <Alert>{errorMessage(q.error)} <button className="underline" onClick={() => void q.refetch()}>Tentar novamente</button></Alert>;
  const d = q.data!;
  const name = d.user.displayName || d.user.username;

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight sm:text-3xl">
          Olá, <span className="text-gradient">{name}</span>
        </h1>
        <p className="mt-1 text-sm text-white/50">Acompanhe seus pontos e atividades no Tikview.</p>
      </div>

      <div className="grid gap-4 sm:grid-cols-3">
        <Stat label="Saldo de pontos" value={formatPoints(d.wallet.balance)} icon={Coins} accent />
        <Stat label="Total ganho" value={formatPoints(d.wallet.totalEarned)} icon={TrendingUp} />
        <Stat label="Total investido" value={formatPoints(d.wallet.totalSpent)} icon={TrendingDown} />
      </div>

      <div className="grid gap-6 lg:grid-cols-2">
        <Card>
          <CardHeader
            title="Últimas transações"
            action={
              <Link to="/app/carteira" className="rounded-lg px-3 py-1.5 text-sm font-semibold text-white/70 hover:bg-white/5 hover:text-white">
                Ver carteira
              </Link>
            }
          />
          {d.recentTransactions.length ? (
            <TransactionList items={d.recentTransactions} />
          ) : (
            <EmptyState title="Nenhuma movimentação ainda" description="Seus ganhos e gastos de pontos aparecerão aqui." />
          )}
        </Card>
        <Card>
          <CardHeader title="Atividades recentes" />
          {d.activities.length ? (
            <ul className="space-y-3">
              {d.activities.map((a) => (
                <li key={a.id} className="flex gap-3">
                  <span className="mt-0.5 grid size-8 shrink-0 place-items-center rounded-lg bg-brand-500/10 text-brand-300" aria-hidden>
                    <Activity className="size-4" />
                  </span>
                  <div>
                    <p className="text-sm">{a.message}</p>
                    <p className="text-xs text-white/40">{timeAgo(a.createdAt)}</p>
                  </div>
                </li>
              ))}
            </ul>
          ) : (
            <EmptyState title="Sem atividades" />
          )}
        </Card>
      </div>
    </div>
  );
}
