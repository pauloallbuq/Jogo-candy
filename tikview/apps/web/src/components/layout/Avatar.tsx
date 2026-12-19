import { clsx } from 'clsx';

export function Avatar({ name, url, className }: { name: string; url?: string | null; className?: string }) {
  const initials = name
    .split(/[\s._]+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((p) => p[0]?.toUpperCase())
    .join('');
  return url ? (
    <img src={url} alt="" className={clsx('size-9 rounded-full object-cover ring-2 ring-brand-500/40', className)} referrerPolicy="no-referrer" />
  ) : (
    <span
      aria-hidden
      className={clsx('grid size-9 place-items-center rounded-full bg-gradient-to-br from-brand-500 to-brand-700 text-sm font-semibold', className)}
    >
      {initials || '?'}
    </span>
  );
}
