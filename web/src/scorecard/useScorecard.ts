import { useQuery } from '@tanstack/react-query';
import { getJson } from '../auth/apiClient';

export type Role = 'Owner' | 'Sales' | 'Finance' | 'Viewer';

/** value: decimal string or null ("Henüz veri yok"); open-pipeline also carries count and subCount (S-12). */
export type HeroCard = { key: string; value: string | null; count?: number | null; subCount?: number | null };

export type Scorecard = {
  organizationName: string;
  userDisplayName: string;
  role: Role;
  quarter: string;
  /** 1–12, today's month in the organization's time zone. */
  month: number;
  heroCards: HeroCard[];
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

export const scorecardKey = ['scorecard'] as const;

export function useScorecard() {
  return useQuery({ queryKey: scorecardKey, queryFn: () => getJson<Scorecard>('/api/scorecard') });
}
