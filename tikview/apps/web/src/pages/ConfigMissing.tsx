import { Logo } from '@/components/ui/Logo';

/** Exibida quando o .env do frontend não está configurado — nunca simulamos login. */
export function ConfigMissingPage() {
  return (
    <div className="grid min-h-dvh place-items-center px-4">
      <div className="glass max-w-lg rounded-3xl p-8">
        <Logo />
        <h1 className="mt-6 text-xl font-bold">Configuração necessária</h1>
        <p className="mt-2 text-sm text-white/60">
          Defina <code className="text-brand-300">VITE_SUPABASE_URL</code> e <code className="text-brand-300">VITE_SUPABASE_ANON_KEY</code> no
          arquivo <code>apps/web/.env</code> (veja <code>.env.example</code>) e reinicie o servidor de desenvolvimento.
        </p>
      </div>
    </div>
  );
}
