import { useQuery } from '@tanstack/react-query';
import { getJson } from '../auth/apiClient';

export type Role = 'Owner' | 'Sales' | 'Finance' | 'Viewer';

export type HeroCard = { key: string; value: string | null };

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

export const scorecardKey = ['scorecard'] as const;

export function useScorecard() {
  return useQuery({ queryKey: scorecardKey, queryFn: () => getJson<Scorecard>('/api/scorecard') });
}
