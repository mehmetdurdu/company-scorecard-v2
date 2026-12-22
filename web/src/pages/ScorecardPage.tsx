import { Link } from 'react-router';
import { formatTry, possessive } from '../format/money';
import { canSeePipeline, useScorecard, type HeroCard } from '../scorecard/useScorecard';

// Period labels come from the API (organization time zone), never from the browser clock.
const heroLabel = (key: string, quarter: string) =>
  ({
    'target-vs-actual': `${quarter.split(' ').at(-1) ?? ''} HEDEFİ → GERÇEKLEŞEN`,
    'open-pipeline': 'AÇIK TEKLİF HATTI',
    'month-income-minus-expense': 'BU AY GELİR − GİDER',
    'overdue-collections': 'GECİKEN TAHSİLAT',
  })[key] ?? key;

const monthName = (month: number) =>
  new Date(Date.UTC(2000, month - 1, 15))
    .toLocaleDateString('tr-TR', { month: 'long', timeZone: 'UTC' })
    .toLocaleUpperCase('tr-TR');

/** S-12: the open pipeline card, a way into Teklif Hattı for the roles that may open it. */
function PipelineCard({ card, label, linked }: { card: HeroCard; label: string; linked: boolean }) {
  const body = (
    <>
      <h2 className="eyebrow">{label}</h2>
      <div className="card-value filled">{formatTry(card.value ?? '0')}</div>
      <div className="card-sub">
        {card.count ?? 0} teklif · {possessive(card.subCount ?? 0)} revizyonda
      </div>
    </>
  );
  return linked ? (
    <Link to="/teklifler" className="card card-link" aria-label={label}>
      {body}
    </Link>
  ) : (
    <section className="card" aria-label={label}>
      {body}
    </section>
  );
}

export function ScorecardPage() {
  const { data, isPending, isError, refetch, isFetching } = useScorecard();

  if (isPending) {
    return (
      <main className="page" aria-busy="true">
        <span className="visually-hidden" role="status">
          Karne yükleniyor…
        </span>
        <div className="skeleton skeleton-title" />
        <div className="cards">
          {[0, 1, 2, 3].map((i) => (
            <div key={i} className="card skeleton-card" data-testid="skeleton-card" />
          ))}
        </div>
        <div className="skeleton skeleton-chart" />
      </main>
    );
  }

  if (isError) {
    return (
      <main className="page">
        <section className="panel failure" role="alert">
          <h2 className="failure-title">Karne yüklenemedi</h2>
          <p className="muted">Bir sorun oluştu. Biraz sonra tekrar deneyin.</p>
          <button type="button" className="btn-primary" disabled={isFetching} onClick={() => void refetch()}>
            Tekrar dene
          </button>
        </section>
      </main>
    );
  }

  return (
    <main className="page">
      <div className="stack-4">
        <h1>Çeyreğin durumu</h1>
        <p className="muted small">Tüm tutarlar KDV hariç</p>
      </div>
      <div className="cards">
        {data.heroCards.map((card) =>
          card.key === 'open-pipeline' && card.value !== null ? (
            <PipelineCard
              key={card.key}
              card={card}
              label={heroLabel(card.key, data.quarter)}
              linked={canSeePipeline(data.role)}
            />
          ) : (
            <section key={card.key} className="card" aria-label={heroLabel(card.key, data.quarter)}>
              <h2 className="eyebrow">{heroLabel(card.key, data.quarter)}</h2>
              <div className="card-value">—</div>
              <div className="muted small">Henüz veri yok</div>
            </section>
          ),
        )}
      </div>
      <div className="row">
        <section className="panel panel-chart" aria-label="Aylık hedef vs gerçekleşme">
          <h2 className="eyebrow">AYLIK HEDEF VS GERÇEKLEŞME — SON 6 AY</h2>
          <div className="empty-chart">
            <svg
              width="40"
              height="40"
              viewBox="0 0 24 24"
              fill="none"
              stroke="#94A3B8"
              strokeWidth="1.5"
              aria-hidden="true"
            >
              <path d="M4 20V10M10 20V4M16 20v-7M22 20H2" />
            </svg>
            <div className="empty-title">Henüz gösterilecek veri yok</div>
            <div className="muted small">Hedefler ve tahsilatlar oluştukça grafik burada görünecek.</div>
          </div>
        </section>
        <div className="side">
          <section className="panel" aria-label="Geciken tahsilatlar">
            <h2 className="eyebrow">GECİKEN TAHSİLATLAR</h2>
            <div className="muted small">Henüz veri yok</div>
          </section>
          <section className="panel" aria-label="Gider dağılımı">
            <h2 className="eyebrow">GİDER DAĞILIMI — {monthName(data.month)}</h2>
            <div className="muted small">Henüz veri yok</div>
          </section>
        </div>
      </div>
    </main>
  );
}
