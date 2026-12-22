import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { pipelineKey } from '../quotes/usePipeline';
import { quoteKey } from '../quotes/useQuote';
import type { JobDetail } from './api';
import { jobApi } from './api';
import { jobsKey } from './useJobs';

export const jobKey = (id: string) => ['job', id] as const;

export function useJob(id: string | null) {
  return useQuery({
    queryKey: jobKey(id ?? ''),
    queryFn: () => jobApi.job(id ?? ''),
    enabled: id !== null,
    staleTime: 0,
  });
}

/**
 * A write that answers with a job: the panel shows the server's answer, the job list reloads, and
 * the source quote's panel too ("İş açıldı: İŞ-NNN"). `onWritten` runs before the list reloads, so a
 * caller can keep the job in view when the write takes it out of the filtered list.
 */
export function useJobWrite<TInput>(
  write: (input: TInput) => Promise<JobDetail>,
  onWritten?: (job: JobDetail) => void,
) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: write,
    onSuccess: async (job) => {
      client.setQueryData(jobKey(job.id), job);
      onWritten?.(job);
      await Promise.all([
        client.invalidateQueries({ queryKey: jobsKey }),
        client.invalidateQueries({ queryKey: pipelineKey }),
        ...(job.sourceQuoteId ? [client.invalidateQueries({ queryKey: quoteKey(job.sourceQuoteId) })] : []),
      ]);
    },
  });
}
