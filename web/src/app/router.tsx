import { Navigate, Outlet, createBrowserRouter, type RouteObject } from 'react-router';
import { useAuth } from '../auth/AuthProvider';
import { ExpensesFailure, ExpensesLoading, ExpensesPage } from '../expenses/ExpensesPage';
import { AppShell } from '../layout/AppShell';
import { LoginPage } from '../pages/LoginPage';
import { JobsFailure, JobsLoading, JobsPage } from '../pages/JobsPage';
import { NoAccessPage } from '../pages/NoAccessPage';
import { PipelineFailure, PipelineLoading, PipelinePage } from '../pages/PipelinePage';
import { ScorecardPage } from '../pages/ScorecardPage';
import {
  canSeeExpenses,
  canSeeJobs,
  canSeePipeline,
  canSeeTargets,
  useScorecard,
} from '../scorecard/useScorecard';
import { TargetsFailure, TargetsLoading, TargetsPage } from '../targets/TargetsPage';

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

/** Hedefler is the Owner's only (spec 0006, S-6); the API refuses the others too (403). */
function RequireTargetsRole() {
  const { data, isPending, isFetching, refetch } = useScorecard();
  if (isPending) return <TargetsLoading />;
  if (!data) return <TargetsFailure retrying={isFetching} onRetry={() => void refetch()} />;
  return canSeeTargets(data.role) ? (
    <Outlet />
  ) : (
    <NoAccessPage role={data.role} title="Bu sayfaya erişiminiz yok" who="Hedefler'i yalnız Sahip görür." />
  );
}

/** Giderler is for Owner and Finance (spec 0007, S-8); the API refuses the others too (403). */
function RequireExpensesRole() {
  const { data, isPending, isFetching, refetch } = useScorecard();
  if (isPending) return <ExpensesLoading />;
  if (!data) return <ExpensesFailure retrying={isFetching} onRetry={() => void refetch()} />;
  return canSeeExpenses(data.role) ? (
    <Outlet />
  ) : (
    <NoAccessPage
      role={data.role}
      title="Bu sayfaya erişiminiz yok"
      who="Giderler'i Sahip ve Finans görür."
    />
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
          { element: <RequireExpensesRole />, children: [{ path: 'giderler', element: <ExpensesPage /> }] },
          { element: <RequireTargetsRole />, children: [{ path: 'hedefler', element: <TargetsPage /> }] },
        ],
      },
    ],
  },
  { path: '*', element: <Navigate to="/" replace /> },
];

export const createRouter = () => createBrowserRouter(routes);
