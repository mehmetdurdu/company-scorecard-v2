import { Link } from 'react-router';
import { formatTry, possessive } from '../format/money';
import { locative } from '../format/locative';
import {
  canSeeExpenses,
  canSeePipeline,
  canSeeTargets,
  useScorecard,
  type ExpenseShare,
  type HeroCard,
} from '../scorecard/useScorecard';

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

/** "Aralık" (title case) for the suffix: "Aralık'ta gider yok" (plan A-4). */
const monthTitle = (month: number) => {
  const name = monthName(month).toLocaleLowerCase('tr-TR');
  return name.charAt(0).toLocaleUpperCase('tr-TR') + name.slice(1);
};

const isZero = (amount: string) => /^-?0*(\.0*)?$/.test(amount.trim());

/**
 * S-9, S-10, S-11 (spec 0007, Requirement 8): this month's income − expense. A plus difference has "+" and no label, ₺0
 * no sign, a minus one "−", colour and "zarar" — never colour alone. Income and expense below; "Bu ay gider girilmemiş"
 * when the month has none. The accessible name stays the card's (plan A-3); the month is in the visible title.
 */
function IncomeExpenseCard({ card, label, month }: { card: HeroCard; label: string; month: number }) {
  const value = card.value ?? '0';
  const loss = value.trim().startsWith('-');
  const shown = isZero(value)
    ? formatTry('0')
    : loss
      ? `−${formatTry(value.trim().slice(1))}`
      : `+${formatTry(value)}`;
  return (
    <section className="card" aria-label={label}>
      <h2 className="eyebrow">
        {label} · {monthName(month)}
      </h2>
      <div className={`card-value filled${loss ? ' loss' : ''}`}>{shown}</div>
      {loss && <span className="loss-label">zarar</span>}
      <div className="muted small">
        gelir {formatTry(card.income ?? '0')} · gider {formatTry(card.expense ?? '0')}
      </div>
      {(card.count ?? 0) === 0 && <div className="muted small">Bu ay gider girilmemiş</div>}
    </section>
  );
}

/**
 * S-9, S-12 (spec 0007, Requirement 9): this month's expenses by category — amount, the floored share ("<%1" below one),
 * a bar that is decoration only; the total under it. "Giderler →" only for the roles that may open the screen.
 */
function ExpenseBreakdown({
  shares,
  month,
  total,
  linked,
}: {
  shares: ExpenseShare[];
  month: number;
  total: string;
  linked: boolean;
}) {
  return (
    <section className="panel" aria-label="Gider dağılımı">
      <div className="panel-head">
        <h2 className="eyebrow">GİDER DAĞILIMI — {monthName(month)}</h2>
        {linked && (
          <Link to="/giderler" className="card-action">
            Giderler →
          </Link>
        )}
      </div>
      {shares.length === 0 ? (
        <div className="muted small">{locative(monthTitle(month))} gider yok</div>
      ) : (
        <>
          <ul className="breakdown">
            {shares.map((share) => (
              <li key={share.category}>
                <span className="breakdown-name">{share.category}</span>
                <span className="bar breakdown-bar" aria-hidden="true">
                  <i style={{ width: `${share.belowOne ? 1 : share.percent}%` }} />
                </span>
                <span className="num">{formatTry(share.amount)}</span>
                <span className="num muted">{share.belowOne ? '<%1' : `%${share.percent}`}</span>
              </li>
            ))}
          </ul>
          <div className="breakdown-total">
            <span>Toplam</span>
            <span className="num">{formatTry(total)}</span>
          </div>
        </>
      )}
    </section>
  );
}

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

/** S-2: a card whose chain has no data yet. */
function EmptyCard({ label, text = 'Henüz veri yok' }: { label: string; text?: string }) {
  return (
    <section className="card" aria-label={label}>
      <h2 className="eyebrow">{label}</h2>
      <div className="card-value">—</div>
      <div className="muted small">{text}</div>
    </section>
  );
}

/**
 * S-7, S-8, S-9 (spec 0006, Requirement 7): the quarter's actual against its target — the percentage rounded down by the
 * server (G3), the bar full at 100 %; "Hedef girilmemiş" with the Owner's "Hedef gir" link; "hedef ₺0" without a bar.
 */
function TargetCard({
  card,
  label,
  quarter,
  owner,
}: {
  card: HeroCard;
  label: string;
  quarter: string;
  owner: boolean;
}) {
  const target = card.target ?? null;
  const percent = card.percent ?? null;
  return (
    <section className="card" aria-label={label}>
      <h2 className="eyebrow">{label}</h2>
      <div className="card-value filled">{formatTry(card.value ?? '0')}</div>
      {target === null ? (
        <>
          <div className="muted small">Hedef girilmemiş</div>
          {owner && (
            <Link to="/hedefler" className="card-action">
              Hedef gir →
            </Link>
          )}
        </>
      ) : percent === null ? (
        <div className="muted small">hedef {formatTry(target)}</div>
      ) : (
        <>
          <div className="muted small">
            hedef {formatTry(target)} · <b className={percent >= 100 ? 'achieved' : 'strong'}>%{percent}</b>
          </div>
          <div
            className="bar"
            role="progressbar"
            aria-label={`${quarter} hedefinin gerçekleşmesi`}
            aria-valuemin={0}
            aria-valuemax={100}
            aria-valuenow={Math.min(percent, 100)}
            aria-valuetext={`%${percent}`}
          >
            <i
              className={percent >= 100 ? 'bar-full' : undefined}
              style={{ width: `${Math.min(percent, 100)}%` }}
            />
          </div>
        </>
      )}
      {target !== null && card.monthsTotal != null && (
        <span className="target-warn">elle hedef · aylar toplamı {formatTry(card.monthsTotal)}</span>
      )}
    </section>
  );
}

/** S-7, S-10 (spec 0006, Requirement 8): the GECİKTİ total, its lines and jobs; "Geciken tahsilat yok" at ₺0. */
function OverdueCard({ card, label }: { card: HeroCard; label: string }) {
  const lines = card.count ?? 0;
  return (
    <section className="card" aria-label={label}>
      <h2 className="eyebrow">{label}</h2>
      <div className={`card-value filled${lines > 0 ? ' overdue' : ''}`}>{formatTry(card.value ?? '0')}</div>
      <div className="muted small">
        {lines > 0 ? `${lines} satır · ${card.subCount ?? 0} iş` : 'Geciken tahsilat yok'}
      </div>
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
        {data.heroCards.map((card) => {
          const label = heroLabel(card.key, data.quarter);
          if (card.key === 'month-income-minus-expense')
            return <IncomeExpenseCard key={card.key} card={card} label={label} month={data.month} />;
          if (card.value === null) return <EmptyCard key={card.key} label={label} />;
          if (card.key === 'open-pipeline')
            return (
              <PipelineCard key={card.key} card={card} label={label} linked={canSeePipeline(data.role)} />
            );
          if (card.key === 'target-vs-actual')
            return (
              <TargetCard
                key={card.key}
                card={card}
                label={label}
                quarter={data.quarter.split(' ').at(-1) ?? ''}
                owner={canSeeTargets(data.role)}
              />
            );
          if (card.key === 'overdue-collections')
            return <OverdueCard key={card.key} card={card} label={label} />;
          return <EmptyCard key={card.key} label={label} />;
        })}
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
            <div className="muted small">Grafik sonraki sürümde</div>
          </div>
        </section>
        <div className="side">
          <section className="panel" aria-label="Geciken tahsilatlar">
            <h2 className="eyebrow">GECİKEN TAHSİLATLAR</h2>
            <div className="muted small">Liste sonraki sürümde · toplam yukarıdaki kartta</div>
          </section>
          <ExpenseBreakdown
            shares={data.expenseBreakdown}
            month={data.month}
            total={data.heroCards.find((c) => c.key === 'month-income-minus-expense')?.expense ?? '0'}
            linked={canSeeExpenses(data.role)}
          />
        </div>
      </div>
    </main>
  );
}
