import { clsx } from 'clsx';
import { Link } from 'react-router';

export function Logo({ className, to = '/' }: { className?: string; to?: string }) {
  return (
    <Link to={to} className={clsx('inline-flex items-center gap-2 font-bold tracking-tight', className)} aria-label="Tikview — início">
      <span className="grid size-8 place-items-center rounded-lg bg-gradient-to-br from-brand-500 to-brand-700 shadow-lg shadow-brand-700/40">
        <svg viewBox="0 0 24 24" className="size-4 fill-white" aria-hidden>
          <path d="M8 5v14l11-7z" />
        </svg>
      </span>
      <span className="text-lg">
        Tik<span className="text-gradient">view</span>
      </span>
    </Link>
  );
}
