import { Navigate, Outlet, createBrowserRouter, type RouteObject } from 'react-router';
import { useAuth } from '../auth/AuthProvider';
import { AppShell } from '../layout/AppShell';
import { LoginPage } from '../pages/LoginPage';
import { JobsFailure, JobsLoading, JobsPage } from '../pages/JobsPage';
import { NoAccessPage } from '../pages/NoAccessPage';
import { PipelineFailure, PipelineLoading, PipelinePage } from '../pages/PipelinePage';
import { ScorecardPage } from '../pages/ScorecardPage';
import { canSeeJobs, canSeePipeline, useScorecard } from '../scorecard/useScorecard';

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

/** İş ve Gelir Planı is for Owner, Sales and Finance; the API refuses the others too (403). */
function RequireJobsRole() {
  const { data, isPending, isFetching, refetch } = useScorecard();
  if (isPending) return <JobsLoading />;
  if (!data) return <JobsFailure retrying={isFetching} onRetry={() => void refetch()} />;
  return canSeeJobs(data.role) ? (
    <Outlet />
  ) : (
    <NoAccessPage role={data.role} who="İş ve Gelir Planı'nı Sahip, Satış ve Finans görür." />
  );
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
          {
            element: <RequireJobsRole />,
            children: [
              { path: 'isler', element: <JobsPage /> },
              { path: 'isler/:jobNumber', element: <JobsPage /> },
            ],
          },
        ],
      },
    ],
  },
  { path: '*', element: <Navigate to="/" replace /> },
];

export const createRouter = () => createBrowserRouter(routes);
