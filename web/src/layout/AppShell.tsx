import { NavLink, Outlet, useLocation } from 'react-router';
import { useAuth } from '../auth/AuthProvider';
import {
  canSeeExpenses,
  canSeeJobs,
  canSeePipeline,
  canSeeTargets,
  roleLabels,
  useScorecard,
} from '../scorecard/useScorecard';

const initials = (name: string) =>
  name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part.charAt(0).toLocaleUpperCase('tr-TR'))
    .join('');

export function AppShell() {
  const { signOut } = useAuth();
  const { data } = useScorecard();
  const path = useLocation().pathname;
  const onPipeline = path.startsWith('/teklifler');
  const onJobs = path.startsWith('/isler');
  const onExpenses = path.startsWith('/giderler');
  const onTargets = path.startsWith('/hedefler');

  return (
    <div className="shell">
      <nav className="sidebar" aria-label="Ana menü">
        <div className="brand">
          ŞİRKET <span>KARNESİ</span>
        </div>
        <NavLink to="/" end className="nav-item">
          <svg
            width="16"
            height="16"
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            strokeWidth="2"
            aria-hidden="true"
          >
            <rect x="3" y="3" width="18" height="18" rx="2" />
            <path d="M3 9h18M9 21V9" />
          </svg>
          Karne
        </NavLink>
        {data && canSeePipeline(data.role) && (
          <NavLink to="/teklifler" className="nav-item">
            <svg
              width="16"
              height="16"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              strokeWidth="2"
              aria-hidden="true"
            >
              <path d="M14 3H6a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V9z" />
              <path d="M14 3v6h6M9 14h6M9 18h4" />
            </svg>
            Teklif Hattı
          </NavLink>
        )}
        {data && canSeeJobs(data.role) && (
          <NavLink to="/isler" className="nav-item">
            <svg
              width="16"
              height="16"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              strokeWidth="2"
              aria-hidden="true"
            >
              <rect x="3" y="7" width="18" height="13" rx="2" />
              <path d="M8 7V5a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2M3 13h18" />
            </svg>
            İş ve Gelir Planı
          </NavLink>
        )}
        {data && canSeeExpenses(data.role) && (
          <NavLink to="/giderler" className="nav-item">
            <svg
              width="16"
              height="16"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              strokeWidth="2"
              aria-hidden="true"
            >
              <rect x="4" y="3" width="16" height="18" rx="2" />
              <path d="M8 8h8M8 12h8M8 16h5" />
            </svg>
            Giderler
          </NavLink>
        )}
        {data && canSeeTargets(data.role) && (
          <NavLink to="/hedefler" className="nav-item">
            <svg
              width="16"
              height="16"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              strokeWidth="2"
              aria-hidden="true"
            >
              <circle cx="12" cy="12" r="9" />
              <circle cx="12" cy="12" r="5" />
              <circle cx="12" cy="12" r="1" />
            </svg>
            Hedefler
          </NavLink>
        )}
      </nav>
      <div className="content">
        <header className="topbar">
          <div className="topbar-title">
            {onPipeline ? (
              'Teklif Hattı'
            ) : onJobs ? (
              'İş ve Gelir Planı'
            ) : onExpenses ? (
              'Giderler'
            ) : onTargets ? (
              'Hedefler'
            ) : (
              <>Karne{data && <> — {data.quarter}</>}</>
            )}
            {data && <span className="muted"> · {data.organizationName}</span>}
          </div>
          <div className="topbar-user">
            {data && (
              <>
                <div className="user-text">
                  <div className="user-name">{data.userDisplayName}</div>
                  <div className="user-role">{roleLabels[data.role]}</div>
                </div>
                <div className="avatar" aria-hidden="true">
                  {initials(data.userDisplayName)}
                </div>
              </>
            )}
            <button type="button" className="btn-outline" onClick={() => void signOut()}>
              Çıkış
            </button>
          </div>
        </header>
        <Outlet />
      </div>
    </div>
  );
}
