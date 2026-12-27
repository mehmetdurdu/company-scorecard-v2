import { Fragment, useRef, useState, type FormEvent } from 'react';
import { ApiError } from '../auth/apiClient';
import { formatTry, formatTryInput, parseTryInput } from '../format/money';
import { monthNames } from '../format/period';
import type { Targets } from './api';
import { TargetHistory } from './TargetHistory';
import { useSaveTargets, useTargets } from './useTargets';

/** The fields as typed; `key` names the year and version they were started from. */
type Draft = { key: string; months: string[]; quarters: string[] };

const keyOf = (targets: Targets) => `${targets.year}:${targets.version}`;

const draftOf = (targets: Targets): Draft => ({
  key: keyOf(targets),
  months: targets.months.map((m) => (m.target === null ? '' : formatTryInput(m.target))),
  quarters: targets.quarters.map((q) => (q.manual === null ? '' : formatTryInput(q.manual))),
});

/**
 * Plan A-2: empty → null (no target); else the number it reads as, or the text as typed (the server names the error).
 * A leading minus is read too ("-0,01" → "-0.01"), so a negative amount gets the server's "küçük olamaz" error
 * (review 0006 round 1, L-1).
 */
const toWire = (text: string) => {
  const trimmed = text.trim();
  if (trimmed === '') return null;
  const negative = trimmed.startsWith('-');
  const read = parseTryInput(negative ? trimmed.slice(1) : trimmed);
  return read === null ? trimmed : `${negative ? '-' : ''}${read}`;
};

const money = (value: string | null) => (value === null ? '—' : formatTry(value));

/** Sum of the API's decimal amounts ("71666.66"), in kuruş so nothing is lost (VERIFY 0006 M-1). */
const sumAmounts = (amounts: string[]) => {
  const kurus = amounts.reduce((total, amount) => {
    const [whole = '0', fraction = ''] = amount.split('.');
    return total + BigInt(whole) * 100n + BigInt(fraction.padEnd(2, '0').slice(0, 2));
  }, 0n);
  return `${kurus / 100n}.${String(kurus % 100n).padStart(2, '0')}`;
};

export function TargetsLoading() {
  return (
    <main className="page" aria-busy="true">
      <span className="visually-hidden" role="status">
        Hedefler yükleniyor…
      </span>
      <div className="skeleton skeleton-title" />
      {[0, 1, 2, 3].map((i) => (
        <div key={i} className="skeleton skeleton-row" data-testid="skeleton-row" />
      ))}
    </main>
  );
}

export function TargetsFailure({ retrying, onRetry }: { retrying: boolean; onRetry: () => void }) {
  return (
    <main className="page">
      <section className="panel failure" role="alert">
        <h2 className="failure-title">Hedefler yüklenemedi</h2>
        <p className="muted">Bağlantınızı kontrol edip tekrar deneyin.</p>
        <button type="button" className="btn-primary" disabled={retrying} onClick={onRetry}>
          Tekrar dene
        </button>
      </section>
    </main>
  );
}

/**
 * Hedefler (spec 0006, S-1…S-5; Owner only — the router keeps the others out, S-6): a calendar year's 12 month targets
 * and the optional manual quarter targets, saved at once. Quarter, year and difference figures are the server's (AD-6).
 */
export function TargetsPage() {
  const [year, setYear] = useState<number | null>(null);
  const { data, isPending, isError, isFetching, refetch } = useTargets(year);
  const [draft, setDraft] = useState<Draft | null>(null);
  const [history, setHistory] = useState<{ period: string; label: string } | null>(null);
  const historyTrigger = useRef<HTMLButtonElement | null>(null);
  const save = useSaveTargets((saved) => {
    setYear(saved.year);
    setDraft(null);
  });

  if (isPending) return <TargetsLoading />;
  if (isError) return <TargetsFailure retrying={isFetching} onRetry={() => void refetch()} />;

  const current = draft?.key === keyOf(data) ? draft : draftOf(data);
  const failure = save.error instanceof ApiError ? save.error : null;
  const conflict = failure?.status === 409;
  const fieldError = (field: string) => (failure?.status === 400 ? failure.fields[field]?.[0] : undefined);
  const saving = save.isPending;

  const edit = (kind: 'months' | 'quarters', index: number, value: string) =>
    setDraft({ ...current, [kind]: current[kind].map((v, i) => (i === index ? value : v)) });

  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (saving) return;
    save.mutate({
      year: data.year,
      version: data.version,
      months: current.months.map(toWire),
      quarters: current.quarters.map(toWire),
    });
  };

  const discard = () => {
    save.reset();
    setDraft(null);
  };

  const showLatest = () => {
    save.reset();
    setDraft(null);
    void refetch();
  };

  const chooseYear = (chosen: number) => {
    save.reset();
    setDraft(null);
    setHistory(null);
    setYear(chosen);
  };

  const openHistory = (trigger: HTMLButtonElement, period: string, label: string) => {
    historyTrigger.current = trigger;
    setHistory({ period, label });
  };

  const closeHistory = () => {
    setHistory(null);
    historyTrigger.current?.focus();
  };

  const field = (kind: 'months' | 'quarters', index: number, label: string) => {
    const error = fieldError(`${kind}[${index}]`);
    const id = `target-${kind}-${index}`;
    return (
      <>
        <input
          id={id}
          className="target-input"
          inputMode="decimal"
          aria-label={label}
          aria-invalid={error !== undefined}
          aria-describedby={error ? `${id}-error` : undefined}
          placeholder={kind === 'quarters' ? 'aylar toplamı' : 'hedef yok'}
          value={current[kind][index]}
          disabled={saving}
          onChange={(e) => edit(kind, index, e.target.value)}
        />
        {error && (
          <div id={`${id}-error`} className="field-error">
            {error}
          </div>
        )}
      </>
    );
  };

  const quarterMonths = (q: number) => data.months.slice((q - 1) * 3, q * 3);
  // VERIFY 0006 M-1: the column header is hidden on narrow screens, so each amount names its column there.
  const lastYearLabel = <span className="cell-label">{data.year - 1} gerçekleşen </span>;

  const changedMark = (period: string, label: string) => (
    <button
      type="button"
      className="btn-outline target-changed"
      aria-label={`${label} değişti, tarihçeyi göster`}
      onClick={(e) => openHistory(e.currentTarget, period, label)}
    >
      değişti
    </button>
  );

  return (
    <main className="page page-wide">
      <div className="page-head">
        <div className="stack-4">
          <h1>Hedefler</h1>
          <p className="muted small">
            Metrik: tahsil edilen gelir · KDV hariç · çeyrek = elle hedef ya da ayların toplamı
          </p>
        </div>
        <div className="year-choice" role="group" aria-label="Yıl">
          {data.years.map((y) => (
            <button
              key={y}
              type="button"
              aria-pressed={y === data.year}
              disabled={saving}
              onClick={() => chooseYear(y)}
            >
              {y}
            </button>
          ))}
        </div>
      </div>

      {conflict && (
        <div className="notice notice-warn conflict" role="alert">
          <div>
            <b>Hedefler siz bakarken değişti.</b> Kaydınız işlenmedi; güncel hali görüp yeniden deneyin.
          </div>
          <button type="button" className="btn-primary btn-sm" onClick={showLatest}>
            Güncel hali göster
          </button>
        </div>
      )}
      {failure && failure.status !== 409 && failure.status !== 400 && (
        <div className="notice notice-warn" role="alert">
          {failure.message}
        </div>
      )}
      {failure?.status === 400 && (
        <div className="notice notice-warn" role="alert">
          Bazı hedefler geçersiz; alanların altındaki mesajlara bakın. Hiçbir hedef değişmedi.
        </div>
      )}

      <div className="targets-layout">
        <form className="panel targets" aria-label={`${data.year} hedefleri`} onSubmit={submit} noValidate>
          <table className="target-table">
            <thead>
              <tr>
                <th scope="col">AY</th>
                <th scope="col" className="num">
                  HEDEF (₺)
                </th>
                <th scope="col" className="num">
                  {data.year - 1} GERÇEKLEŞEN
                </th>
                <th scope="col">
                  <span className="visually-hidden">Not ve tarihçe</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {data.quarters.map((quarter) => {
                const q = quarter.quarter;
                const quarterLabel = `Q${q} ${data.year} elle çeyrek hedefi`;
                return (
                  <Fragment key={quarter.period}>
                    {quarterMonths(q).map((month) => {
                      const label = `${monthNames[month.month - 1]} ${data.year} hedefi`;
                      return (
                        <tr key={month.period} className={month.changed ? 'target-row-changed' : undefined}>
                          <th scope="row">{monthNames[month.month - 1]}</th>
                          <td className="num">{field('months', month.month - 1, label)}</td>
                          <td className="num muted">
                            {lastYearLabel}
                            {formatTry(month.lastYearActual)}
                          </td>
                          <td>{month.changed && changedMark(month.period, label)}</td>
                        </tr>
                      );
                    })}
                    <tr className="target-quarter">
                      <th scope="row">
                        Q{q} hedefi{quarter.manual !== null && <span className="muted"> · elle</span>}
                      </th>
                      <td className="num">
                        {field('quarters', q - 1, quarterLabel)}
                        <div className="target-effective">hedef {money(quarter.target)}</div>
                      </td>
                      <td className="num muted">
                        {lastYearLabel}
                        {formatTry(sumAmounts(quarterMonths(q).map((m) => m.lastYearActual)))}
                      </td>
                      <td>
                        {quarter.difference !== null ? (
                          <span className="target-warn">
                            Aylar toplamı {money(quarter.monthsTotal)} · fark {formatTry(quarter.difference)}
                          </span>
                        ) : (
                          <span className="muted small">
                            {quarter.manual !== null ? 'elle hedef' : 'aylar toplamı'}
                          </span>
                        )}
                        {quarter.changed && changedMark(quarter.period, quarterLabel)}
                      </td>
                    </tr>
                  </Fragment>
                );
              })}
              <tr className="target-year">
                <th scope="row">{data.year} hedefi</th>
                <td className="num strong">{money(data.yearTarget)}</td>
                <td className="num muted">
                  {lastYearLabel}
                  {formatTry(sumAmounts(data.months.map((m) => m.lastYearActual)))}
                </td>
                <td className="muted small">çeyreklerin toplamı</td>
              </tr>
            </tbody>
          </table>
          <div className="actions">
            <button type="submit" className="btn-primary" disabled={saving}>
              {saving ? 'Kaydediliyor…' : 'Hedefleri kaydet'}
            </button>
            <button type="button" className="btn-outline" disabled={saving} onClick={discard}>
              Vazgeç
            </button>
            <span className="muted small">
              Boş ay &quot;hedef yok&quot; demektir; ₺0 bir hedeftir. Elle çeyrek hedefini boşaltmak aylar
              toplamına döndürür.
            </span>
          </div>
        </form>
        {history && (
          <TargetHistory
            label={history.label}
            entries={data.history.filter((h) => h.period === history.period)}
            onClose={closeHistory}
          />
        )}
      </div>
    </main>
  );
}
