import { LayoutDashboard, Shield, UserRound, Wallet, type LucideIcon } from 'lucide-react';

export interface NavItem {
  to: string;
  label: string;
  icon: LucideIcon;
  adminOnly?: boolean;
}

/**
 * Itens de navegação. Cada módulo novo (Feed, Missões, Loja, Campanhas, Ranking)
 * só entra aqui quando estiver implementado de ponta a ponta — sem links "fantasmas".
 */
export const NAV_ITEMS: NavItem[] = [
  { to: '/app', label: 'Início', icon: LayoutDashboard },
  { to: '/app/carteira', label: 'Carteira', icon: Wallet },
  { to: '/app/perfil', label: 'Perfil', icon: UserRound },
  { to: '/app/admin', label: 'Admin', icon: Shield, adminOnly: true },
];
