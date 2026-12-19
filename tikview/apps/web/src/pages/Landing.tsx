import { Compass, Megaphone, Trophy } from 'lucide-react';
import { Link } from 'react-router';
import { useAuth } from '@/auth/AuthProvider';
import { Logo } from '@/components/ui/Logo';

const FEATURES = [
  { icon: Compass, title: 'Descubra criadores', text: 'Encontre vídeos e criadores do TikTok selecionados pela comunidade.' },
  { icon: Megaphone, title: 'Divulgue seu conteúdo', text: 'Cadastre seus vídeos e invista pontos em campanhas de descoberta.' },
  { icon: Trophy, title: 'Ganhe pontos', text: 'Complete missões gratuitas, suba no ranking e desbloqueie conquistas.' },
];

export function LandingPage() {
  const { session } = useAuth();
  return (
    <div className="mx-auto flex min-h-dvh max-w-6xl flex-col px-4 sm:px-6">
      <header className="flex h-20 items-center justify-between">
        <Logo />
        <nav className="flex items-center gap-2">
          {session ? (
            <Link to="/app" className="rounded-xl bg-white px-4 py-2 text-sm font-semibold text-black hover:bg-white/90">
              Abrir app
            </Link>
          ) : (
            <>
              <Link to="/login" className="rounded-xl px-4 py-2 text-sm font-semibold text-white/80 hover:text-white">
                Entrar
              </Link>
              <Link to="/cadastro" className="rounded-xl bg-white px-4 py-2 text-sm font-semibold text-black hover:bg-white/90">
                Criar conta
              </Link>
            </>
          )}
        </nav>
      </header>

      <main className="flex flex-1 flex-col items-center justify-center py-16 text-center">
        <span className="rounded-full border border-brand-500/30 bg-brand-500/10 px-3 py-1 text-xs font-medium text-brand-200">
          Descoberta de criadores de conteúdo
        </span>
        <h1 className="mt-6 max-w-3xl text-4xl font-extrabold leading-tight tracking-tight sm:text-6xl">
          Seu conteúdo merece ser <span className="text-gradient">descoberto</span>.
        </h1>
        <p className="mt-5 max-w-xl text-base text-white/60 sm:text-lg">
          O Tikview conecta criadores e público: divulgue seus vídeos, descubra novos talentos e ganhe pontos por participar.
        </p>
        <div className="mt-8 flex flex-col gap-3 sm:flex-row">
          <Link
            to={session ? '/app' : '/cadastro'}
            className="inline-flex h-12 items-center justify-center rounded-xl bg-gradient-to-r from-brand-500 to-brand-700 px-6 font-semibold shadow-lg shadow-brand-700/30 hover:from-brand-400 hover:to-brand-600"
          >
            {session ? 'Ir para o dashboard' : 'Começar grátis'}
          </Link>
        </div>

        <div className="mt-20 grid w-full gap-4 text-left sm:grid-cols-3">
          {FEATURES.map(({ icon: Icon, title, text }) => (
            <div key={title} className="glass rounded-2xl p-6">
              <span className="grid size-10 place-items-center rounded-xl bg-brand-500/15 text-brand-300">
                <Icon className="size-5" aria-hidden />
              </span>
              <h2 className="mt-4 font-semibold">{title}</h2>
              <p className="mt-1 text-sm text-white/55">{text}</p>
            </div>
          ))}
        </div>
      </main>

      <footer className="py-8 text-center text-xs text-white/30">© {new Date().getFullYear()} Tikview. Não afiliado ao TikTok.</footer>
    </div>
  );
}
