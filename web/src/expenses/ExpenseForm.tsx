import { useEffect, useId, useRef, useState, type FormEvent, type ReactNode } from 'react';
import { ApiError } from '../auth/apiClient';
import { formatTryInput, parseTryInput } from '../format/money';
import { periodOf } from '../format/period';
import type { CategoryChoice, ExpenseRow } from './api';
import { useSaveExpense } from './useExpenses';

const earliestDate = '2000-01-01';

/**
 * What was typed → the wire (AD-6): a thousands separator is read ("4.250,50" → "4250.50"), a leading minus too, so a
 * negative amount gets the server's message; text that is not a number goes as typed and the server names it.
 */
const amountToWire = (text: string) => {
  const trimmed = text.trim();
  if (trimmed === '') return null;
  const negative = trimmed.startsWith('-');
  const read = parseTryInput(negative ? trimmed.slice(1) : trimmed);
  return read === null ? trimmed : `${negative ? '-' : ''}${read}`;
};

/** Why a write was not done at all (S-7, S-8): the form then offers only the way out. */
export function expenseBlockOf(error: unknown): 'conflict' | 'deleted' | 'forbidden' | null {
  if (!(error instanceof ApiError)) return null;
  if (error.code === 'expense/conflict') return 'conflict';
  if (error.code === 'expense/deleted') return 'deleted';
  return error.status === 403 ? 'forbidden' : null;
}

/** S-7 and every other refusal that is not a field error: nothing was written. */
export function ExpenseBlock({ error, onShowLatest }: { error: unknown; onShowLatest: () => void }) {
  const failure = error instanceof ApiError ? error : null;
  const block = expenseBlockOf(failure);
  if (block === 'conflict' || block === 'deleted') {
    return (
      <div className="notice notice-warn conflict" role="alert">
        <div>
          <b>{block === 'conflict' ? 'Bu gider siz bakarken değişti.' : 'Bu gider silinmiş.'}</b> Kaydınız
          işlenmedi.
        </div>
        <button type="button" className="btn-outline" onClick={onShowLatest}>
          Güncel hali göster
        </button>
      </div>
    );
  }
  if (block === 'forbidden') {
    return (
      <div className="alert" role="alert">
        <b>Bu işlem için yetkiniz yok.</b> Hiçbir şey değişmedi.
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

/** BR-12, G2: a write that touches a month before the current one is a past-period correction — it warns, never blocks. */
export function PastPeriodWarning({ months }: { months: string[] }) {
  if (months.length === 0) return null;
  return (
    <span className="expense-warn" role="note">
      Kapanmış ayı değiştirir · geçmiş dönem düzeltmesi olarak kaydedilir
    </span>
  );
}

type Props = {
  /** null = "+ Gider ekle"; a row = "Düzenle", the form opens filled. */
  row: ExpenseRow | null;
  categories: CategoryChoice[];
  today: string;
  onSaved: (saved: ExpenseRow) => void;
  onCancel: () => void;
  onShowLatest: () => void;
};

/**
 * The expense form (spec 0007, S-3, S-4, S-7): date (the organization's today), category, description and amount. The
 * client judges nothing (AD-6): it sends what was typed, the server names every field error at once. While it saves,
 * the fields and buttons are disabled. Escape and "Vazgeç" close it without a change.
 */
export function ExpenseForm({ row, categories, today, onSaved, onCancel, onShowLatest }: Props) {
  const id = useId();
  const [date, setDate] = useState(row?.date ?? today);
  const [categoryId, setCategoryId] = useState(row?.categoryId ?? '');
  const [description, setDescription] = useState(row?.description ?? '');
  const [amount, setAmount] = useState(row ? formatTryInput(row.amount) : '');
  const save = useSaveExpense(row, onSaved);
  const failure = save.error instanceof ApiError ? save.error : null;
  const blocked = expenseBlockOf(failure) !== null;
  const first = useRef<HTMLInputElement>(null);
  const title = row ? 'Gideri düzenle' : 'Gider ekle';
  const saving = save.isPending;
  useEffect(() => first.current?.focus(), []);

  // "YYYY-MM" strings order as months do: an ended month is one before today's (G2). A first entry is never one.
  const current = periodOf(today);
  const touched = row ? [periodOf(row.date), date ? periodOf(date) : current].filter((m) => m < current) : [];

  const fieldError = (field: string) =>
    (failure?.status === 400 ? failure.fields[field]?.[0] : undefined) ?? null;
  const edit = (set: (value: string) => void) => (value: string) => {
    save.reset();
    set(value);
  };

  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (saving || blocked) return;
    save.mutate({
      date: date === '' ? null : date,
      categoryId: categoryId === '' ? null : categoryId,
      description,
      amount: amountToWire(amount),
    });
  };

  const field = (
    name: string,
    label: string,
    control: (props: { id: string; invalid: boolean; describedBy: string | undefined }) => ReactNode,
    wide = false,
  ) => {
    const error = fieldError(name);
    const fieldId = `${id}-${name}`;
    return (
      <div className={`field${wide ? ' field-wide' : ''}`}>
        <label htmlFor={fieldId}>{label}</label>
        {control({
          id: fieldId,
          invalid: error !== null,
          describedBy: error ? `${fieldId}-error` : undefined,
        })}
        {error && (
          <div id={`${fieldId}-error`} className="field-error">
            {error}
          </div>
        )}
      </div>
    );
  };

  return (
    <form
      className="panel expense-form"
      role="dialog"
      aria-label={title}
      onSubmit={submit}
      onKeyDown={(e) => {
        if (e.key === 'Escape' && !saving) onCancel();
      }}
      noValidate
    >
      <div className="form-title">{title}</div>
      <div className="expense-fields">
        {field('date', 'Tarih', (p) => (
          <input
            ref={first}
            id={p.id}
            type="date"
            value={date}
            min={earliestDate}
            max={today}
            disabled={saving}
            onChange={(e) => edit(setDate)(e.target.value)}
            aria-invalid={p.invalid}
            aria-describedby={p.describedBy}
          />
        ))}
        {field('categoryId', 'Kategori', (p) => (
          <select
            id={p.id}
            value={categoryId}
            disabled={saving}
            onChange={(e) => edit(setCategoryId)(e.target.value)}
            aria-invalid={p.invalid}
            aria-describedby={p.describedBy}
          >
            <option value="">Kategori seçin</option>
            {categories.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
              </option>
            ))}
          </select>
        ))}
        {field(
          'description',
          'Açıklama',
          (p) => (
            <input
              id={p.id}
              value={description}
              disabled={saving}
              onChange={(e) => edit(setDescription)(e.target.value)}
              aria-invalid={p.invalid}
              aria-describedby={p.describedBy}
            />
          ),
          true,
        )}
        {field('amount', 'Tutar (₺)', (p) => (
          <input
            id={p.id}
            className="num"
            inputMode="decimal"
            value={amount}
            disabled={saving}
            onChange={(e) => edit(setAmount)(e.target.value)}
            aria-invalid={p.invalid}
            aria-describedby={p.describedBy}
          />
        ))}
      </div>
      <PastPeriodWarning months={touched} />
      <ExpenseBlock error={failure} onShowLatest={onShowLatest} />
      <div className="actions">
        <button type="submit" className="btn-primary btn-sm" disabled={saving || blocked}>
          {saving ? 'Kaydediliyor…' : 'Kaydet'}
        </button>
        <button type="button" className="btn-outline" onClick={onCancel} disabled={saving}>
          Vazgeç
        </button>
      </div>
    </form>
  );
}
