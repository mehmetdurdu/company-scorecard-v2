import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { jobApi, type JobStatusFilter } from './api';

export const jobsKey = ['jobs'] as const;

/** The job list is always fresh (spec 0003, Requirement 10): no stale time, refetched on every visit. */
export function useJobs(status: JobStatusFilter) {
  return useQuery({
    queryKey: [...jobsKey, status],
    queryFn: () => jobApi.list(status),
    staleTime: 0,
    refetchOnMount: 'always',
    placeholderData: keepPreviousData, // a filter change keeps the page, the list updates in place
  });
}
