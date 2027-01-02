import { useQuery } from '@tanstack/react-query';
import { getJson } from '../auth/apiClient';

export type Role = 'Owner' | 'Sales' | 'Finance' | 'Viewer';

/**
 * value: decimal string or null ("Henüz veri yok"); open-pipeline also carries count and subCount (S-12). Spec 0006:
 * target-vs-actual's value is the quarter's actual, with its target (null = none), percent (null for ₺0 or none) and
 * monthsTotal (a manual target that differs from it); overdue-collections' count is lines, subCount jobs.
 */
export type HeroCard = {
  key: string;
  value: string | null;
  count?: number | null;
  subCount?: number | null;
  target?: string | null;
  percent?: number | null;
  monthsTotal?: string | null;
  /** Spec 0007: month-income-minus-expense's value is income − expense, its count the month's expenses. */
  income?: string | null;
  expense?: string | null;
};

/** One category of this month's expenses (spec 0007, Requirement 9): the share is floored, below 1 % says "<%1". */
export type ExpenseShare = { category: string; amount: string; percent: number; belowOne: boolean };

export type Scorecard = {
  organizationName: string;
  userDisplayName: string;
  role: Role;
  quarter: string;
  /** 1–12, today's month in the organization's time zone. */
  month: number;
  heroCards: HeroCard[];
  /** This month's expenses by category, largest first (spec 0007); empty when the month has none. */
  expenseBreakdown: ExpenseShare[];
};

export const roleLabels: Record<Role, string> = {
  Owner: 'Sahip',
  Sales: 'Satış',
  Finance: 'Finans',
  Viewer: 'Görüntüleyici',
};

export const canSeePipeline = (role: Role) => role !== 'Viewer';

/** İş ve Gelir Planı: Owner, Sales and Finance read it (spec 0003, Requirement 12). */
export const canSeeJobs = (role: Role) => role !== 'Viewer';

/** Hedefler: only the Owner sees and writes targets (spec 0006, Requirement 12; S1). */
export const canSeeTargets = (role: Role) => role === 'Owner';

/** Giderler: Owner and Finance read and write expenses (spec 0007, Requirement 13). */
export const canSeeExpenses = (role: Role) => role === 'Owner' || role === 'Finance';

export const scorecardKey = ['scorecard'] as const;

export function useScorecard() {
  return useQuery({ queryKey: scorecardKey, queryFn: () => getJson<Scorecard>('/api/scorecard') });
}
