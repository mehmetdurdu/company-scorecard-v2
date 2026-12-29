import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { scorecardKey } from '../scorecard/useScorecard';
import { expenseApi, type ExpenseCategories, type ExpenseInput, type ExpenseRow } from './api';

/** `null` month = the current one (the server's, in the organization's time zone); `null` category = "Tümü". */
export const expensesKey = (month: string | null, categoryId: string | null) =>
  ['expenses', month ?? 'current', categoryId ?? 'all'] as const;

export const categoriesKey = ['expense-categories'] as const;

/** The expenses screen reads fresh data on every visit (Requirement 11). */
export function useExpenses(month: string | null, categoryId: string | null) {
  return useQuery({
    queryKey: expensesKey(month, categoryId),
    queryFn: () => expenseApi.list(month, categoryId),
    staleTime: 0,
    placeholderData: keepPreviousData, // a month or filter change keeps the page (and the focus), the list updates in place
  });
}

export function useExpenseCategories() {
  return useQuery({ queryKey: categoriesKey, queryFn: expenseApi.categories, staleTime: 0 });
}

/** After any expense write: the list, the categories' usage and the scorecard follow (Requirement 11). */
function useRefresh() {
  const client = useQueryClient();
  return async () => {
    await Promise.all([
      client.invalidateQueries({ queryKey: ['expenses'] }),
      client.invalidateQueries({ queryKey: categoriesKey }),
      client.invalidateQueries({ queryKey: scorecardKey }),
    ]);
  };
}

/** "Kaydet" in the form: a new expense, or an edit on the version the row shows. */
export function useSaveExpense(row: ExpenseRow | null, onSaved: (saved: ExpenseRow) => void) {
  const refresh = useRefresh();
  return useMutation({
    mutationFn: (input: ExpenseInput) => (row ? expenseApi.update(row, input) : expenseApi.add(input)),
    onSuccess: async (saved) => {
      await refresh();
      onSaved(saved);
    },
  });
}

export function useDeleteExpense(row: ExpenseRow, onDeleted: () => void) {
  const refresh = useRefresh();
  return useMutation({
    mutationFn: () => expenseApi.remove(row),
    onSuccess: async () => {
      await refresh();
      onDeleted();
    },
  });
}

/** A category write: the window shows the server's answer; the expense lists and the scorecard follow. */
export function useCategoryWrite<T>(write: (input: T) => Promise<ExpenseCategories>, onDone?: () => void) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: write,
    onSuccess: async (categories) => {
      client.setQueryData(categoriesKey, categories);
      onDone?.();
      await Promise.all([
        client.invalidateQueries({ queryKey: ['expenses'] }),
        client.invalidateQueries({ queryKey: scorecardKey }),
      ]);
    },
  });
}
