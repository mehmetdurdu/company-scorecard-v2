import { useRef, useState } from 'react';
import { ApiError } from '../auth/apiClient';
import { formatDate, formatTry } from '../format/money';
import { locative } from '../format/locative';
import { addMonths, formatPeriod, monthNames, periodOf } from '../format/period';
import type { ExpenseRow, Expenses } from './api';
import { CategoriesDialog } from './CategoriesDialog';
import { DeleteExpenseConfirm } from './DeleteExpenseConfirm';
import { ExpenseForm } from './ExpenseForm';
import { useExpenses } from './useExpenses';

/** What the side panel shows: one window at a time (S-3, S-5, S-6). */
type Panel =
  | { kind: 'add' }
  | { kind: 'edit'; row: ExpenseRow }
  | { kind: 'delete'; row: ExpenseRow }
  | { kind: 'categories' };

export function ExpensesLoading() {
  return (
    <main className="page" aria-busy="true">
      <span className="visually-hidden" role="status">
        Giderler yükleniyor…
      </span>
      <div className="skeleton skeleton-title" />
      {[0, 1, 2, 3].map((i) => (
        <div key={i} className="skeleton skeleton-row" data-testid="skeleton-row" />
      ))}
    </main>
  );
}

export function ExpensesFailure({ retrying, onRetry }: { retrying: boolean; onRetry: () => void }) {
  return (
    <main className="page">
      <section className="panel failure" role="alert">
        <h2 className="failure-title">Giderler yüklenemedi</h2>
        <p className="muted">Bağlantınızı kontrol edip tekrar deneyin.</p>
        <button type="button" className="btn-primary" disabled={retrying} onClick={onRetry}>
          Tekrar dene
        </button>
      </section>
    </main>
  );
}

/** "Aralık 2026" → "Aralık 2026'da" (plan A-4): the year carries the suffix. */
const inMonth = (month: string) => {
  const [name, year = ''] = formatPeriod(month).split(' ');
  return `${name} ${locative(year)}`;
};

const monthName = (month: string) => monthNames[Number(month.slice(5, 7)) - 1] ?? month;

/**
 * S-1 / S-2 header: the month picker walks Ocak 2000 … the current month (G5); nothing after it. It shows the month asked
 * for, not the list on screen: while the next month loads (the previous list stays, plan A-10), a second press goes on.
 */
function MonthPicker({
  month,
  data,
  onChoose,
}: {
  month: string;
  data: Expenses;
  onChoose: (month: string) => void;
}) {
  const previous = addMonths(month, -1);
  const next = addMonths(month, 1);
  const first = month <= data.earliestMonth;
  const last = month >= data.currentMonth;
  return (
    <div className="month-nav" role="group" aria-label="Ay">
      <button
        type="button"
        disabled={first}
        aria-label={first ? 'Önceki ay yok: Ocak 2000' : `Önceki ay: ${formatPeriod(previous)}`}
        onClick={() => onChoose(previous)}
      >
        ‹
      </button>
      <span className="month-nav-label" aria-live="polite">
        {formatPeriod(month)}
      </span>
      <button
        type="button"
        disabled={last}
        aria-label={last ? 'Sonraki ay yok: içinde bulunulan ay' : `Sonraki ay: ${formatPeriod(next)}`}
        onClick={() => onChoose(next)}
      >
        ›
      </button>
    </div>
  );
}

/**
 * Giderler (spec 0007, S-1…S-7; Owner and Finance — the router keeps the others out, S-8): a month's expenses, newest
 * first, with the month's total and count — the server's figures (AD-6). Add, edit, delete and the categories open in
 * the panel beside the list; closing one gives the focus back to the button that opened it.
 */
export function ExpensesPage() {
  const [month, setMonth] = useState<string | null>(null);
  const [categoryId, setCategoryId] = useState<string | null>(null);
  const [open, setOpen] = useState<Panel | null>(null);
  const opener = useRef<HTMLElement | null>(null);
  const addButton = useRef<HTMLButtonElement>(null);
  const { data, error, isPending, isError, isFetching, refetch } = useExpenses(month, categoryId);

  /** The filtered category was deleted (here or by someone else): the list goes back to "Tümü", not to a failure. */
  const filterGone =
    categoryId !== null && error instanceof ApiError && error.code === 'expense-category/not-found';
  if (filterGone) setCategoryId(null);

  if (isPending || filterGone) return <ExpensesLoading />;
  if (isError) return <ExpensesFailure retrying={isFetching} onRetry={() => void refetch()} />;

  const show = (next: Panel, trigger: HTMLElement) => {
    opener.current = trigger;
    setOpen(next);
  };

  /** The focus goes back to the opener; if it is gone (a deleted row, another month), to "+ Gider ekle". */
  const close = () => {
    setOpen(null);
    setTimeout(() => {
      const target = opener.current;
      (target?.isConnected ? target : addButton.current)?.focus();
    }, 0);
  };

  const showLatest = () => {
    setOpen(null);
    void refetch();
    setTimeout(() => addButton.current?.focus(), 0);
  };

  /** A save dated in another month shows that month, so the new figure is in view. */
  const saved = (row: ExpenseRow) => {
    if (periodOf(row.date) !== data.month) setMonth(periodOf(row.date));
    close();
  };

  const chooseMonth = (chosen: string) => {
    setOpen(null);
    setMonth(chosen);
  };

  const filter = data.categories.find((c) => c.id === data.categoryId) ?? null;
  const totalLabel = filter
    ? `${formatPeriod(data.month)} · ${filter.name} toplamı`
    : `${formatPeriod(data.month)} toplamı`;

  const panel =
    open === null ? null : open.kind === 'categories' ? (
      <CategoriesDialog onClose={close} />
    ) : open.kind === 'delete' ? (
      <DeleteExpenseConfirm
        key={open.row.id}
        row={open.row}
        today={data.today}
        onDeleted={close}
        onCancel={close}
        onShowLatest={showLatest}
      />
    ) : (
      <ExpenseForm
        key={open.kind === 'edit' ? open.row.id : 'new'}
        row={open.kind === 'edit' ? open.row : null}
        categories={data.categories}
        today={data.today}
        onSaved={saved}
        onCancel={close}
        onShowLatest={showLatest}
      />
    );

  return (
    <main className="page page-wide">
      <div className="page-head expenses-head">
        <div>
          <h1>Giderler</h1>
          <p className="muted tiny">KDV hariç · ay, gider tarihine göre</p>
        </div>
        <div className="actions">
          <button
            type="button"
            className="btn-outline"
            onClick={(e) => show({ kind: 'categories' }, e.currentTarget)}
          >
            Kategoriler
          </button>
          <button
            type="button"
            ref={addButton}
            className="btn-primary btn-sm"
            onClick={(e) => show({ kind: 'add' }, e.currentTarget)}
          >
            + Gider ekle
          </button>
        </div>
      </div>

      <div className="expenses-tools">
        <MonthPicker month={month ?? data.month} data={data} onChoose={chooseMonth} />
        <label className="filter">
          Kategori
          <select
            value={categoryId ?? ''}
            onChange={(e) => {
              setOpen(null);
              setCategoryId(e.target.value === '' ? null : e.target.value);
            }}
          >
            <option value="">Tümü</option>
            {data.categories.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
              </option>
            ))}
          </select>
        </label>
      </div>

      <div className={`expenses-layout${panel ? '' : ' expenses-layout-alone'}`}>
        {data.rows.length === 0 ? (
          <section className="panel expenses-empty">
            <div>
              <b>
                {inMonth(data.month)} {filter ? `${filter.name} gideri yok.` : 'gider yok.'}
              </b>
              <div className="muted tiny">
                Toplam ₺0. Bu aya gider eklemek için tarihi {monthName(data.month)} içinde seçin.
              </div>
            </div>
            <button
              type="button"
              className="btn-primary btn-sm"
              onClick={(e) => show({ kind: 'add' }, e.currentTarget)}
            >
              + Gider ekle
            </button>
          </section>
        ) : (
          <section
            className="table-panel expenses-table-box"
            aria-label={`${formatPeriod(data.month)} giderleri`}
          >
            <table className="expenses-table">
              <thead>
                <tr>
                  <th scope="col">TARİH</th>
                  <th scope="col">KATEGORİ</th>
                  <th scope="col">AÇIKLAMA</th>
                  <th scope="col" className="num">
                    TUTAR
                  </th>
                  <th scope="col">
                    <span className="visually-hidden">İşlemler</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {data.rows.map((row) => (
                  <tr key={row.id}>
                    <td className="expense-date">{formatDate(row.date)}</td>
                    <td>
                      <span className="category-chip">{row.categoryName}</span>
                    </td>
                    <td className="expense-description">{row.description}</td>
                    <td className="num">{formatTry(row.amount)}</td>
                    <td className="num expense-actions">
                      <button
                        type="button"
                        className="btn-text"
                        aria-label={`${row.description} giderini düzenle`}
                        onClick={(e) => show({ kind: 'edit', row }, e.currentTarget)}
                      >
                        Düzenle
                      </button>
                      <button
                        type="button"
                        className="btn-text btn-text-danger"
                        aria-label={`${row.description} giderini sil`}
                        onClick={(e) => show({ kind: 'delete', row }, e.currentTarget)}
                      >
                        Sil
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
              <tfoot>
                <tr>
                  <th scope="row" colSpan={3}>
                    {totalLabel} <span className="muted">· {data.count} gider</span>
                  </th>
                  <td className="num">{formatTry(data.total)}</td>
                  <td />
                </tr>
              </tfoot>
            </table>
          </section>
        )}
        {panel}
      </div>
    </main>
  );
}
