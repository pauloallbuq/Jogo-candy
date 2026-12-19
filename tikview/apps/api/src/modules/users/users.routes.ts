import { Router } from 'express';
import { z } from 'zod';
import { updateProfileSchema, usernameSchema } from '@tikview/shared';
import { currentUser, requireAuth } from '../../middleware/auth.js';
import { parse } from '../../lib/validate.js';
import { getPublicProfileByUsername, isUsernameAvailable, toMe, updateProfile } from './users.service.js';

export const usersRouter = Router();

usersRouter.get('/me', requireAuth, (req, res) => {
  res.json({ data: toMe(currentUser(req)) });
});

usersRouter.patch('/me', requireAuth, async (req, res) => {
  const input = parse(updateProfileSchema, req.body);
  const user = await updateProfile(currentUser(req).id, input);
  res.json({ data: toMe(user) });
});

usersRouter.get('/usernames/:username/availability', requireAuth, async (req, res) => {
  const result = usernameSchema.safeParse(req.params.username);
  if (!result.success) {
    res.json({ data: { available: false, reason: result.error.issues[0]?.message } });
    return;
  }
  const available = await isUsernameAvailable(result.data);
  res.json({ data: { available, reason: available ? undefined : 'Já está em uso' } });
});

usersRouter.get('/profiles/:username', async (req, res) => {
  const username = parse(z.string().min(1).max(24), req.params.username);
  res.json({ data: await getPublicProfileByUsername(username) });
});
