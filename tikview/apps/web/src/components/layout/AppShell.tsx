import { clsx } from 'clsx';
import { Coins, LogOut } from 'lucide-react';
import { NavLink, Outlet, useNavigate } from 'react-router';
import { useAuth } from '@/auth/AuthProvider';
import { Logo } from '@/components/ui/Logo';
import { formatPoints } from '@/lib/format';
import { Avatar } from './Avatar';
import { NAV_ITEMS } from './nav';

export function AppShell() {
  const { me, signOut } = useAuth();
  const navigate = useNavigate();
  const items = NAV_ITEMS.filter((i) => !i.adminOnly || me?.role === 'admin');
  const name = me?.displayName || me?.username || me?.email || '';

  const handleSignOut = async () => {
    await signOut();
    navigate('/login', { replace: true });
  };

  return (
    <div className="min-h-dvh lg:grid lg:grid-cols-[260px_1fr]">
      {/* Sidebar (desktop) */}
      <aside className="sticky top-0 hidden h-dvh flex-col border-r border-white/[0.06] bg-ink-950/60 p-5 backdrop-blur-xl lg:flex">
        <Logo to="/app" />
        <nav className="mt-8 flex flex-1 flex-col gap-1" aria-label="Principal">
          {items.map(({ to, label, icon: Icon }) => (
            <NavLink
              key={to}
              to={to}
              end={to === '/app'}
              className={({ isActive }) =>
                clsx(
                  'flex items-center gap-3 rounded-xl px-3 py-2.5 text-sm font-medium transition',
                  isActive ? 'bg-brand-500/15 text-white ring-1 ring-brand-500/30' : 'text-white/60 hover:bg-white/5 hover:text-white',
                )
              }
            >
              <Icon className="size-[18px]" aria-hidden />
              {label}
            </NavLink>
          ))}
        </nav>
        <div className="glass flex items-center gap-3 rounded-2xl p-3">
          <Avatar name={name} url={me?.avatarUrl} />
          <div className="min-w-0 flex-1">
            <p className="truncate text-sm font-medium">{name}</p>
            {me?.username && <p className="truncate text-xs text-white/40">@{me.username}</p>}
          </div>
          <button onClick={handleSignOut} className="rounded-lg p-2 text-white/50 hover:bg-white/5 hover:text-white" aria-label="Sair" title="Sair">
            <LogOut className="size-4" />
          </button>
        </div>
      </aside>

      <div className="flex min-h-dvh flex-col">
        {/* Topbar */}
        <header className="sticky top-0 z-20 flex h-16 items-center justify-between gap-3 border-b border-white/[0.06] bg-ink-950/70 px-4 backdrop-blur-xl sm:px-6">
          <div className="lg:hidden">
            <Logo to="/app" />
          </div>
          <div className="hidden lg:block" />
          <div className="flex items-center gap-2">
            <NavLink
              to="/app/carteira"
              className="flex items-center gap-2 rounded-full border border-brand-500/30 bg-brand-500/10 px-3 py-1.5 text-sm font-semibold text-brand-200 hover:bg-brand-500/20"
              aria-label="Saldo de pontos"
            >
              <Coins className="size-4" aria-hidden />
              {formatPoints(me?.pointsBalance ?? 0)}
            </NavLink>
            <button onClick={handleSignOut} className="rounded-lg p-2 text-white/50 hover:bg-white/5 hover:text-white lg:hidden" aria-label="Sair">
              <LogOut className="size-5" />
            </button>
          </div>
        </header>

        <main className="mx-auto w-full max-w-6xl flex-1 px-4 pb-28 pt-6 sm:px-6 lg:pb-10">
          <Outlet />
        </main>

        {/* Bottom nav (mobile) */}
        <nav
          className="fixed inset-x-0 bottom-0 z-30 border-t border-white/[0.06] bg-ink-950/90 backdrop-blur-xl lg:hidden"
          style={{ paddingBottom: 'env(safe-area-inset-bottom)' }}
          aria-label="Principal"
        >
          <ul className="mx-auto flex max-w-md justify-around">
            {items.map(({ to, label, icon: Icon }) => (
              <li key={to}>
                <NavLink
                  to={to}
                  end={to === '/app'}
                  className={({ isActive }) =>
                    clsx('flex flex-col items-center gap-1 px-4 py-2.5 text-[11px] font-medium', isActive ? 'text-brand-300' : 'text-white/50')
                  }
                >
                  <Icon className="size-5" aria-hidden />
                  {label}
                </NavLink>
              </li>
            ))}
          </ul>
        </nav>
      </div>
    </div>
  );
}
