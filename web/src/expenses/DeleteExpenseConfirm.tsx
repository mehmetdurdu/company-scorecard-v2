import { useEffect, useId, useRef } from 'react';
import { formatDate, formatTry } from '../format/money';
import { formatPeriod, periodOf } from '../format/period';
import type { ExpenseRow } from './api';
import { ExpenseBlock, expenseBlockOf } from './ExpenseForm';
import { useDeleteExpense } from './useExpenses';

type Props = {
  row: ExpenseRow;
  today: string;
  onDeleted: () => void;
  onCancel: () => void;
  onShowLatest: () => void;
};

/**
 * S-5: "Bu gider silinsin mi?" with the expense's date, category, description and amount. Deleting is for good (G3); a
 * month before the current one says it is written as a past-period correction (BR-12, G2). Escape and "Vazgeç" close it.
 */
export function DeleteExpenseConfirm({ row, today, onDeleted, onCancel, onShowLatest }: Props) {
  const id = useId();
  const remove = useDeleteExpense(row, onDeleted);
  const blocked = expenseBlockOf(remove.error) !== null;
  const first = useRef<HTMLButtonElement>(null);
  const month = periodOf(row.date);
  const ended = month < periodOf(today);
  useEffect(() => first.current?.focus(), []);

  return (
    <div
      className="panel confirm"
      role="alertdialog"
      aria-labelledby={`${id}-q`}
      aria-describedby={`${id}-d`}
      onKeyDown={(e) => {
        if (e.key === 'Escape' && !remove.isPending) onCancel();
      }}
    >
      <div id={`${id}-q`} className="form-title">
        Bu gider silinsin mi?
      </div>
      <p id={`${id}-d`} className="small">
        {formatDate(row.date)} · {row.categoryName} · {row.description} · <b>{formatTry(row.amount)}</b>
      </p>
      {ended && (
        <span className="expense-warn" role="note">
          Kapanmış ayı ({formatPeriod(month)}) değiştirir · geçmiş dönem düzeltmesi olarak kaydedilir
        </span>
      )}
      <ExpenseBlock error={remove.error} onShowLatest={onShowLatest} />
      <div className="actions">
        <button
          type="button"
          ref={first}
          className="btn-outline"
          onClick={onCancel}
          disabled={remove.isPending}
        >
          Vazgeç
        </button>
        <button
          type="button"
          className="btn-danger"
          disabled={remove.isPending || blocked}
          onClick={() => remove.mutate()}
        >
          {remove.isPending ? 'Siliniyor…' : 'Sil'}
        </button>
      </div>
    </div>
  );
}
