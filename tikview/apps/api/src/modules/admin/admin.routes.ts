import { Router } from 'express';
import { z } from 'zod';
import { USER_ROLES, USER_STATUSES } from '@tikview/shared';
import { currentUser, requireAuth, requireRole } from '../../middleware/auth.js';
import { parse } from '../../lib/validate.js';
import { adjustPoints, getUserDetail, listAuditLogs, listUsers, updateUserAccess } from './admin.service.js';

export const adminRouter = Router();
adminRouter.use(requireAuth, requireRole('admin'));

const idParam = z.object({ id: z.uuid() });

adminRouter.get('/users', async (req, res) => {
  const q = parse(
    z.object({
      q: z.string().trim().max(100).optional(),
      status: z.enum(USER_STATUSES).optional(),
      page: z.coerce.number().int().min(1).default(1),
      pageSize: z.coerce.number().int().min(1).max(100).default(20),
    }),
    req.query,
  );
  res.json({ data: await listUsers(q) });
});

adminRouter.get('/users/:id', async (req, res) => {
  const { id } = parse(idParam, req.params);
  res.json({ data: await getUserDetail(id) });
});

adminRouter.patch('/users/:id', async (req, res) => {
  const { id } = parse(idParam, req.params);
  const body = parse(
    z.object({ role: z.enum(USER_ROLES).optional(), status: z.enum(USER_STATUSES).optional() }).refine((b) => b.role || b.status, 'Nada para atualizar'),
    req.body,
  );
  res.json({ data: await updateUserAccess(currentUser(req).id, id, body) });
});

adminRouter.post('/users/:id/points', async (req, res) => {
  const { id } = parse(idParam, req.params);
  const body = parse(
    z.object({
      amount: z.number().int().refine((n) => n !== 0, 'Valor não pode ser zero'),
      reason: z.string().trim().min(5, 'Informe o motivo (mín. 5 caracteres)').max(200),
      requestId: z.uuid().optional(),
    }),
    req.body,
  );
  const result = await adjustPoints(currentUser(req).id, id, body);
  res.status(result.created ? 201 : 200).json({ data: result });
});

adminRouter.get('/audit-logs', async (_req, res) => {
  res.json({ data: await listAuditLogs() });
});
