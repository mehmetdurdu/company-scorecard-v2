import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { scorecardKey } from '../scorecard/useScorecard';
import { targetsApi, type SaveTargetsInput, type Targets } from './api';

/** `null` = the current year (the server's, in the organization's time zone). */
export const targetsKey = (year: number | null) => ['targets', year ?? 'current'] as const;

/** The targets screen reads fresh data on every visit (Requirement 10). */
export function useTargets(year: number | null) {
  return useQuery({ queryKey: targetsKey(year), queryFn: () => targetsApi.get(year), staleTime: 0 });
}

/** Saves the year on the version the screen shows; the screen then shows the server's answer, the scorecard follows. */
export function useSaveTargets(onSaved: (targets: Targets) => void) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (input: SaveTargetsInput) => targetsApi.save(input),
    onSuccess: async (targets) => {
      client.setQueryData(targetsKey(targets.year), targets);
      onSaved(targets);
      await client.invalidateQueries({ queryKey: scorecardKey });
    },
  });
}
