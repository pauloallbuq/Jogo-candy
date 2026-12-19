import { desc, eq } from 'drizzle-orm';
import { db, type DbOrTx } from '../../db/client.js';
import { activities } from '../../db/schema/index.js';

export async function recordActivity(
  input: { userId: string; kind: string; message: string; metadata?: Record<string, unknown> },
  conn: DbOrTx = db,
) {
  await conn.insert(activities).values(input);
}

export async function listActivities(userId: string, limit = 20) {
  const rows = await db
    .select()
    .from(activities)
    .where(eq(activities.userId, userId))
    .orderBy(desc(activities.createdAt))
    .limit(limit);
  return rows.map((a) => ({ id: a.id, kind: a.kind, message: a.message, createdAt: a.createdAt.toISOString() }));
}
