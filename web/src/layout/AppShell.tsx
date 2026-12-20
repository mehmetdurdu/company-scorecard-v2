import { NavLink, Outlet } from 'react-router';
import { useAuth } from '../auth/AuthProvider';
import { roleLabels, useScorecard } from '../scorecard/useScorecard';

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
      </nav>
      <div className="content">
        <header className="topbar">
          <div className="topbar-title">
            Karne{data && <> — {data.quarter}</>}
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
