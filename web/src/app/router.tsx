import { Navigate, Outlet, createBrowserRouter, type RouteObject } from 'react-router';
import { useAuth } from '../auth/AuthProvider';
import { AppShell } from '../layout/AppShell';
import { LoginPage } from '../pages/LoginPage';
import { NoAccessPage } from '../pages/NoAccessPage';
import { PipelineFailure, PipelineLoading, PipelinePage } from '../pages/PipelinePage';
import { ScorecardPage } from '../pages/ScorecardPage';
import { canSeePipeline, useScorecard } from '../scorecard/useScorecard';

function RequireAuth() {
  const { status } = useAuth();
  if (status === 'checking') return null;
  return status === 'authenticated' ? <Outlet /> : <Navigate to="/giris" replace />;
}

/** Teklif Hattı is for Owner, Sales and Finance; the API refuses the others too (403). */
function RequirePipelineRole() {
  const { data, isPending, isFetching, refetch } = useScorecard();
  if (isPending) return <PipelineLoading />;
  if (!data) return <PipelineFailure retrying={isFetching} onRetry={() => void refetch()} />;
  return canSeePipeline(data.role) ? <Outlet /> : <NoAccessPage role={data.role} />;
}

export const routes: RouteObject[] = [
  { path: '/giris', element: <LoginPage /> },
  {
    element: <RequireAuth />,
    children: [
      {
        element: <AppShell />,
        children: [
          { index: true, element: <ScorecardPage /> },
          { element: <RequirePipelineRole />, children: [{ path: 'teklifler', element: <PipelinePage /> }] },
        ],
      },
    ],
  },
  { path: '*', element: <Navigate to="/" replace /> },
];

export const createRouter = () => createBrowserRouter(routes);
