/**
 * A revenue-plan period is a month, "YYYY-MM" on the wire (spec 0004). Display and listing only: which
 * periods are allowed is the server's rule (Ocak 2000 … start + 120 months), this file makes no money math.
 */

export const monthNames = [
  'Ocak',
  'Şubat',
  'Mart',
  'Nisan',
  'Mayıs',
  'Haziran',
  'Temmuz',
  'Ağustos',
  'Eylül',
  'Ekim',
  'Kasım',
  'Aralık',
] as const;

/** The earliest period a plan line may have (spec 0004, Requirement 4). */
export const earliestPeriod = '2000-01';

/** How far after the start month a plan reaches, in months (spec 0004, Requirement 4). */
export const horizonMonths = 120;

const PERIOD = /^(\d{4})-(\d{2})$/;

/** "2026-10" → "Ekim 2026"; anything else comes back as it is. */
export function formatPeriod(period: string): string {
  const match = PERIOD.exec(period);
  const month = match ? Number(match[2]) : 0;
  return match && month >= 1 && month <= 12 ? `${monthNames[month - 1]} ${match[1]}` : period;
}

/** "2026-12-20" (a date) → "2026-12" (its month). */
export function periodOf(isoDate: string): string {
  return isoDate.slice(0, 7);
}

/** "2026-11" + 2 → "2027-01". */
export function addMonths(period: string, months: number): string {
  const match = PERIOD.exec(period);
  if (!match) return period;
  const index = Number(match[1]) * 12 + Number(match[2]) - 1 + months;
  const year = Math.floor(index / 12);
  return `${String(year).padStart(4, '0')}-${String((index % 12) + 1).padStart(2, '0')}`;
}

/** Every period from `first` to `last`, both included, in order. */
export function periodRange(first: string, last: string): string[] {
  const periods: string[] = [];
  for (let period = first; period <= last; period = addMonths(period, 1)) periods.push(period);
  return periods;
}

/** The periods a plan line of a job starting on `startDate` may take: Ocak 2000 … start month + 120. */
export function planPeriods(startDate: string): string[] {
  return periodRange(earliestPeriod, addMonths(periodOf(startDate), horizonMonths));
}
