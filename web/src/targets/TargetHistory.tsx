import { useEffect, useRef } from 'react';
import { formatTry } from '../format/money';
import type { TargetHistoryEntry } from './api';

/** An instant in the organization's time zone (Europe/Istanbul, the only one in v1): "20.12.2026 14:05". */
const organizationTime = new Intl.DateTimeFormat('tr-TR', {
  timeZone: 'Europe/Istanbul',
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
});

const amount = (value: string | null) => (value === null ? '—' : formatTry(value));

/**
 * S-4: a period's target history, newest first (spec 0006, Requirement 5): old → new ("—" = no target), when, who and
 * the "geçmiş dönem düzeltmesi" label. "Kapat" or Escape closes it; the page returns the focus to the mark.
 */
export function TargetHistory({
  label,
  entries,
  onClose,
}: {
  label: string;
  entries: TargetHistoryEntry[];
  onClose: () => void;
}) {
  const close = useRef<HTMLButtonElement>(null);
  useEffect(() => close.current?.focus(), []);

  return (
    <section
      className="panel target-history"
      role="dialog"
      aria-label={`${label} tarihçesi`}
      onKeyDown={(e) => {
        if (e.key === 'Escape') onClose();
      }}
    >
      <div className="panel-head">
        <h2 className="form-title">{label}</h2>
        <button ref={close} type="button" className="btn-outline btn-sm" onClick={onClose}>
          Kapat
        </button>
      </div>
      <ol className="history-list">
        {entries.map((entry, i) => (
          <li key={entry.id} className={entry.pastPeriodCorrection ? 'history-correction' : undefined}>
            <b>
              {amount(entry.old)} → {amount(entry.new)}
            </b>{' '}
            {entry.pastPeriodCorrection && (
              <span className="badge badge-correction">GEÇMİŞ DÖNEM DÜZELTMESİ</span>
            )}
            {i === entries.length - 1 && entry.old === null && <span className="muted">(ilk giriş)</span>}
            <div className="muted small">
              {organizationTime.format(new Date(entry.at)).replace(',', '')} · {entry.actor}
            </div>
          </li>
        ))}
      </ol>
      <p className="muted small">
        Kayıtlar değiştirilemez, silinemez. Biten bir ayın ya da çeyreğin hedefini değiştirmek &quot;geçmiş
        dönem düzeltmesi&quot; olarak işaretlenir.
      </p>
    </section>
  );
}
