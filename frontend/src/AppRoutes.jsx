import { Navigate, Outlet, Route, Routes } from 'react-router-dom'

import ActivityPage from './pages/ActivityPage'
import AlertsPage from './pages/AlertsPage'
import AlertDetailPage from './pages/AlertDetailPage'
import AssetsPage from './pages/AssetsPage'
import CasesPage from './pages/CasesPage'
import LoginPage from './pages/LoginPage'
import MfaPage from './pages/MfaPage'
import MfaSetupPage from './pages/MfaSetupPage'
import OverviewPage from './pages/OverviewPage'
import TicketPage from './pages/TicketPage'
import GebruikersPage from './pages/GebruikersPage'
import AppLayout from './layouts/AppLayout'
import RequireLogin from './layouts/RequireLogin'
import RequireRecht from './layouts/RequireRecht'
import UserManagementPage from './pages/UserManagementPage'
import UserRegistrationPage from './pages/UserRegistrationPage'
import UserEditPage from './pages/UserEditPage'

import AlertsProvider from './features/alerts/state/AlertsProvider'
import PaginaFoutGrens from './components/PaginaFoutGrens'
import { NietGevonden } from './components/StatusMelding'

function AppRoutes({ query, onQueryChange }) {
  return (
    <Routes>
      <Route path="/" element={<Navigate to="/login" replace />} />
      <Route path="/login" element={<LoginPage />} />
      <Route path="/mfa" element={<MfaPage />} />
      {import.meta.env.DEV && <Route path="/mfa-setup" element={<MfaSetupPage />} />}

      <Route element={<RequireLogin />}>
        <Route element={<AlertsProvider query={query} onQueryChange={onQueryChange}><Outlet /></AlertsProvider>}>
          <Route element={<AppLayout query={query} onQueryChange={onQueryChange}><PaginaFoutGrens><Outlet /></PaginaFoutGrens></AppLayout>}>
            <Route path="/overview" element={<OverviewPage />} />
            <Route element={<RequireRecht recht="alerts.lezen" />}>
              <Route path="/alerts" element={<AlertsPage query={query} onQueryChange={onQueryChange} />} />
              <Route path="/alerts/:id" element={<AlertDetailPage />} />
            </Route>
            <Route path="/activity" element={<ActivityPage />} />
            <Route path="/assets" element={<AssetsPage />} />
            <Route element={<RequireRecht recht="tickets.lezen" />}>
              <Route path="/tickets" element={<TicketPage />} />
              <Route path="/cases" element={<CasesPage />} />
            </Route>
            <Route element={<RequireRecht beheerder />}>
              <Route path="/gebruikers" element={<GebruikersPage />} />
              <Route path="/usermanagement" element={<UserManagementPage />} />
              <Route path="/usermanagement/register" element={<UserRegistrationPage />} />
              <Route path="/usermanagement/:id/edit" element={<UserEditPage />} />
            </Route>
            {/* Onbekende URL binnen de app */}
            <Route path="*" element={<NietGevonden />} />
          </Route>
        </Route>
      </Route>
    </Routes>
  )
}

export default AppRoutes
