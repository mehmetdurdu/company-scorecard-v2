import { Link } from 'react-router';
import { roleLabels, type Role } from '../scorecard/useScorecard';

/** S-11: a role without access reached the page by its address. Spec 0006, S-6 names its own title (M-1). */
export function NoAccessPage({
  role,
  who = 'Teklif Hattı satış, finans ve sahip rollerine açıktır.',
  title = 'Bu sayfayı görüntüleme yetkiniz yok',
}: {
  role: Role;
  who?: string;
  title?: string;
}) {
  return (
    <main className="page">
      <section className="panel empty-state" role="alert">
        <svg
          width="40"
          height="40"
          viewBox="0 0 24 24"
          fill="none"
          stroke="#94A3B8"
          strokeWidth="1.5"
          aria-hidden="true"
        >
          <rect x="4" y="11" width="16" height="10" rx="2" />
          <path d="M8 11V7a4 4 0 0 1 8 0v4" />
        </svg>
        <h1 className="empty-title">{title}</h1>
        <p className="muted small">
          Rolünüz: {roleLabels[role]}. {who}
        </p>
        <Link to="/" className="btn-outline btn-link">
          Karneye dön
        </Link>
      </section>
    </main>
  );
}
