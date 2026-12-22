import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { quoteApi, type PipelineFilters } from './api';

export const pipelineKey = ['pipeline'] as const;

/** The pipeline is always fresh (docs/domain.md, Pipeline): no stale time, refetched on every visit. */
export function usePipeline(filters: PipelineFilters) {
  return useQuery({
    queryKey: [...pipelineKey, filters],
    queryFn: () => quoteApi.pipeline(filters),
    staleTime: 0,
    refetchOnMount: 'always',
    placeholderData: keepPreviousData, // a filter change keeps the page, the list updates in place
  });
}

export function useAssignableUsers() {
  return useQuery({ queryKey: ['assignable-users'], queryFn: quoteApi.assignableUsers });
}
