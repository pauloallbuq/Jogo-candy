import { useInfiniteQuery, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { TRANSACTION_LABELS, TRANSACTION_TYPES, type PointTransactionDTO, type TransactionType } from '@tikview/shared';
import { TransactionList } from '@/components/TransactionList';
import { Button } from '@/components/ui/Button';
import { Card, CardHeader } from '@/components/ui/Card';
import { Alert, EmptyState, Spinner } from '@/components/ui/feedback';
import { api, errorMessage } from '@/lib/api';
import { formatPoints } from '@/lib/format';

interface WalletSummary { balance: number; totalEarned: number; totalSpent: number; transactionsCount: number }
interface Page { items: PointTransactionDTO[]; nextCursor: string | null }

export function WalletPage() {
  const [type, setType] = useState<TransactionType | ''>('');
  const summary = useQuery({ queryKey: ['wallet'], queryFn: () => api<WalletSummary>('/wallet') });
  const tx = useInfiniteQuery({
    queryKey: ['wallet-transactions', type],
    initialPageParam: undefined as string | undefined,
    queryFn: ({ pageParam }) => api<Page>('/wallet/transactions', { query: { limit: 20, cursor: pageParam, type } }),
    getNextPageParam: (last) => last.nextCursor ?? undefined,
  });
  const items = tx.data?.pages.flatMap((p) => p.items) ?? [];

  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-bold tracking-tight">Carteira</h1>

      <Card className="bg-gradient-to-br from-brand-600/30 via-brand-800/20 to-transparent ring-1 ring-brand-500/30">
        {summary.isLoading ? (
          <Spinner />
        ) : summary.isError ? (
          <Alert>{errorMessage(summary.error)}</Alert>
        ) : (
          <div className="flex flex-wrap items-end justify-between gap-6">
            <div>
              <p className="text-sm text-white/60">Saldo disponível</p>
              <p className="mt-1 text-4xl font-bold tabular-nums tracking-tight sm:text-5xl">
                {formatPoints(summary.data!.balance)} <span className="text-lg font-medium text-white/50">pontos</span>
              </p>
            </div>
            <dl className="flex gap-8 text-sm">
              <div>
                <dt className="text-white/50">Ganhos</dt>
                <dd className="font-semibold text-emerald-300 tabular-nums">{summary.data!.totalEarned > 0 ? '+' : ''}{formatPoints(summary.data!.totalEarned)}</dd>
              </div>
              <div>
                <dt className="text-white/50">Gastos</dt>
                <dd className="font-semibold text-red-300 tabular-nums">{summary.data!.totalSpent > 0 ? '−' : ''}{formatPoints(summary.data!.totalSpent)}</dd>
              </div>
            </dl>
          </div>
        )}
      </Card>

      <Card>
        <CardHeader
          title="Histórico de transações"
          action={
            <select
              aria-label="Filtrar por tipo"
              value={type}
              onChange={(e) => setType(e.target.value as TransactionType | '')}
              className="rounded-lg border border-white/10 bg-ink-850 px-3 py-2 text-sm focus:border-brand-500 focus:outline-none"
            >
              <option value="">Todos os tipos</option>
              {TRANSACTION_TYPES.map((t) => (
                <option key={t} value={t}>{TRANSACTION_LABELS[t]}</option>
              ))}
            </select>
          }
        />
        {tx.isLoading ? (
          <div className="grid place-items-center py-10"><Spinner /></div>
        ) : tx.isError ? (
          <Alert>{errorMessage(tx.error)}</Alert>
        ) : items.length ? (
          <>
            <TransactionList items={items} />
            {tx.hasNextPage && (
              <div className="mt-4 flex justify-center">
                <Button variant="secondary" loading={tx.isFetchingNextPage} onClick={() => void tx.fetchNextPage()}>
                  Carregar mais
                </Button>
              </div>
            )}
          </>
        ) : (
          <EmptyState title="Nenhuma transação encontrada" description="Toda movimentação de pontos fica registrada aqui." />
        )}
      </Card>
    </div>
  );
}
