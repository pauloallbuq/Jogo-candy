import { Router } from 'express';
import { z } from 'zod';
import { TRANSACTION_TYPES, paginationSchema } from '@tikview/shared';
import { currentUser, requireAuth } from '../../middleware/auth.js';
import { parse } from '../../lib/validate.js';
import { getWalletSummary, listTransactions } from './wallet.service.js';

export const walletRouter = Router();
walletRouter.use(requireAuth);

walletRouter.get('/', async (req, res) => {
  const user = currentUser(req);
  const summary = await getWalletSummary(user.id);
  res.json({ data: { balance: user.pointsBalance, totalEarned: summary.earned, totalSpent: summary.spent, transactionsCount: summary.count } });
});

walletRouter.get('/transactions', async (req, res) => {
  const q = parse(paginationSchema.extend({ type: z.enum(TRANSACTION_TYPES).optional() }), req.query);
  res.json({ data: await listTransactions(currentUser(req).id, q) });
});
