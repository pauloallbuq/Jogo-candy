import { clsx } from 'clsx';
import { ArrowDownLeft, ArrowUpRight } from 'lucide-react';
import { TRANSACTION_LABELS, type PointTransactionDTO } from '@tikview/shared';
import { formatDateTime, formatPoints } from '@/lib/format';

export function TransactionList({ items }: { items: PointTransactionDTO[] }) {
  return (
    <ul className="divide-y divide-white/[0.06]">
      {items.map((t) => {
        const credit = t.amount > 0;
        return (
          <li key={t.id} className="flex items-center gap-3 py-3">
            <span
              className={clsx(
                'grid size-9 shrink-0 place-items-center rounded-xl',
                credit ? 'bg-emerald-500/10 text-emerald-300' : 'bg-red-500/10 text-red-300',
              )}
              aria-hidden
            >
              {credit ? <ArrowDownLeft className="size-4" /> : <ArrowUpRight className="size-4" />}
            </span>
            <div className="min-w-0 flex-1">
              <p className="truncate text-sm font-medium">{TRANSACTION_LABELS[t.type]}</p>
              <p className="truncate text-xs text-white/40">
                {formatDateTime(t.createdAt)}
                {t.description ? ` · ${t.description}` : ''}
              </p>
            </div>
            <div className="text-right">
              <p className={clsx('text-sm font-semibold tabular-nums', credit ? 'text-emerald-300' : 'text-red-300')}>
                {credit ? '+' : '−'}
                {formatPoints(Math.abs(t.amount))}
              </p>
              <p className="text-xs tabular-nums text-white/40">saldo {formatPoints(t.balanceAfter)}</p>
            </div>
          </li>
        );
      })}
    </ul>
  );
}
