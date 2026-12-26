import { useState } from 'react';
import { useNavigate, useParams } from 'react-router';
import { formatTry } from '../format/money';
import { jobStatusLabels, type JobList, type JobStatusFilter } from '../jobs/api';
import { JobPanel } from '../jobs/JobPanel';
import { JobTable } from '../jobs/JobTable';
import { NewJobForm } from '../jobs/NewJobForm';
import { useJobs } from '../jobs/useJobs';

/** S-4: skeleton while the jobs (or the role gate in front of them) load. */
export function JobsLoading() {
  return (
    <main className="page" aria-busy="true">
      <span className="visually-hidden" role="status">
        İşler yükleniyor…
      </span>
      <div className="skeleton skeleton-title" />
      {[0, 1, 2, 3].map((i) => (
        <div key={i} className="skeleton skeleton-row" data-testid="skeleton-row" />
      ))}
    </main>
  );
}

/** S-5: the page could not load; "Tekrar dene" asks again. */
export function JobsFailure({ retrying, onRetry }: { retrying: boolean; onRetry: () => void }) {
  return (
    <main className="page">
      <section className="panel failure" role="alert">
        <h2 className="failure-title">İşler yüklenemedi</h2>
        <p className="muted">Bağlantınızı kontrol edip tekrar deneyin.</p>
        <button type="button" className="btn-primary" disabled={retrying} onClick={onRetry}>
          Tekrar dene
        </button>
      </section>
    </main>
  );
}

function Summary({ list }: { list: JobList }) {
  const { summary } = list;
  return (
    <div className="stack-4">
      <h1>Aktif işler — {formatTry(summary.activeTotal)}</h1>
      <p className="muted small">
        {summary.active} aktif · {summary.completed} tamamlandı · {summary.cancelled} iptal · Tüm tutarlar KDV
        hariç
      </p>
    </div>
  );
}

const filterOptions: { value: JobStatusFilter; label: string }[] = [
  { value: 'Active', label: 'Aktif' },
  { value: 'All', label: 'Tümü' },
  { value: 'Completed', label: jobStatusLabels.Completed },
  { value: 'Cancelled', label: jobStatusLabels.Cancelled },
];

/**
 * İş ve Gelir Planı (spec 0003, Requirement 10; S-1…S-6). `/isler/IS-NNN` opens with that job
 * selected — the address "İş aç" leads to, and the one the quote panel's "İş açıldı" links to.
 */
export function JobsPage() {
  const { jobNumber } = useParams();
  const navigate = useNavigate();
  // A job named by its address may be final: the list then starts with every job, so it is in it.
  const [filter, setFilter] = useState<JobStatusFilter>(jobNumber ? 'All' : 'Active');
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [creating, setCreating] = useState(false);
  const { data: list, isPending, isError, refetch, isFetching } = useJobs(filter);

  if (isPending) return <JobsLoading />;
  if (isError) return <JobsFailure retrying={isFetching} onRetry={() => void refetch()} />;

  const addressed = jobNumber ? list.items.find((i) => i.address === jobNumber) : undefined;
  // A job that was clicked, addressed, or written to from the panel stays in the panel until the
  // filter changes, even when it leaves the list (as in Teklif Hattı, spec 0002).
  // An address the list does not hold yet may be a job just opened: the cached list can be older than
  // the job (review 0003, L-1). Only the refreshed list can say it does not exist.
  const awaiting = jobNumber !== undefined && selectedId === null && addressed === undefined;
  const unknownAddress = awaiting && !isFetching;
  const selected = selectedId ?? addressed?.id ?? (awaiting ? null : list.items[0]?.id) ?? null;
  // A new filter is a new list: the address no longer chooses the job (review 0003, round 3, L-1).
  const changeFilter = (next: JobStatusFilter) => {
    setSelectedId(null);
    setFilter(next);
    if (jobNumber !== undefined) void navigate('/isler', { replace: true });
  };
  const { active, completed, cancelled } = list.summary;
  const neverJob = active + completed + cancelled === 0;
  const empty = list.items.length === 0;
  const pinnedOnly = empty && selectedId !== null;

  return (
    <main className="page page-wide">
      <div className="page-head">
        <Summary list={list} />
        {list.canOpen && !creating && (
          <button type="button" className="btn-primary" onClick={() => setCreating(true)}>
            + Teklifsiz iş
          </button>
        )}
      </div>

      {creating ? (
        <NewJobForm
          today={list.today}
          onCancel={() => setCreating(false)}
          onSaved={(job) => {
            setCreating(false);
            setFilter('Active');
            setSelectedId(job.id);
          }}
        />
      ) : neverJob ? (
        <section className="panel empty-state">
          <div className="empty-title">Henüz iş yok</div>
          <p className="muted small">
            Kazanılan bir teklifin panelinden "İş aç" ile ya da teklifsiz bir sözleşme olarak ilk işinizi
            açın.
          </p>
          {list.canOpen && (
            <button type="button" className="btn-primary" onClick={() => setCreating(true)}>
              + Teklifsiz iş
            </button>
          )}
        </section>
      ) : (
        <>
          <div className="filters" role="group" aria-label="Filtreler">
            <label className="filter">
              Durum:{' '}
              <select value={filter} onChange={(e) => changeFilter(e.target.value as JobStatusFilter)}>
                {filterOptions.map((o) => (
                  <option key={o.value} value={o.value}>
                    {o.label}
                  </option>
                ))}
              </select>
            </label>
          </div>

          {unknownAddress && (
            <div className="alert" role="alert">
              {jobNumber} numaralı iş bulunamadı.
            </div>
          )}

          {empty && !pinnedOnly ? (
            <section className="panel empty-state">
              <div className="empty-title">Bu filtreye uyan iş yok</div>
              <p className="muted small">Filtreyi değiştirin ya da temizleyin.</p>
              <button type="button" className="btn-outline" onClick={() => changeFilter('All')}>
                Filtreyi temizle
              </button>
            </section>
          ) : (
            <div className="split split-jobs">
              {pinnedOnly ? (
                <section className="panel empty-state">
                  <div className="empty-title">Bu filtrede başka iş kalmadı</div>
                  <p className="muted small">Seçili iş yanda; diğer işler için filtreyi değiştirin.</p>
                </section>
              ) : (
                <JobTable items={list.items} selectedId={selected} onSelect={setSelectedId} />
              )}
              <aside className="split-side">
                {awaiting && isFetching && (
                  <section className="panel" aria-busy="true">
                    <span className="visually-hidden" role="status">
                      İş yükleniyor…
                    </span>
                    <div className="skeleton skeleton-row" />
                    <div className="skeleton skeleton-row" />
                  </section>
                )}
                {selected && !awaiting && <JobPanel jobId={selected} onPinned={setSelectedId} />}
                <section className="note">
                  <b>Sözleşme kuralı:</b> tekliften açılan işin tutarı son revizyonun tutarıdır ve değişmez.
                  Bir teklif en fazla bir işe dönüşür.
                </section>
              </aside>
            </div>
          )}
        </>
      )}
    </main>
  );
}
