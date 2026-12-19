import { BrowserRouter, Route, Routes } from 'react-router';
import { AppShell } from '@/components/layout/AppShell';
import { GuestOnly, RequireAdmin, RequireAuth } from '@/components/layout/guards';
import { isConfigured } from '@/lib/config';
import { AdminUsersPage } from '@/pages/admin/AdminUsers';
import { ConfigMissingPage } from '@/pages/ConfigMissing';
import { DashboardPage } from '@/pages/Dashboard';
import { ForgotPasswordPage } from '@/pages/ForgotPassword';
import { LandingPage } from '@/pages/Landing';
import { LoginPage } from '@/pages/Login';
import { NotFoundPage } from '@/pages/NotFound';
import { OnboardingPage } from '@/pages/Onboarding';
import { ProfilePage } from '@/pages/Profile';
import { PublicProfilePage } from '@/pages/PublicProfile';
import { RegisterPage } from '@/pages/Register';
import { ResetPasswordPage } from '@/pages/ResetPassword';
import { WalletPage } from '@/pages/Wallet';

export function App() {
  if (!isConfigured) return <ConfigMissingPage />;
  return (
    <BrowserRouter>
      <Routes>
        <Route path="/" element={<LandingPage />} />
        <Route path="/login" element={<GuestOnly><LoginPage /></GuestOnly>} />
        <Route path="/cadastro" element={<GuestOnly><RegisterPage /></GuestOnly>} />
        <Route path="/recuperar-senha" element={<GuestOnly><ForgotPasswordPage /></GuestOnly>} />
        <Route path="/redefinir-senha" element={<ResetPasswordPage />} />
        <Route path="/onboarding" element={<RequireAuth allowNotOnboarded><OnboardingPage /></RequireAuth>} />
        <Route path="/:handle" element={<PublicProfilePage />} />
        <Route path="/app" element={<RequireAuth><AppShell /></RequireAuth>}>
          <Route index element={<DashboardPage />} />
          <Route path="carteira" element={<WalletPage />} />
          <Route path="perfil" element={<ProfilePage />} />
          <Route path="admin" element={<RequireAdmin><AdminUsersPage /></RequireAdmin>} />
        </Route>
        <Route path="*" element={<NotFoundPage />} />
      </Routes>
    </BrowserRouter>
  );
}
