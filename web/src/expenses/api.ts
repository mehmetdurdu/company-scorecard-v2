import { apiFetch, getJson, sendJson } from '../auth/apiClient';

/** One expense row (spec 0007, S-1): amounts are decimal strings; `version` goes back with an edit or a delete. */
export type ExpenseRow = {
  id: string;
  version: number;
  date: string;
  categoryId: string;
  categoryName: string;
  description: string;
  amount: string;
};

export type CategoryChoice = { id: string; name: string };

/**
 * A month's expenses, newest first: the total and count are the server's (AD-6), `today` is the organization's (the
 * form's default date and upper bound), the month picker walks `earliestMonth` … `currentMonth` (G5).
 */
export type Expenses = {
  month: string;
  categoryId: string | null;
  today: string;
  earliestMonth: string;
  currentMonth: string;
  categories: CategoryChoice[];
  rows: ExpenseRow[];
  total: string;
  count: number;
};

/** A category in the "Kategoriler" window (S-6): `usage` 0 = it may be deleted. */
export type ExpenseCategory = { id: string; version: number; name: string; usage: number };

export type ExpenseCategories = { categories: ExpenseCategory[]; max: number };

/** The form's fields as typed: the amount as a decimal string, or the text as typed (the server names the error). */
export type ExpenseInput = {
  date: string | null;
  categoryId: string | null;
  description: string;
  amount: string | null;
};

const json = { 'Content-Type': 'application/json' };

/**
 * A DELETE with the version in its body (plan R5). `sendJson` takes POST/PUT only and always reads a body, so the
 * delete goes through `apiFetch` itself (plan A-8): an expense answers 204 (nothing read), a category 200 with its window.
 */
const sendDelete = (path: string, version: number) =>
  apiFetch(path, { method: 'DELETE', headers: json, body: JSON.stringify({ version }) });

export const expenseApi = {
  list: (month: string | null, categoryId: string | null) => {
    const query = new URLSearchParams();
    if (month !== null) query.set('month', month);
    if (categoryId !== null) query.set('categoryId', categoryId);
    const text = query.toString();
    return getJson<Expenses>(`/api/expenses${text ? `?${text}` : ''}`);
  },
  add: (input: ExpenseInput) => sendJson<ExpenseRow>('POST', '/api/expenses', input),
  update: (row: ExpenseRow, input: ExpenseInput) =>
    sendJson<ExpenseRow>('PUT', `/api/expenses/${row.id}`, { version: row.version, ...input }),
  remove: async (row: ExpenseRow) => {
    await sendDelete(`/api/expenses/${row.id}`, row.version);
  },
  categories: () => getJson<ExpenseCategories>('/api/expense-categories'),
  addCategory: (name: string) => sendJson<ExpenseCategories>('POST', '/api/expense-categories', { name }),
  renameCategory: (category: ExpenseCategory, name: string) =>
    sendJson<ExpenseCategories>('PUT', `/api/expense-categories/${category.id}`, {
      version: category.version,
      name,
    }),
  /** A category delete answers 200 with the window as it is now (plan A-8). */
  deleteCategory: async (category: ExpenseCategory) =>
    (await (
      await sendDelete(`/api/expense-categories/${category.id}`, category.version)
    ).json()) as ExpenseCategories,
};
