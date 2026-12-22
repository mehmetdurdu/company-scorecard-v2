import { useQuery } from '@tanstack/react-query';
import { useId, useState, type FormEvent } from 'react';
import { Link, useNavigate } from 'react-router';
import { ApiError } from '../auth/apiClient';
import { formatTry } from '../format/money';
import type { QuoteDetail } from '../quotes/api';
import { jobApi, type OpenJobFromQuoteInput } from './api';
import { useJobWrite } from './useJob';

type Props = { quote: QuoteDetail; onCancel: () => void };

/**
 * S-8 "İş aç" on a won quote: the title starts as the quote's and may change; the customer and the
 * contract amount (the last revision's) are shown, never sent — the server takes them from the quote.
 * On success the job opens in İş ve Gelir Planı.
 */
export function OpenJobForm({ quote, onCancel }: Props) {
  const id = useId();
  const navigate = useNavigate();
  const { data: today } = useQuery({
    queryKey: ['jobs', 'today'],
    queryFn: async () => (await jobApi.list('Active')).today,
  });
  const [title, setTitle] = useState(quote.title);
  const [startDate, setStartDate] = useState<string | null>(null);
  const [local, setLocal] = useState<Record<string, string>>({});
  const save = useJobWrite((input: OpenJobFromQuoteInput) => jobApi.openFromQuote(quote.id, input));
  const failure = save.error instanceof ApiError ? save.error : null;
  const converted = failure?.code === 'job/quote-converted' ? failure.fields.job?.[0] : undefined;
  const notWon = failure?.code === 'job/quote-not-won';
  const date = startDate ?? today ?? '';
  const fieldError = (field: string) => local[field] ?? failure?.fields[field]?.[0] ?? null;

  const submit = (event: FormEvent) => {
    event.preventDefault();
    const errors: Record<string, string> = {};
    if (title.trim() === '') errors.title = 'Başlık boş olamaz.';
    if (date === '') errors.startDate = 'Başlangıç tarihi zorunlu.';
    setLocal(errors);
    if (Object.keys(errors).length > 0) return;
    save.mutate(
      { title: title.trim(), startDate: date },
      { onSuccess: (job) => void navigate(`/isler/${job.address}`) },
    );
  };

  const titleError = fieldError('title');
  const dateError = fieldError('startDate');

  if (converted) {
    const address = `IS-${converted.slice(3)}`;
    return (
      <div className="notice notice-warn small" role="alert">
        <div>
          <b>Bu teklif zaten bir işe dönüştü.</b> Bu tekliften {converted} numaralı iş açılmış. İkinci iş
          açılmadı.
        </div>
        <Link to={`/isler/${address}`} className="btn-outline btn-link">
          {converted} işine git
        </Link>
      </div>
    );
  }

  return (
    <form className="sub-form" aria-labelledby={`${id}-heading`} onSubmit={submit} noValidate>
      <h3 id={`${id}-heading`} className="strong">
        {quote.number} teklifinden iş aç
      </h3>
      {notWon && (
        <div className="alert" role="alert">
          <b>Bu teklif kazanılmış değil.</b> Yalnız KAZANILDI teklifinden iş açılır.
        </div>
      )}
      {failure && !notWon && failure.status !== 400 && (
        <div className="alert" role="alert">
          {failure.message}
        </div>
      )}
      <div className="field">
        <label htmlFor={`${id}-title`}>Başlık</label>
        <input
          id={`${id}-title`}
          value={title}
          onChange={(e) => setTitle(e.target.value)}
          aria-invalid={titleError !== null}
          aria-describedby={titleError ? `${id}-title-error` : undefined}
        />
        {titleError && (
          <div id={`${id}-title-error`} className="field-error" role="alert">
            {titleError}
          </div>
        )}
      </div>
      <dl className="facts">
        <div>
          <dt>Müşteri</dt>
          <dd>{quote.customerTitle}</dd>
        </div>
        <div>
          <dt>Sözleşme tutarı (KDV hariç)</dt>
          <dd className="strong">{formatTry(quote.currentAmount)}</dd>
        </div>
      </dl>
      <p className="muted tiny">Son revizyonun ({quote.currentRevision}) tutarı; değiştirilemez.</p>
      <div className="field">
        <label htmlFor={`${id}-startDate`}>Başlangıç tarihi</label>
        <input
          id={`${id}-startDate`}
          type="date"
          value={date}
          onChange={(e) => setStartDate(e.target.value)}
          aria-invalid={dateError !== null}
          aria-describedby={`${id}-startDate-hint${dateError ? ` ${id}-startDate-error` : ''}`}
        />
        <div id={`${id}-startDate-hint`} className="muted tiny">
          Varsayılan bugün; geçmiş bir tarih olabilir.
        </div>
        {dateError && (
          <div id={`${id}-startDate-error`} className="field-error" role="alert">
            {dateError}
          </div>
        )}
      </div>
      <div className="actions-end">
        <button type="button" className="btn-outline" onClick={onCancel}>
          Vazgeç
        </button>
        <button type="submit" className="btn-primary btn-sm" disabled={save.isPending}>
          {save.isPending ? 'Kaydediliyor…' : 'İşi aç'}
        </button>
      </div>
    </form>
  );
}
