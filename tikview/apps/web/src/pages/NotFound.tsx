import { Link } from 'react-router';

export function NotFoundPage() {
  return (
    <div className="grid min-h-dvh place-items-center px-4 text-center">
      <div>
        <p className="text-6xl font-extrabold text-gradient">404</p>
        <p className="mt-2 text-white/60">Página não encontrada.</p>
        <Link to="/" className="mt-6 inline-block font-semibold text-brand-300 hover:text-brand-200">
          Voltar ao início
        </Link>
      </div>
    </div>
  );
}
