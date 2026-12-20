import { Navigate, Outlet, createBrowserRouter, type RouteObject } from 'react-router';
import { useAuth } from '../auth/AuthProvider';
import { AppShell } from '../layout/AppShell';
import { LoginPage } from '../pages/LoginPage';
import { ScorecardPage } from '../pages/ScorecardPage';

function RequireAuth() {
  const { status } = useAuth();
  if (status === 'checking') return null;
  return status === 'authenticated' ? <Outlet /> : <Navigate to="/giris" replace />;
}

export const routes: RouteObject[] = [
  { path: '/giris', element: <LoginPage /> },
  {
    element: <RequireAuth />,
    children: [{ element: <AppShell />, children: [{ index: true, element: <ScorecardPage /> }] }],
  },
  { path: '*', element: <Navigate to="/" replace /> },
];

export const createRouter = () => createBrowserRouter(routes);
