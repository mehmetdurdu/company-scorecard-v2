import { useState } from 'react';
import { Link } from 'react-router';
import { ApiError } from '../auth/apiClient';
import { formatDate, formatTry } from '../format/money';
import { jobApi, type JobAction, type JobDetail, type RevenuePlan } from './api';
import { CloseJobForm } from './CloseJobForm';
import { formatPeriod } from '../format/period';
import { RevenuePlanEditor } from './RevenuePlanEditor';
import { JobStatusBadge } from './JobTable';
import { useJob, useJobWrite } from './useJob';

/**
 * The selected job (S-1, S-7, S-9, S-10): its contract, its source quote, its revenue plan (spec 0004,
 * S-1, S-2, S-8) and the actions the caller may take. `onPinned` hears of every successful write, so the page keeps this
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
  const [planning, setPlanning] = useState(false);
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

      {job.revenuePlan && <PlanSection plan={job.revenuePlan} contractAmount={job.contractAmount} />}
      {!job.hasRevenuePlan && (
        <div className="notice notice-warn small">
          <b>Gelir planı kurulmadı.</b>{' '}
          {job.canEditPlan ? 'Sözleşme tutarını aylara dağıtın.' : 'Karneye henüz bir şey akmaz.'}
        </div>
      )}

      {planning ? (
        <RevenuePlanEditor
          job={job}
          onSaved={(written) => {
            setPlanning(false);
            onPinned?.(written.id);
          }}
          onCancel={() => setPlanning(false)}
          onShowLatest={() => {
            setPlanning(false);
            onReload();
          }}
        />
      ) : (
        job.canEditPlan &&
        !closing &&
        !conflict && (
          <div className="actions" role="group" aria-label="Gelir planı eylemleri">
            <button
              type="button"
              className={job.hasRevenuePlan ? 'btn-outline btn-accent' : 'btn-primary btn-sm'}
              onClick={() => {
                transition.reset();
                setPlanning(true);
              }}
            >
              {job.hasRevenuePlan ? 'Planı düzenle' : 'Gelir planı kur'}
            </button>
          </div>
        )
      )}
      {job.revenuePlan && !job.canEditPlan && (
        <p className="muted small">
          {final ? 'İş sonuçlanmış; gelir planı değiştirilemez.' : 'Gelir planını Sahip ve Finans düzenler.'}
        </p>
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

      {closing && !conflict && !planning && (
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

      {job.canEdit && !closing && !conflict && !planning && (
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

/** The day of an instant in the organization's time zone (Europe/Istanbul, the only one in v1). */
const organizationDay = new Intl.DateTimeFormat('tr-TR', {
  timeZone: 'Europe/Istanbul',
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
});

const templateText = (plan: RevenuePlan) =>
  plan.template === 'OneTime'
    ? 'tek seferlik'
    : plan.template === 'EqualInstallments'
      ? `${plan.installments ?? plan.lines.length} eşit taksit`
      : 'elle';

/** S-1: the plan's lines with BEKLİYOR / GECİKTİ, and its total — always the contract amount (BR-9). */
function PlanSection({ plan, contractAmount }: { plan: RevenuePlan; contractAmount: string }) {
  return (
    <section className="plan" aria-label="Gelir planı">
      <div className="plan-head">
        <h3 className="strong small">Gelir planı · {templateText(plan)}</h3>
        <span className="muted tiny">
          son değişiklik {organizationDay.format(new Date(plan.updatedAt))} · {plan.updatedBy}
        </span>
      </div>
      <table className="plan-table">
        <thead>
          <tr>
            <th scope="col">DÖNEM</th>
            <th scope="col" className="num">
              PLANLANAN
            </th>
            <th scope="col" className="num">
              DURUM
            </th>
          </tr>
        </thead>
        <tbody>
          {plan.lines.map((line, index) => (
            <tr key={`${line.period}-${index}`}>
              <td>{formatPeriod(line.period)}</td>
              <td className="num">{formatTry(line.amount)}</td>
              <td className="num">
                {line.overdue ? (
                  <span className="badge badge-overdue">GECİKTİ</span>
                ) : (
                  <span className="badge badge-pending">BEKLİYOR</span>
                )}
              </td>
            </tr>
          ))}
        </tbody>
        <tfoot>
          <tr>
            <th scope="row">Toplam</th>
            <td className="num strong">{formatTry(plan.total)}</td>
            <td className="num tiny plan-equal">
              {plan.total === contractAmount ? '= sözleşme tutarı' : ''}
            </td>
          </tr>
        </tfoot>
      </table>
    </section>
  );
}
