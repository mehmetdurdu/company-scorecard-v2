import { useState } from 'react';
import { useSearchParams } from 'react-router';
import { formatTry, possessive } from '../format/money';
import { NewQuoteForm } from '../quotes/NewQuoteForm';
import { QuotePanel } from '../quotes/QuotePanel';
import { QuoteTable } from '../quotes/QuoteTable';
import {
  statusLabels,
  type Pipeline,
  type PipelineFilters,
  type QuoteStatus,
  type StatusFilter,
} from '../quotes/api';
import { useAssignableUsers, usePipeline } from '../quotes/usePipeline';
import { useScorecard } from '../scorecard/useScorecard';

const defaultFilters: PipelineFilters = { status: 'Open', quarter: null, owner: null };

/** The current quarter and the three before it, from the API's quarter (organization time zone). */
function quarterOptions(current: string) {
  const [yearText, quarterText] = current.split(' Q');
  let year = Number(yearText);
  let quarter = Number(quarterText);
  const options: string[] = [];
  for (let i = 0; i < 4; i += 1) {
    options.push(`${year} Q${quarter}`);
    quarter -= 1;
    if (quarter === 0) {
      quarter = 4;
      year -= 1;
    }
  }
  return options;
}

const rate = (value: number | null) => (value === null ? '—' : `%${value}`);

function Summary({ pipeline }: { pipeline: Pipeline }) {
  return (
    <div className="stack-4">
      <h1>Açık teklifler — {formatTry(pipeline.openTotal)}</h1>
      <p className="muted small">
        {pipeline.openCount} açık · {possessive(pipeline.inRevisionCount)} revizyonda · {pipeline.quarter}{' '}
        kazanılan {pipeline.wonCount} · kaybedilen {pipeline.lostCount} · kazanma oranı{' '}
        {rate(pipeline.winRateByCount)} (tutar bazında {rate(pipeline.winRateByAmount)}) · Tüm tutarlar KDV
        hariç
      </p>
    </div>
  );
}

/** Teklif Hattı (Requirement 9; S-1…S-6). */
/** S-4: skeleton while the pipeline (or the role gate in front of it) loads. */
export function PipelineLoading() {
  return (
    <main className="page" aria-busy="true">
      <span className="visually-hidden" role="status">
        Teklif hattı yükleniyor…
      </span>
      <div className="skeleton skeleton-title" />
      {[0, 1, 2, 3].map((i) => (
        <div key={i} className="skeleton skeleton-row" data-testid="skeleton-row" />
      ))}
    </main>
  );
}

/** S-5: the page could not load; "Tekrar dene" asks again. */
export function PipelineFailure({ retrying, onRetry }: { retrying: boolean; onRetry: () => void }) {
  return (
    <main className="page">
      <section className="panel failure" role="alert">
        <h2 className="failure-title">Teklif hattı yüklenemedi</h2>
        <p className="muted">Bağlantınızı kontrol edip tekrar deneyin.</p>
        <button type="button" className="btn-primary" disabled={retrying} onClick={onRetry}>
          Tekrar dene
        </button>
      </section>
    </main>
  );
}

export function PipelinePage() {
  const { data: me } = useScorecard();
  const [filters, setFilters] = useState<PipelineFilters>(defaultFilters);
  // `?teklif=<id>` — the job panel's source-quote link (spec 0003, G5): that quote is pinned in the
  // panel under the default filters, shown even when a final quote is not in the "Açık" list.
  const [params] = useSearchParams();
  const [selectedId, setSelectedId] = useState<string | null>(params.get('teklif'));
  const [creating, setCreating] = useState(false);
  const { data: pipeline, isPending, isError, refetch, isFetching } = usePipeline(filters);
  const { data: users = [] } = useAssignableUsers();
  const canWrite = me?.role === 'Owner' || me?.role === 'Sales';
  const filtered = filters.status !== 'Open' || filters.quarter !== null || filters.owner !== null;

  if (isPending) return <PipelineLoading />;
  if (isError) return <PipelineFailure retrying={isFetching} onRetry={() => void refetch()} />;

  const quarter = filters.quarter ?? pipeline.quarter;
  // A quote that was clicked, or written to from the panel (onPinned), stays in the panel until the
  // filters change, even when it leaves the list: closing it under "Açık" shows its result instead
  // of jumping to another quote (verify 0002 M-1, review round 3 M-1).
  const selected = selectedId ?? pipeline.items[0]?.id ?? null;
  const changeFilters = (next: (f: PipelineFilters) => PipelineFilters) => {
    setSelectedId(null);
    setFilters(next);
  };
  const set = (patch: Partial<PipelineFilters>) => changeFilters((f) => ({ ...f, ...patch }));
  const empty = pipeline.items.length === 0;
  // A pinned quote keeps the panel even when the list empties (closing the last open quote, L-1).
  const pinnedOnly = empty && selectedId !== null;
  const neverQuoted = empty && !filtered && !pinnedOnly;

  return (
    <main className="page page-wide">
      <div className="page-head">
        <Summary pipeline={pipeline} />
        {canWrite && !creating && (
          <button type="button" className="btn-primary" onClick={() => setCreating(true)}>
            + Yeni teklif
          </button>
        )}
      </div>

      {creating ? (
        <NewQuoteForm
          canChooseOwner={me?.role === 'Owner'}
          onCancel={() => setCreating(false)}
          onSaved={(quote) => {
            setCreating(false);
            setFilters(defaultFilters);
            setSelectedId(quote.id);
          }}
        />
      ) : (
        <>
          <div className="filters" role="group" aria-label="Filtreler">
            <label className="filter">
              Durum:{' '}
              <select
                value={filters.status}
                onChange={(e) => set({ status: e.target.value as StatusFilter })}
              >
                <option value="Open">Açık</option>
                <option value="All">Tümü</option>
                {(Object.keys(statusLabels) as QuoteStatus[]).map((s) => (
                  <option key={s} value={s}>
                    {statusLabels[s]}
                  </option>
                ))}
              </select>
            </label>
            <label className="filter">
              Dönem:{' '}
              <select value={quarter} onChange={(e) => set({ quarter: e.target.value })}>
                {quarterOptions(me?.quarter ?? pipeline.quarter).map((q) => (
                  <option key={q} value={q}>
                    {q}
                  </option>
                ))}
              </select>
            </label>
            <label className="filter">
              Sorumlu:{' '}
              <select value={filters.owner ?? ''} onChange={(e) => set({ owner: e.target.value || null })}>
                <option value="">Tümü</option>
                {users.map((u) => (
                  <option key={u.id} value={u.id}>
                    {u.displayName}
                  </option>
                ))}
              </select>
            </label>
          </div>

          {neverQuoted ? (
            <section className="panel empty-state">
              <div className="empty-title">Henüz teklif yok</div>
              <p className="muted small">
                İlk teklifinizi açın; müşteriyi formda arayabilir ya da yeni ekleyebilirsiniz.
              </p>
              {canWrite && (
                <button type="button" className="btn-primary" onClick={() => setCreating(true)}>
                  + Yeni teklif
                </button>
              )}
            </section>
          ) : empty && !pinnedOnly ? (
            <section className="panel empty-state">
              <div className="empty-title">Bu filtreye uyan teklif yok</div>
              <p className="muted small">Filtreleri değiştirin ya da temizleyin.</p>
              <button
                type="button"
                className="btn-outline"
                onClick={() => changeFilters(() => defaultFilters)}
              >
                Filtreleri temizle
              </button>
            </section>
          ) : (
            <div className="split">
              {pinnedOnly ? (
                <section className="panel empty-state">
                  <div className="empty-title">Bu filtrede başka teklif kalmadı</div>
                  <p className="muted small">
                    Seçili teklif yanda; diğer teklifler için filtreyi değiştirin.
                  </p>
                </section>
              ) : (
                <QuoteTable items={pipeline.items} selectedId={selected} onSelect={setSelectedId} />
              )}
              <aside className="split-side">
                {selected && <QuotePanel quoteId={selected} onPinned={setSelectedId} />}
                <section className="note">
                  <b>Revizyon kuralı:</b> eski sürümler silinmez; teklif tek kayıt, sürümler zincir. Geçerli
                  tutar son sürümün tutarıdır.
                </section>
                <section className="note note-ok">
                  <b>Kazanılınca ne olur?</b> Teklif "İş açılışı bekliyor" olarak işaretlenir; sahip teklifin
                  panelinden "İş aç" ile işi açar.
                </section>
              </aside>
            </div>
          )}
        </>
      )}
    </main>
  );
}
