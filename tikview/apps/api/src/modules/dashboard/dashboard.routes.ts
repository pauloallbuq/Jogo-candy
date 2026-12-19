import { Router } from 'express';
import { currentUser, requireAuth } from '../../middleware/auth.js';
import { listActivities } from '../activities/activities.service.js';
import { toMe } from '../users/users.service.js';
import { getWalletSummary, listTransactions } from '../wallet/wallet.service.js';

export const dashboardRouter = Router();

dashboardRouter.get('/', requireAuth, async (req, res) => {
  const user = currentUser(req);
  const [summary, recent, recentActivities] = await Promise.all([
    getWalletSummary(user.id),
    listTransactions(user.id, { limit: 5 }),
    listActivities(user.id, 10),
  ]);
  res.json({
    data: {
      user: toMe(user),
      wallet: { balance: user.pointsBalance, totalEarned: summary.earned, totalSpent: summary.spent },
      recentTransactions: recent.items,
      activities: recentActivities,
    },
  });
});
