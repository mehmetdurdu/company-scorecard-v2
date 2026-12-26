import { useEffect, useRef, useState, type RefObject } from 'react';
import { Link } from 'react-router';
import { ApiError } from '../auth/apiClient';
import { formatDate, formatTry } from '../format/money';
import { jobApi, type JobAction, type JobDetail, type RevenueLine, type RevenuePlan } from './api';
import { CloseJobForm } from './CloseJobForm';
import { CollectDialog } from './CollectDialog';
import { UndoCollectionConfirm } from './UndoCollectionConfirm';
import { formatPeriod } from '../format/period';
import { RevenuePlanEditor } from './RevenuePlanEditor';
import { JobStatusBadge } from './JobTable';
import { useJob, useJobWrite } from './useJob';

/**
 * The selected job (S-1, S-7, S-9, S-10): its contract, its source quote, its revenue plan (spec 0004,
 * S-1, S-2, S-8), its collections (spec 0005) and the actions the caller may take. `onPinned` hears of every successful
 * write, so the page keeps this job in the panel when the write takes it out of the filtered list.
 */
export function JobPanel({ jobId, onPinned }: { jobId: string; onPinned?: (jobId: string) => void }) {
  const { data: job, isPending, isError, refetch } = useJob(jobId);
  // A write remounts the details (a new version): the line whose button takes the focus back, and what is announced,
  // live here (spec 0005, Accessibility).
  const focusLineRef = useRef<string | null>(null);
  const [announcement, setAnnouncement] = useState('');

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
    <>
      <JobDetails
        key={`${job.id}-${job.version}`}
        job={job}
        onReload={() => void refetch()}
        onPinned={onPinned}
        focusLineRef={focusLineRef}
        onCollected={(written, message) => {
          setAnnouncement(`${message} ${totalsText(written.revenuePlan)}`.trim());
          onPinned?.(written.id);
        }}
      />
      <div className="visually-hidden" aria-live="polite">
        {announcement}
      </div>
    </>
  );
}

const totalsText = (plan: RevenuePlan | null) =>
  plan
    ? `Tahsil edilen ${formatTry(plan.collected)}, geciken ${formatTry(plan.overdue)}, kalan ${formatTry(plan.remaining)}.`
    : '';

function JobDetails({
  job,
  onReload,
  onPinned,
  focusLineRef,
  onCollected,
}: {
  job: JobDetail;
  onReload: () => void;
  onPinned?: (jobId: string) => void;
  focusLineRef: RefObject<string | null>;
  onCollected: (job: JobDetail, message: string) => void;
}) {
  const [closing, setClosing] = useState<JobAction | null>(null);
  const [planning, setPlanning] = useState(false);
  const [collecting, setCollecting] = useState<RevenueLine | null>(null);
  const [undoing, setUndoing] = useState<RevenueLine | null>(null);
  const planRef = useRef<HTMLElement>(null);
  const lineButton = (lineId: string) =>
    planRef.current?.querySelector<HTMLButtonElement>(`button[data-line="${lineId}"]`) ?? null;

  // After a collection or an undo the focus goes back to that line's button (now "Geri al" / "Tahsil et").
  useEffect(() => {
    const target = focusLineRef.current;
    focusLineRef.current = null;
    if (target) lineButton(target)?.focus();
    // Once, on the mount that shows the written version.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const closeLineForm = (line: RevenueLine) => {
    lineButton(line.id)?.focus();
    setCollecting(null);
    setUndoing(null);
  };
  const lineWritten = (line: RevenueLine, message: string, written: JobDetail) => {
    focusLineRef.current = line.id;
    onCollected(written, message);
  };
  const lineForm = collecting ?? undoing;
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

      {job.revenuePlan && (
        <PlanSection
          ref={planRef}
          job={job}
          plan={job.revenuePlan}
          buttons={job.canCollect && !planning && !closing}
          active={lineForm?.id ?? null}
          onCollect={(line) => {
            setUndoing(null);
            setCollecting(line);
          }}
          onUndo={(line) => {
            setCollecting(null);
            setUndoing(line);
          }}
        />
      )}
      {collecting && (
        <CollectDialog
          key={collecting.id}
          job={job}
          line={collecting}
          onSaved={(written) => lineWritten(collecting, 'Tahsilat kaydedildi.', written)}
          onCancel={() => closeLineForm(collecting)}
          onShowLatest={() => {
            setCollecting(null);
            onReload();
          }}
        />
      )}
      {undoing && (
        <UndoCollectionConfirm
          key={undoing.id}
          job={job}
          line={undoing}
          onDone={(written) => lineWritten(undoing, 'Tahsilat geri alındı.', written)}
          onCancel={() => closeLineForm(undoing)}
          onShowLatest={() => {
            setUndoing(null);
            onReload();
          }}
        />
      )}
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
        !conflict &&
        !lineForm && (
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
          {final
            ? 'İş sonuçlanmış; gelir planı değiştirilemez.'
            : job.revenuePlan.remaining === '0.00'
              ? 'Planın tamamı tahsil edildi.'
              : 'Gelir planını Sahip ve Finans düzenler.'}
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

      {job.canEdit && !closing && !conflict && !planning && !lineForm && (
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

/**
 * S-1: the plan's lines with BEKLİYOR / GECİKTİ / TAHSİL EDİLDİ and the collection date, the total — always the
 * contract amount (BR-9) — and spec 0005's three sums under it, all the server's (AD-6). The row buttons are the
 * Owner's and Finance's (S-8: read-only otherwise).
 */
function PlanSection({
  ref,
  job,
  plan,
  buttons,
  active,
  onCollect,
  onUndo,
}: {
  ref: RefObject<HTMLElement | null>;
  job: JobDetail;
  plan: RevenuePlan;
  buttons: boolean;
  active: string | null;
  onCollect: (line: RevenueLine) => void;
  onUndo: (line: RevenueLine) => void;
}) {
  return (
    <section ref={ref} className="plan" aria-label="Gelir planı">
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
            <th scope="col">DURUM</th>
            <th scope="col">TAHSİLAT TARİHİ</th>
            {buttons && (
              <th scope="col">
                <span className="visually-hidden">İşlem</span>
              </th>
            )}
          </tr>
        </thead>
        <tbody>
          {plan.lines.map((line) => (
            <tr key={line.id} className={line.id === active ? 'plan-row-active' : undefined}>
              <td>{formatPeriod(line.period)}</td>
              <td className="num">{formatTry(line.amount)}</td>
              <td>
                {line.status === 'Collected' ? (
                  <span className="badge badge-collected">TAHSİL EDİLDİ</span>
                ) : line.overdue ? (
                  <span className="badge badge-overdue">GECİKTİ</span>
                ) : (
                  <span className="badge badge-pending">BEKLİYOR</span>
                )}
              </td>
              <td className="plan-collected-on">
                {line.collectedOn ? (
                  <>
                    {formatDate(line.collectedOn)}
                    {line.note && (
                      <span className="muted plan-note">
                        {' '}
                        · <span className="visually-hidden">Not: </span>"{line.note}"
                      </span>
                    )}
                  </>
                ) : (
                  <>
                    <span aria-hidden="true">—</span>
                    <span className="visually-hidden">Tahsil edilmedi</span>
                  </>
                )}
              </td>
              {buttons && (
                <td className="num plan-row-action">
                  {line.status === 'Collected' ? (
                    <button
                      type="button"
                      className="btn-outline"
                      data-line={line.id}
                      aria-label={`${formatPeriod(line.period)}: Tahsilatı geri al`}
                      onClick={() => onUndo(line)}
                    >
                      Tahsilatı geri al
                    </button>
                  ) : (
                    <button
                      type="button"
                      className="btn-outline btn-accent"
                      data-line={line.id}
                      aria-label={`${formatPeriod(line.period)} satırını tahsil et`}
                      onClick={() => onCollect(line)}
                    >
                      Tahsil et
                    </button>
                  )}
                </td>
              )}
            </tr>
          ))}
        </tbody>
        <tfoot>
          <tr>
            <th scope="row">Toplam</th>
            <td className="num strong">{formatTry(plan.total)}</td>
            <td className="tiny plan-equal" colSpan={buttons ? 3 : 2}>
              {plan.total === job.contractAmount ? '= sözleşme tutarı' : ''}
            </td>
          </tr>
        </tfoot>
      </table>
      <div className="plan-sums" role="status">
        <div>
          Tahsil edilen <b>{formatTry(plan.collected)}</b>
        </div>
        <div>
          Geciken <b className="plan-sum-overdue">{formatTry(plan.overdue)}</b>
        </div>
        <div>
          Kalan <b>{formatTry(plan.remaining)}</b>
        </div>
      </div>
      {!job.canCollect && (
        <p className="muted small">
          {job.status === 'Cancelled'
            ? 'İş iptal edilmiş; tahsilat işlenemez.'
            : 'Tahsilatı Sahip ve Finans işler.'}
        </p>
      )}
    </section>
  );
}
