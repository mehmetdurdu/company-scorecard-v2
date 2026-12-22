import { useState } from 'react';
import { Link } from 'react-router';
import { ApiError } from '../auth/apiClient';
import { formatDate, formatTry } from '../format/money';
import { OpenJobForm } from '../jobs/OpenJobForm';
import { isOpen, quoteApi, type LossReason, type QuoteAction, type QuoteDetail } from './api';
import { CloseQuoteForm } from './CloseQuoteForm';
import { ConflictBanner } from './ConflictBanner';
import { RevisionForm } from './RevisionForm';
import { StatusBadge } from './QuoteTable';
import { useAssignableUsers } from './usePipeline';
import { useQuote, useQuoteWrite } from './useQuote';

type Mode = 'view' | 'revise' | 'close' | 'open-job';

/**
 * The selected quote: revision chain and the actions the caller may take (S-1, S-7…S-10).
 * `onPinned` hears of every successful write, so the page keeps this quote in the panel even when
 * it was shown by default and the write takes it out of the list (0002 M-1).
 */
export function QuotePanel({ quoteId, onPinned }: { quoteId: string; onPinned?: (quoteId: string) => void }) {
  const { data: quote, isPending, isError, refetch } = useQuote(quoteId);

  if (isPending) {
    return (
      <section className="panel" aria-busy="true">
        <span className="visually-hidden" role="status">
          Teklif yükleniyor…
        </span>
        <div className="skeleton skeleton-row" />
        <div className="skeleton skeleton-row" />
      </section>
    );
  }
  if (isError) {
    return (
      <section className="panel failure" role="alert">
        <div className="strong">Teklif yüklenemedi</div>
        <button type="button" className="btn-outline" onClick={() => void refetch()}>
          Tekrar dene
        </button>
      </section>
    );
  }
  return (
    <QuoteDetails
      key={`${quote.id}-${quote.version}`}
      quote={quote}
      onReload={() => void refetch()}
      onPinned={onPinned}
    />
  );
}

function QuoteDetails({
  quote,
  onReload,
  onPinned,
}: {
  quote: QuoteDetail;
  onReload: () => void;
  onPinned?: (quoteId: string) => void;
}) {
  const [mode, setMode] = useState<Mode>('view');
  const pin = (written: QuoteDetail) => onPinned?.(written.id);
  const revise = useQuoteWrite(
    (input: { amount: string; scopeNote: string }) => quoteApi.revise(quote, input.amount, input.scopeNote),
    pin,
  );
  const transition = useQuoteWrite(
    (input: { action: QuoteAction; lossReason?: LossReason }) =>
      quoteApi.transition(quote, input.action, input.lossReason),
    pin,
  );
  const reassign = useQuoteWrite((ownerUserId: string) => quoteApi.reassign(quote, ownerUserId), pin);
  const failure = [revise.error, transition.error, reassign.error].find((e) => e instanceof ApiError) as
    ApiError | undefined;
  const conflict = failure?.code === 'quote/conflict';
  const ruleBroken = failure && (failure.status === 422 || failure.status === 403) ? failure.message : null;
  const busy = revise.isPending || transition.isPending || reassign.isPending;
  const editable = quote.canEdit && isOpen(quote.status);
  const formError = (e: unknown) => (e instanceof ApiError && e.status === 400 ? e : null);

  const showLatest = () => {
    revise.reset();
    transition.reset();
    reassign.reset();
    setMode('view');
    onReload();
  };

  return (
    <section className="panel quote-panel" aria-label={`${quote.number} ayrıntısı`}>
      <div className="stack-6">
        <div className="panel-head">
          <h2 className="strong">{quote.title}</h2>
          <StatusBadge status={quote.status} lossReason={quote.lossReason} hasJob={quote.job !== null} />
        </div>
        <div className="muted small">
          {quote.number} · {quote.customerTitle} · Sorumlu: {quote.ownerName}
        </div>
        <div className="muted small">
          Geçerlilik: {formatDate(quote.validUntil)}
          {quote.expired && isOpen(quote.status) && <span className="expired"> · süresi geçti</span>}
        </div>
      </div>

      {conflict && <ConflictBanner onShowLatest={showLatest} />}
      {ruleBroken && (
        <div className="alert" role="alert">
          {ruleBroken}
        </div>
      )}
      {quote.status === 'Won' && quote.job && (
        <div className="notice notice-ok small">
          <b>İş açıldı:</b> <Link to={`/isler/${quote.job.address}`}>{quote.job.number}</Link> ·{' '}
          {formatTry(quote.currentAmount)}
        </div>
      )}
      {quote.status === 'Won' && !quote.job && mode !== 'open-job' && (
        <div className="notice notice-ok small awaiting-job">
          <div>
            <b>İş açılışı bekliyor.</b> Sözleşme tutarı son sürümün tutarı: {formatTry(quote.currentAmount)} (
            {quote.currentRevision}).
          </div>
          {quote.canOpenJob && (
            <button type="button" className="btn-primary btn-sm" onClick={() => setMode('open-job')}>
              İş aç
            </button>
          )}
        </div>
      )}
      {mode === 'open-job' && <OpenJobForm quote={quote} onCancel={() => setMode('view')} />}

      <h3 className="eyebrow">{quote.number} — REVİZYON GEÇMİŞİ</h3>
      <ol className="revisions">
        {quote.revisions.map((r) => (
          <li key={r.label}>
            <span className="rev-label">{r.label}</span>
            <div>
              <div className="small">
                <b>{formatTry(r.amount)}</b>
                {r.scopeNote && <> · {r.scopeNote}</>}
              </div>
              <div className="muted tiny">
                {formatDate(r.createdOn)} ·{' '}
                {r.label === quote.currentRevision ? 'geçerli sürüm' : r.createdBy}
              </div>
            </div>
          </li>
        ))}
      </ol>

      {mode === 'revise' && (
        <RevisionForm
          quote={quote}
          saving={revise.isPending}
          error={formError(revise.error)}
          onCancel={() => setMode('view')}
          onSubmit={(amount, scopeNote) => revise.mutate({ amount, scopeNote })}
        />
      )}
      {mode === 'close' && (
        <CloseQuoteForm
          quote={quote}
          saving={transition.isPending}
          error={formError(transition.error)}
          onCancel={() => setMode('view')}
          onSubmit={(action, lossReason) => transition.mutate({ action, lossReason })}
        />
      )}

      {editable && mode === 'view' && !conflict && (
        <div className="actions" role="group" aria-label="Teklif eylemleri">
          {(quote.status === 'Draft' || quote.status === 'InRevision') && (
            <button type="button" className="btn-primary btn-sm" onClick={() => setMode('revise')}>
              Revizyon ekle
            </button>
          )}
          {(quote.status === 'Draft' || quote.status === 'InRevision') && (
            <button
              type="button"
              className="btn-outline"
              disabled={busy}
              onClick={() => transition.mutate({ action: 'Send' })}
            >
              Gönder
            </button>
          )}
          {quote.status === 'Sent' && (
            <button
              type="button"
              className="btn-outline"
              disabled={busy}
              onClick={() => transition.mutate({ action: 'StartRevision' })}
            >
              Revizyona al
            </button>
          )}
          <button type="button" className="btn-outline" onClick={() => setMode('close')}>
            Sonuçlandır
          </button>
        </div>
      )}

      {quote.canReassign && mode === 'view' && !conflict && (
        <ReassignControl quote={quote} saving={reassign.isPending} onSubmit={(id) => reassign.mutate(id)} />
      )}

      {!editable && (
        <p className="muted small read-only">
          {isOpen(quote.status)
            ? 'Bu teklifi yalnız sorumlusu ve sahip değiştirebilir.'
            : 'Teklif sonuçlanmış, değiştirilemez.'}
        </p>
      )}
    </section>
  );
}

function ReassignControl({
  quote,
  saving,
  onSubmit,
}: {
  quote: QuoteDetail;
  saving: boolean;
  onSubmit: (ownerUserId: string) => void;
}) {
  const { data: users = [] } = useAssignableUsers();
  const [owner, setOwner] = useState(quote.ownerUserId);
  return (
    <div className="reassign">
      <label className="filter">
        Sorumlu:{' '}
        <select value={owner} onChange={(e) => setOwner(e.target.value)}>
          {users.map((u) => (
            <option key={u.id} value={u.id}>
              {u.displayName}
            </option>
          ))}
        </select>
      </label>
      <button
        type="button"
        className="btn-outline"
        disabled={saving || owner === quote.ownerUserId}
        onClick={() => onSubmit(owner)}
      >
        Sorumluyu değiştir
      </button>
    </div>
  );
}
