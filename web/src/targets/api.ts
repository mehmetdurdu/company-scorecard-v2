import { getJson, sendJson } from '../auth/apiClient';

/** One month row (spec 0006, S-1): amounts are decimal strings; `target` null = no target (₺0 is a target). */
export type TargetMonth = {
  month: number;
  period: string;
  target: string | null;
  /** The same month of last year: its collected lines (Requirement 6), read-only. */
  lastYearActual: string;
  /** Changed at least once after its first entry (G1): the "değişti" mark opens the history. */
  changed: boolean;
};

/** One quarter row (Requirement 4; BR-7): every figure is the server's (AD-6). */
export type TargetQuarter = {
  quarter: number;
  period: string;
  manual: string | null;
  monthsTotal: string | null;
  target: string | null;
  /** Manual − months' total, only when both exist and differ: the warning shows then. */
  difference: string | null;
  changed: boolean;
};

/** One history entry (S-4): old → new (null = no target), who, when, past-period correction. */
export type TargetHistoryEntry = {
  id: string;
  period: string;
  old: string | null;
  new: string | null;
  actor: string;
  at: string;
  pastPeriodCorrection: boolean;
};

export type Targets = {
  year: number;
  /** Sent back with the save (Requirement 11); 0 while the year has no targets. */
  version: number;
  /** The years a target may be set for: previous, current, next. */
  years: number[];
  months: TargetMonth[];
  quarters: TargetQuarter[];
  yearTarget: string | null;
  /** Every period's entries, newest first. */
  history: TargetHistoryEntry[];
};

/**
 * "Hedefleri kaydet" (plan A-2): an empty field → null (no target); a filled one → the number it reads as, or the
 * text as typed, so the server names the field error.
 */
export type SaveTargetsInput = {
  year: number;
  version: number;
  months: (string | null)[];
  quarters: (string | null)[];
};

export const targetsApi = {
  get: (year: number | null) =>
    getJson<Targets>(year === null ? '/api/targets' : `/api/targets?year=${year}`),
  save: (input: SaveTargetsInput) => sendJson<Targets>('PUT', '/api/targets', input),
};
