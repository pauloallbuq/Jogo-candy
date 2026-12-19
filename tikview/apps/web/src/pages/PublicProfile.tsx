import { useQuery } from '@tanstack/react-query';
import { useParams } from 'react-router';
import type { PublicProfile } from '@tikview/shared';
import { Avatar } from '@/components/layout/Avatar';
import { Card } from '@/components/ui/Card';
import { Alert, FullPageSpinner } from '@/components/ui/feedback';
import { Logo } from '@/components/ui/Logo';
import { api, errorMessage } from '@/lib/api';
import { NotFoundPage } from './NotFound';

export function PublicProfilePage() {
  const { handle = '' } = useParams();
  const username = handle.replace(/^@/, '');
  const isHandle = handle.startsWith('@');
  const q = useQuery({
    queryKey: ['profile', username],
    queryFn: () => api<PublicProfile>(`/profiles/${encodeURIComponent(username)}`),
    enabled: isHandle,
  });

  if (!isHandle) return <NotFoundPage />;
  if (q.isLoading) return <FullPageSpinner />;
  return (
    <div className="mx-auto max-w-2xl px-4 py-8">
      <Logo />
      <div className="mt-8">
        {q.isError ? (
          <Alert>{errorMessage(q.error)}</Alert>
        ) : (
          <Card className="text-center">
            <Avatar name={q.data!.displayName || q.data!.username || ''} url={q.data!.avatarUrl} className="mx-auto size-24 text-2xl" />
            <h1 className="mt-4 text-2xl font-bold">{q.data!.displayName || q.data!.username}</h1>
            <p className="text-white/50">@{q.data!.username}</p>
            {q.data!.bio && <p className="mx-auto mt-4 max-w-md whitespace-pre-line text-sm text-white/80">{q.data!.bio}</p>}
            {q.data!.tiktokHandle && (
              <a
                href={`https://www.tiktok.com/@${q.data!.tiktokHandle}`}
                target="_blank"
                rel="noopener noreferrer"
                className="mt-6 inline-flex h-11 items-center rounded-xl bg-white px-5 text-sm font-semibold text-black hover:bg-white/90"
              >
                Ver @{q.data!.tiktokHandle} no TikTok
              </a>
            )}
          </Card>
        )}
      </div>
    </div>
  );
}
