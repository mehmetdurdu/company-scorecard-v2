import type { KeyboardEvent } from 'react';
import { formatDate, formatTry } from '../format/money';
import { jobStatusLabels, type JobListItem, type JobStatus } from './api';

/** Status as text, never colour alone (Accessibility). */
export function JobStatusBadge({ status }: { status: JobStatus }) {
  return <span className={`badge badge-job-${status.toLowerCase()}`}>{jobStatusLabels[status]}</span>;
}

type Props = { items: JobListItem[]; selectedId: string | null; onSelect: (id: string) => void };

/** The job list (S-1): title with number and source quote ("teklifsiz" for a direct job), "plan yok" (spec 0004). */
export function JobTable({ items, selectedId, onSelect }: Props) {
  const onKey = (event: KeyboardEvent, id: string) => {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      onSelect(id);
    }
  };

  return (
    <section className="table-panel" aria-label="İşler">
      <table className="quotes">
        <thead>
          <tr>
            <th scope="col">İŞ</th>
            <th scope="col">MÜŞTERİ</th>
            <th scope="col" className="num">
              SÖZLEŞME
            </th>
            <th scope="col">DURUM</th>
            <th scope="col" className="num">
              BAŞLANGIÇ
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
              <th scope="row" data-label="İş">
                <div className="strong">{item.title}</div>
                <div className="muted tiny">
                  {item.number} · {item.sourceQuoteNumber ?? 'teklifsiz'}
                  {!item.hasRevenuePlan && (
                    <>
                      {' · '}
                      <span className="no-plan">plan yok</span>
                    </>
                  )}
                </div>
              </th>
              <td data-label="Müşteri">{item.customerTitle}</td>
              <td data-label="Sözleşme" className="num strong">
                {formatTry(item.contractAmount)}
              </td>
              <td data-label="Durum">
                <JobStatusBadge status={item.status} />
              </td>
              <td data-label="Başlangıç" className="num">
                {formatDate(item.startDate)}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </section>
  );
}
