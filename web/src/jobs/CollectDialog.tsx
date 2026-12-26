import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { ApiError } from '../auth/apiClient';
import { formatTry, formatTryInput, parseTryInput } from '../format/money';
import { formatPeriod } from '../format/period';
import type { JobDetail, RevenueLine } from './api';
import { collectionBlockOf, useCollect, useOrganizationToday } from './useCollection';

const noteMax = 500;

type Props = {
  job: JobDetail;
  line: RevenueLine;
  onSaved: (job: JobDetail) => void;
  onCancel: () => void;
  onShowLatest: () => void;
};

/**
 * "Tahsil et" (spec 0005, S-2, S-4, S-7, S-9, S-10): the date (the organization's today), the amount (the whole line)
 * and an optional note. The client checks nothing about money (AD-6): it sends what was typed, the server names every
 * field error at once; an amount below the line's splits it there.
 */
export function CollectDialog({ job, line, onSaved, onCancel, onShowLatest }: Props) {
  const id = useId();
  const today = useOrganizationToday();
  const [date, setDate] = useState<string | null>(null);
  const [amount, setAmount] = useState(formatTryInput(line.amount));
  const [note, setNote] = useState('');
  // `onSaved` runs as the answer lands, before the panel shows it (useJobWrite), so the focus can follow.
  const collect = useCollect(job, onSaved);
  const failure = collect.error instanceof ApiError ? collect.error : null;
  const block = collectionBlockOf(failure);
  const collectedOn = date ?? today ?? '';
  const first = useRef<HTMLInputElement>(null);
  const name = `${formatPeriod(line.period)} satırını tahsil et`;
  useEffect(() => first.current?.focus(), []);

  const fieldError = (field: string) =>
    (failure?.status === 400 ? failure.fields[field]?.[0] : undefined) ?? null;
  const dateError = fieldError('collectedOn');
  const amountError = fieldError('amount');
  const noteError = fieldError('note');

  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (collect.isPending || block) return;
    collect.mutate({
      lineId: line.id,
      collectedOn: collectedOn === '' ? null : collectedOn,
      amount: parseTryInput(amount) ?? amount.trim(),
      note: note.trim() === '' ? null : note,
    });
  };

  return (
    <form
      className="sub-form collect-form"
      role="dialog"
      aria-label={name}
      onSubmit={submit}
      onKeyDown={(e) => {
        if (e.key === 'Escape' && !collect.isPending) onCancel();
      }}
      noValidate
    >
      <div className="strong">
        {formatPeriod(line.period)} · {formatTry(line.amount)}
      </div>
      <div className="field">
        <label htmlFor={`${id}-date`}>Tahsilat tarihi</label>
        <input
          ref={first}
          id={`${id}-date`}
          type="date"
          value={collectedOn}
          max={today}
          disabled={collect.isPending}
          onChange={(e) => {
            collect.reset();
            setDate(e.target.value);
          }}
          aria-invalid={dateError !== null}
          aria-describedby={dateError ? `${id}-date-error` : undefined}
        />
        {dateError && (
          <div id={`${id}-date-error`} className="field-error">
            {dateError}
          </div>
        )}
      </div>
      <div className="field">
        <label htmlFor={`${id}-amount`}>Tahsil edilen tutar (₺)</label>
        <input
          id={`${id}-amount`}
          className="num"
          inputMode="decimal"
          value={amount}
          disabled={collect.isPending}
          onChange={(e) => {
            collect.reset();
            setAmount(e.target.value);
          }}
          aria-invalid={amountError !== null}
          aria-describedby={`${id}-amount-hint${amountError ? ` ${id}-amount-error` : ''}`}
        />
        <span id={`${id}-amount-hint`} className="muted tiny">
          Satır tutarından az girerseniz satır bölünür: kalan aynı dönemde BEKLİYOR kalır.
        </span>
        {amountError && (
          <div id={`${id}-amount-error`} className="field-error">
            {amountError}
          </div>
        )}
      </div>
      <div className="field">
        <label htmlFor={`${id}-note`}>
          Not <span className="muted">(isteğe bağlı)</span>
        </label>
        <textarea
          id={`${id}-note`}
          rows={3}
          value={note}
          disabled={collect.isPending}
          onChange={(e) => {
            collect.reset();
            setNote(e.target.value);
          }}
          aria-invalid={noteError !== null}
          aria-describedby={`${id}-note-count${noteError ? ` ${id}-note-error` : ''}`}
        />
        <span id={`${id}-note-count`} className="muted tiny note-count">
          {note.length} / {noteMax}
        </span>
        {noteError && (
          <div id={`${id}-note-error`} className="field-error">
            {noteError}
          </div>
        )}
      </div>

      <CollectionBlock block={block} failure={failure} onShowLatest={onShowLatest} />

      <div className="actions">
        <button type="submit" className="btn-primary btn-sm" disabled={collect.isPending || block !== null}>
          {collect.isPending ? 'Kaydediliyor…' : 'Tahsilatı kaydet'}
        </button>
        <button type="button" className="btn-outline" onClick={onCancel} disabled={collect.isPending}>
          Vazgeç
        </button>
      </div>
    </form>
  );
}

/** S-7, S-9, S-10 and any other refusal: nothing was written; a conflict offers the current state. */
export function CollectionBlock({
  block,
  failure,
  onShowLatest,
}: {
  block: ReturnType<typeof collectionBlockOf>;
  failure: ApiError | null;
  onShowLatest: () => void;
}) {
  if (block === 'conflict') {
    return (
      <div className="notice notice-warn conflict" role="alert">
        <div>
          <b>Bu iş siz bakarken değişti.</b> Tahsilat işlenmedi. Güncel hali görüp yeniden deneyin.
        </div>
        <button type="button" className="btn-primary btn-sm" onClick={onShowLatest}>
          Güncel hali göster
        </button>
      </div>
    );
  }
  if (block === 'cancelled') {
    return (
      <div className="alert" role="alert">
        <b>İş iptal edilmiş, tahsilat işlenemez.</b> Hiçbir şey değişmedi.
      </div>
    );
  }
  if (block === 'forbidden') {
    return (
      <div className="alert" role="alert">
        <b>Bu işlem için yetkiniz yok.</b> Tahsilat işlenmedi.
      </div>
    );
  }
  if (failure && failure.status !== 400) {
    return (
      <div className="alert" role="alert">
        {failure.message}
      </div>
    );
  }
  return null;
}
