import { useState } from 'react';
import { Link } from 'react-router';
import { ApiError } from '../auth/apiClient';
import { formatDate, formatTry } from '../format/money';
import { jobApi, type JobAction, type JobDetail } from './api';
import { CloseJobForm } from './CloseJobForm';
import { JobStatusBadge } from './JobTable';
import { useJob, useJobWrite } from './useJob';

/**
 * The selected job (S-1, S-7, S-9, S-10): its contract, its source quote, the revenue-plan note and
 * the actions the caller may take. `onPinned` hears of every successful write, so the page keeps this
 * job in the panel when the write takes it out of the filtered list.
 */
export function JobPanel({ jobId, onPinned }: { jobId: string; onPinned?: (jobId: string) => void }) {
  const { data: job, isPending, isError, refetch } = useJob(jobId);

  if (isPending) {
    return (
      <section className="panel" aria-busy="true">
        <span className="visually-hidden" role="status">
          İş yükleniyor…
        </span>
        <div className="skeleton skeleton-row" />
        <div className="skeleton skeleton-row" />
      </section>
    );
  }
  if (isError) {
    return (
      <section className="panel failure" role="alert">
        <div className="strong">İş yüklenemedi</div>
        <button type="button" className="btn-outline" onClick={() => void refetch()}>
          Tekrar dene
        </button>
      </section>
    );
  }
  return (
    <JobDetails
      key={`${job.id}-${job.version}`}
      job={job}
      onReload={() => void refetch()}
      onPinned={onPinned}
    />
  );
}

function JobDetails({
  job,
  onReload,
  onPinned,
}: {
  job: JobDetail;
  onReload: () => void;
  onPinned?: (jobId: string) => void;
}) {
  const [closing, setClosing] = useState<JobAction | null>(null);
  const transition = useJobWrite(
    (input: { action: JobAction; note?: string }) => jobApi.transition(job, input.action, input.note),
    (written) => onPinned?.(written.id),
  );
  const failure = transition.error instanceof ApiError ? transition.error : null;
  const conflict = failure?.code === 'job/conflict';
  const ruleBroken = failure && (failure.status === 422 || failure.status === 403) ? failure.message : null;
  const final = job.status !== 'Active';

  const showLatest = () => {
    transition.reset();
    setClosing(null);
    onReload();
  };

  return (
    <section className="panel quote-panel" aria-label={`${job.number} ayrıntısı`}>
      <div className="panel-head">
        <h2 className="strong">{job.title}</h2>
        <JobStatusBadge status={job.status} />
      </div>

      <dl className="facts">
        <div>
          <dt>Numara</dt>
          <dd>{job.number}</dd>
        </div>
        <div>
          <dt>Müşteri</dt>
          <dd>{job.customerTitle}</dd>
        </div>
        <div>
          <dt>Sözleşme tutarı</dt>
          <dd className="strong">{formatTry(job.contractAmount)}</dd>
        </div>
        <div>
          <dt>Başlangıç</dt>
          <dd>{formatDate(job.startDate)}</dd>
        </div>
        <div>
          <dt>Kaynak teklif</dt>
          <dd>
            {job.sourceQuoteId && job.sourceQuoteNumber ? (
              <Link to={`/teklifler?teklif=${job.sourceQuoteId}`}>{job.sourceQuoteNumber}</Link>
            ) : (
              'Teklifsiz'
            )}
          </dd>
        </div>
      </dl>

      {final && job.closedOn && (
        <p className="small">
          {job.status === 'Completed' ? 'Tamamlandı' : 'İptal'} {formatDate(job.closedOn)}
          {job.closedBy && <> · {job.closedBy}</>}
          {job.cancelNote && <>: "{job.cancelNote}"</>}
        </p>
      )}

      {!job.hasRevenuePlan && (
        <div className="notice notice-warn small">
          <b>Gelir planı kurulmadı.</b> Aylara dağılım ve tahsilat sonraki adımda bu işten kurulur; karneye
          henüz bir şey akmaz.
        </div>
      )}

      {conflict && (
        <div className="notice notice-warn conflict" role="alert">
          <div>
            <b>Bu iş siz bakarken değişti.</b> İşleminiz kaydedilmedi; güncel hali görüp yeniden deneyin.
          </div>
          <button type="button" className="btn-primary btn-sm" onClick={showLatest}>
            Güncel hali göster
          </button>
        </div>
      )}
      {ruleBroken && (
        <div className="alert" role="alert">
          {ruleBroken}
        </div>
      )}

      {closing && !conflict && (
        <CloseJobForm
          job={job}
          action={closing}
          saving={transition.isPending}
          error={failure?.status === 400 ? failure : null}
          onCancel={() => {
            transition.reset();
            setClosing(null);
          }}
          onSubmit={(note) => transition.mutate({ action: closing, note })}
        />
      )}

      {job.canEdit && !closing && !conflict && (
        <div className="actions" role="group" aria-label="İş eylemleri">
          <button type="button" className="btn-primary btn-sm" onClick={() => setClosing('Complete')}>
            Tamamlandı
          </button>
          <button type="button" className="btn-outline" onClick={() => setClosing('Cancel')}>
            İptal et
          </button>
        </div>
      )}

      {!job.canEdit && (
        <p className="muted small read-only">
          {final ? 'İş sonuçlanmış, değiştirilemez.' : 'İşleri yalnız Sahip açar ve kapatır.'}
        </p>
      )}
    </section>
  );
}
