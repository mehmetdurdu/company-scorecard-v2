import type { KeyboardEvent } from 'react';
import { formatTry } from '../format/money';
import { lossReasonLabels, statusLabels, type LossReason, type PipelineItem, type QuoteStatus } from './api';

/**
 * Status as text, never colour alone (Accessibility); final states carry their note. A won quote
 * "awaits its job" only until one is opened from it (spec 0003, Req. 11; verify round 1, L-1).
 */
export function StatusBadge({
  status,
  lossReason,
  hasJob = false,
}: {
  status: QuoteStatus;
  lossReason?: LossReason | null;
  hasJob?: boolean;
}) {
  const note =
    status === 'Won'
      ? hasJob
        ? ''
        : ' · iş bekliyor'
      : status === 'Lost' && lossReason
        ? ` · ${lossReasonLabels[lossReason].toLocaleLowerCase('tr-TR')}`
        : '';
  return (
    <span className={`badge badge-${status.toLowerCase()}`}>
      {statusLabels[status]}
      {note}
    </span>
  );
}

type Props = { items: PipelineItem[]; selectedId: string | null; onSelect: (id: string) => void };

export function QuoteTable({ items, selectedId, onSelect }: Props) {
  const onKey = (event: KeyboardEvent, id: string) => {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      onSelect(id);
    }
  };

  return (
    <section className="table-panel" aria-label="Teklifler">
      <table className="quotes">
        <thead>
          <tr>
            <th scope="col">TEKLİF</th>
            <th scope="col">MÜŞTERİ</th>
            <th scope="col" className="num">
              TUTAR
            </th>
            <th scope="col">DURUM</th>
            <th scope="col" className="num">
              YAŞ
            </th>
          </tr>
        </thead>
        <tbody>
          {items.map((item) => (
            <tr
              key={item.id}
              tabIndex={0}
              aria-selected={item.id === selectedId}
              className={item.id === selectedId ? 'selected' : undefined}
              onClick={() => onSelect(item.id)}
              onKeyDown={(event) => onKey(event, item.id)}
            >
              <th scope="row" data-label="Teklif">
                <div className="strong">{item.title}</div>
                <div className="muted tiny">
                  {item.number} · {item.currentRevision}
                  {item.expired && <span className="expired"> · süresi geçti</span>}
                </div>
              </th>
              <td data-label="Müşteri">{item.customerTitle}</td>
              <td data-label="Tutar" className="num strong">
                {formatTry(item.currentAmount)}
              </td>
              <td data-label="Durum">
                <StatusBadge status={item.status} lossReason={item.lossReason} hasJob={item.hasJob} />
              </td>
              <td data-label="Yaş" className="num">
                {item.ageDays === null ? '—' : `${item.ageDays} g`}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </section>
  );
}
