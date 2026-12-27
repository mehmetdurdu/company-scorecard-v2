import { memo, useEffect, useId, useMemo, useRef, useState, type FormEvent, type ReactNode } from 'react';
import { ApiError } from '../auth/apiClient';
import { formatDate, formatTry, formatTryInput, parseTryInput } from '../format/money';
import { addMonths, formatPeriod, periodOf, planPeriods } from '../format/period';
import {
  allocationTemplateLabels,
  jobApi,
  type AllocationTemplate,
  type JobDetail,
  type PlanLineInput,
  type RevenueLine,
  type RevenuePlanPreview,
} from './api';
import { useLinesPreview, useSavePlan } from './useRevenuePlan';

/**
 * An editor line. A collected one (spec 0005, S-6) is `locked`: it keeps its line id and the stored amount, and it
 * goes back to the server unchanged — it cannot be removed, its period and amount are not fields.
 */
type Row = { id: number; period: string; amount: string; lineId?: string; locked?: boolean };

type Props = {
  job: JobDetail;
  onSaved: (job: JobDetail) => void;
  onCancel: () => void;
  onShowLatest: () => void;
};

const templates: AllocationTemplate[] = ['OneTime', 'EqualInstallments', 'Manual'];

let nextRowId = 1;
const row = (period: string, amount: string): Row => ({ id: nextRowId++, period, amount });

/** What a row sends: the amount as a decimal string, or the text as typed so the server names the error. */
const lineOf = (r: Row): PlanLineInput =>
  r.locked
    ? { period: r.period, amount: r.amount, id: r.lineId }
    : { period: r.period, amount: parseTryInput(r.amount) ?? r.amount.trim() };

const rowsOf = (lines: { period: string; amount: string }[]) =>
  lines.map((l) => row(l.period, formatTryInput(l.amount)));

/** The stored plan's rows: collected lines locked, as stored; pending lines editable. */
const storedRows = (lines: RevenueLine[]) =>
  lines.map((l) =>
    l.status === 'Collected'
      ? { ...row(l.period, l.amount), lineId: l.id, locked: true }
      : row(l.period, formatTryInput(l.amount)),
  );

/** Why the plan cannot be written at all (S-7, S-9, S-10): the editor then offers only the way out. */
function blockOf(error: unknown): 'conflict' | 'closed' | 'forbidden' | null {
  if (!(error instanceof ApiError)) return null;
  if (error.code === 'job/conflict') return 'conflict';
  if (error.code === 'job/closed') return 'closed';
  return error.status === 403 ? 'forbidden' : null;
}

/**
 * The revenue-plan editor (spec 0004, S-3…S-7, S-9, S-10). The client spreads no amount and sums nothing
 * (AD-6): "Satırları oluştur" asks the server for the template's lines, and every change of the lines is
 * judged by the server a moment later — total, difference, line errors. "Planı kaydet" waits for that answer
 * and is active only when it says the total equals the contract amount (Requirement 3).
 */
export function RevenuePlanEditor({ job, onSaved, onCancel, onShowLatest }: Props) {
  const id = useId();
  const plan = job.revenuePlan;
  const start = periodOf(job.startDate);
  const [template, setTemplate] = useState<AllocationTemplate>(plan?.template ?? 'OneTime');
  const [installments, setInstallments] = useState(plan?.installments?.toString() ?? '');
  const [firstPeriod, setFirstPeriod] = useState(plan?.firstPeriod ?? start);
  const [rows, setRows] = useState<Row[]>(() => storedRows(plan?.lines ?? []));
  const [confirming, setConfirming] = useState(false);
  const [generating, setGenerating] = useState(false);
  const [templateFailure, setTemplateFailure] = useState<ApiError | null>(null);
  const [localError, setLocalError] = useState<string | null>(null);
  const lines = useMemo(() => rows.map(lineOf), [rows]);
  const { preview, error: previewFailure, checking, prime } = useLinesPreview(job.id, lines);
  const save = useSavePlan(job);
  const locked = rows.filter((r) => r.locked);
  const pendingCount = rows.length - locked.length;
  const saveFailure = save.error instanceof ApiError ? save.error : null;
  const block = blockOf(saveFailure) ?? blockOf(previewFailure) ?? blockOf(templateFailure);
  const periods = useMemo(() => planPeriods(job.startDate), [job.startDate]);
  const periodOptions = useMemo(
    () =>
      periods.map((p) => (
        <option key={p} value={p}>
          {formatPeriod(p)}
        </option>
      )),
    [periods],
  );

  const fieldError = (field: string): string | null =>
    (saveFailure?.status === 400 ? saveFailure.fields[field]?.[0] : undefined) ??
    preview?.errors[field]?.[0] ??
    (templateFailure?.status === 400 ? templateFailure.fields[field]?.[0] : undefined) ??
    null;

  const changeRows = (next: Row[]) => {
    save.reset();
    setRows(next);
  };

  const chooseTemplate = (next: AllocationTemplate) => {
    setTemplate(next);
    setTemplateFailure(null);
    setLocalError(null);
    // "Elle" starts from one line: the start month with the whole contract amount (S-3).
    if (next === 'Manual' && rows.length === 0) changeRows([row(start, formatTryInput(job.contractAmount))]);
  };

  const generate = async () => {
    setConfirming(false);
    setTemplateFailure(null);
    setLocalError(null);
    const equal = template === 'EqualInstallments';
    if (equal && !/^\d+$/.test(installments.trim())) {
      setLocalError('Taksit sayısı bir tam sayı olmalı.');
      return;
    }
    setGenerating(true);
    try {
      const made: RevenuePlanPreview = await jobApi.previewTemplate(job.id, {
        template,
        installments: equal ? Number(installments.trim()) : null,
        firstPeriod,
      });
      // A template plans what is left (spec 0005, Requirement 6): the collected lines stay, the made ones follow.
      const next = [...locked, ...rowsOf(made.lines)];
      prime(next.map(lineOf), made);
      changeRows(next);
    } catch (error) {
      setTemplateFailure(error instanceof ApiError ? error : null);
    } finally {
      setGenerating(false);
    }
  };

  const askGenerate = () => (pendingCount > 0 ? setConfirming(true) : void generate());

  const updateRow = (rowId: number, change: Partial<Row>) =>
    changeRows(rows.map((r) => (r.id === rowId ? { ...r, ...change } : r)));

  const addRow = () => {
    const last = rows.at(-1);
    changeRows([...rows, row(last ? addMonths(last.period, 1) : start, '')]);
  };

  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (!canSave) return;
    save.mutate(
      {
        template,
        installments:
          template === 'EqualInstallments' && /^\d+$/.test(installments.trim()) ? Number(installments) : null,
        firstPeriod: template === 'Manual' ? null : firstPeriod,
        lines,
      },
      { onSuccess: onSaved },
    );
  };

  const busy = save.isPending || generating;
  const canSave = rows.length > 0 && !checking && preview?.equal === true && !busy && block === null;
  const linesError = fieldError('lines') ?? fieldError('total');
  const installmentsError = localError ?? fieldError('installments');
  const firstPeriodError = fieldError('firstPeriod');

  return (
    <form className="sub-form plan-editor" aria-labelledby={`${id}-heading`} onSubmit={submit} noValidate>
      <div>
        <h3 id={`${id}-heading`} className="form-title">
          {plan ? 'Planı düzenle' : 'Gelir planı kur'} — {job.number} · {job.title}
        </h3>
        <p className="muted small">
          Sözleşme tutarı <b>{formatTry(job.contractAmount)}</b> · Başlangıç {formatDate(job.startDate)} · KDV
          hariç
        </p>
        {plan && locked.length > 0 && (
          <p className="small plan-remaining">
            Tahsil edilen {formatTry(plan.collected)} ·{' '}
            <b>dağıtılacak kalan {formatTry(preview?.remaining ?? plan.remaining)}</b>
          </p>
        )}
      </div>

      <fieldset className="choices plan-templates" disabled={busy}>
        <legend>Dağıtım şablonu</legend>
        <div className="plan-template-row">
          {templates.map((t) => (
            <label key={t} className={`choice${template === t ? ' checked' : ''}`}>
              <input
                type="radio"
                name={`${id}-template`}
                value={t}
                checked={template === t}
                onChange={() => chooseTemplate(t)}
              />
              {allocationTemplateLabels[t]}
            </label>
          ))}
        </div>
      </fieldset>

      {template !== 'Manual' && (
        <div className="plan-params">
          {template === 'EqualInstallments' && (
            <Field id={`${id}-installments`} label="Taksit sayısı (2–120)" error={installmentsError}>
              <input
                id={`${id}-installments`}
                inputMode="numeric"
                value={installments}
                onChange={(e) => setInstallments(e.target.value)}
                aria-invalid={installmentsError !== null}
                aria-describedby={installmentsError ? `${id}-installments-error` : undefined}
              />
            </Field>
          )}
          <Field
            id={`${id}-first`}
            label={template === 'OneTime' ? 'Dönem' : 'İlk dönem'}
            error={firstPeriodError}
          >
            <select
              id={`${id}-first`}
              value={firstPeriod}
              onChange={(e) => setFirstPeriod(e.target.value)}
              aria-invalid={firstPeriodError !== null}
              aria-describedby={firstPeriodError ? `${id}-first-error` : undefined}
            >
              {periodOptions}
            </select>
          </Field>
          <button type="button" className="btn-outline btn-accent" onClick={askGenerate} disabled={busy}>
            {generating ? 'Oluşturuluyor…' : 'Satırları oluştur'}
          </button>
          {locked.length > 0 && (
            <p className="muted tiny plan-params-note">
              Şablon kalan tutara uygulanır; tahsil edilmiş satırlar değişmez.
            </p>
          )}
        </div>
      )}

      {confirming && (
        <RegenerateConfirm
          count={pendingCount}
          keepsCollected={locked.length > 0}
          onConfirm={() => void generate()}
          onCancel={() => setConfirming(false)}
        />
      )}

      <div className="plan-lines" role="group" aria-label="Plan satırları">
        <div className="plan-line plan-line-head" aria-hidden="true">
          <span>DÖNEM</span>
          <span className="num">TUTAR (₺)</span>
          <span />
        </div>
        {rows.map((r, index) =>
          r.locked ? (
            <LockedRow key={r.id} row={r} index={index} />
          ) : (
            <LineRow
              key={r.id}
              row={r}
              index={index}
              idPrefix={id}
              options={periodOptions}
              periodError={fieldError(`lines[${index}].period`)}
              amountError={fieldError(`lines[${index}].amount`)}
              disabled={busy}
              onChange={updateRow}
              onRemove={(rowId) => changeRows(rows.filter((x) => x.id !== rowId))}
            />
          ),
        )}
        <div className="plan-line-add">
          <button type="button" className="btn-dashed" onClick={addRow} disabled={busy || rows.length >= 120}>
            + Satır ekle
          </button>
        </div>
        <Total rows={rows.length} checking={checking} preview={preview} error={linesError} />
      </div>

      {block === 'conflict' && (
        <div className="notice notice-warn conflict" role="alert">
          <div>
            <b>Bu iş siz bakarken değişti.</b> Plan kaydedilmedi. Güncel planı görüp yeniden düzenleyin.
          </div>
          <button type="button" className="btn-primary btn-sm" onClick={onShowLatest}>
            Güncel hali göster
          </button>
        </div>
      )}
      {block === 'closed' && (
        <div className="alert" role="alert">
          <b>İş sonuçlanmış, değiştirilemez.</b> Plan kaydedilmedi.
        </div>
      )}
      {block === 'forbidden' && (
        <div className="alert" role="alert">
          <b>Bu işlem için yetkiniz yok.</b> Gelir planı değişmedi.
        </div>
      )}
      {saveFailure && block === null && saveFailure.status !== 400 && (
        <div className="alert" role="alert">
          {saveFailure.message}
        </div>
      )}

      <div className="actions-end">
        <button type="button" className="btn-outline" onClick={onCancel} disabled={save.isPending}>
          Vazgeç
        </button>
        <button type="submit" className="btn-primary btn-sm" disabled={!canSave} aria-disabled={!canSave}>
          {save.isPending ? 'Kaydediliyor…' : 'Planı kaydet'}
        </button>
      </div>
    </form>
  );
}

function Field({
  id,
  label,
  error,
  children,
}: {
  id: string;
  label: string;
  error: string | null;
  children: ReactNode;
}) {
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      {children}
      {error && (
        <div id={`${id}-error`} className="field-error" role="alert">
          {error}
        </div>
      )}
    </div>
  );
}

type LineRowProps = {
  row: Row;
  index: number;
  idPrefix: string;
  options: ReactNode;
  periodError: string | null;
  amountError: string | null;
  disabled: boolean;
  onChange: (rowId: number, change: Partial<Row>) => void;
  onRemove: (rowId: number) => void;
};

/** One line: period, amount, "Satırı sil" — labelled by its position ("2. satır tutarı"), side by side or stacked at 360 px. */
const LineRow = memo(function LineRow({
  row: r,
  index,
  idPrefix,
  options,
  periodError,
  amountError,
  disabled,
  onChange,
  onRemove,
}: LineRowProps) {
  const n = index + 1;
  const base = `${idPrefix}-line-${r.id}`;
  return (
    <div className="plan-line">
      <div className="field">
        <select
          aria-label={`${n}. satır dönemi`}
          value={r.period}
          disabled={disabled}
          onChange={(e) => onChange(r.id, { period: e.target.value })}
          aria-invalid={periodError !== null}
          aria-describedby={periodError ? `${base}-period-error` : undefined}
        >
          {options}
        </select>
        {periodError && (
          <div id={`${base}-period-error`} className="field-error">
            {periodError}
          </div>
        )}
      </div>
      <div className="field">
        <input
          aria-label={`${n}. satır tutarı`}
          className="num"
          inputMode="decimal"
          value={r.amount}
          disabled={disabled}
          onChange={(e) => onChange(r.id, { amount: e.target.value })}
          aria-invalid={amountError !== null}
          aria-describedby={amountError ? `${base}-amount-error` : undefined}
        />
        {amountError && (
          <div id={`${base}-amount-error`} className="field-error">
            {amountError}
          </div>
        )}
      </div>
      <button
        type="button"
        className="btn-outline btn-remove"
        aria-label={`${n}. satırı sil`}
        disabled={disabled}
        onClick={() => onRemove(r.id)}
      >
        Satırı sil
      </button>
    </div>
  );
});

/** S-6: a collected line — read-only, labelled by its position like the others; it cannot be removed. */
function LockedRow({ row: r, index }: { row: Row; index: number }) {
  return (
    <div
      className="plan-line plan-line-locked"
      role="group"
      aria-label={`${index + 1}. satır, tahsil edildi`}
    >
      <span className="plan-locked-period">{formatPeriod(r.period)}</span>
      <span className="num strong">{formatTry(r.amount)}</span>
      <span className="plan-locked-status">
        <span className="badge badge-collected">TAHSİL EDİLDİ</span>
      </span>
    </div>
  );
}

/** The live total (S-3, S-4): the server's figures, announced to screen readers as they change. */
function Total({
  rows,
  checking,
  preview,
  error,
}: {
  rows: number;
  checking: boolean;
  preview: RevenuePlanPreview | null;
  error: string | null;
}) {
  const equal = preview?.equal === true && !checking;
  return (
    <div
      role="status"
      className={`plan-total${equal ? ' plan-total-ok' : preview && !checking ? ' plan-total-off' : ''}`}
    >
      {rows === 0 ? (
        <span>Satırları oluşturun ya da satır ekleyin.</span>
      ) : checking || !preview ? (
        <span>Toplam denetleniyor…</span>
      ) : equal ? (
        <>
          <b>Toplam {formatTry(preview.total)}</b>
          <span className="plan-total-note">Sözleşme tutarına eşit</span>
        </>
      ) : (
        <span>
          <b>Toplam {formatTry(preview.total)}</b>
          {(preview.message ?? error) && <> · {preview.message ?? error}</>}
          {!preview.message && !error && Object.keys(preview.errors).length > 0 && (
            <> · Satırlardaki hataları düzeltin.</>
          )}
        </span>
      )}
    </div>
  );
}

/** S-5: re-applying the template replaces the editor's lines; nothing is saved until "Planı kaydet". */
function RegenerateConfirm({
  count,
  keepsCollected,
  onConfirm,
  onCancel,
}: {
  count: number;
  keepsCollected: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}) {
  const id = useId();
  const first = useRef<HTMLButtonElement>(null);
  useEffect(() => first.current?.focus(), []);
  return (
    <div
      className="notice confirm"
      role="alertdialog"
      aria-labelledby={`${id}-q`}
      aria-describedby={`${id}-d`}
      onKeyDown={(e) => {
        if (e.key === 'Escape') onCancel();
      }}
    >
      <div id={`${id}-q`} className="strong">
        Satırlar yeniden oluşturulsun mu?
      </div>
      <p id={`${id}-d`} className="muted small">
        Editördeki {count} satır silinip seçilen şablonla yeniden oluşturulur.
        {keepsCollected && ' Tahsil edilmiş satırlar olduğu gibi kalır.'} Kaydetmeden plan değişmez.
      </p>
      <div className="actions-end">
        <button type="button" className="btn-outline" onClick={onCancel}>
          Vazgeç
        </button>
        <button type="button" ref={first} className="btn-primary btn-sm" onClick={onConfirm}>
          Yeniden oluştur
        </button>
      </div>
    </div>
  );
}
