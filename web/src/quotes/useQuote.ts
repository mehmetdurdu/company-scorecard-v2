import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { scorecardKey } from '../scorecard/useScorecard';
import type { QuoteDetail } from './api';
import { quoteApi } from './api';
import { pipelineKey } from './usePipeline';

export const quoteKey = (id: string) => ['quote', id] as const;

export function useQuote(id: string | null) {
  return useQuery({
    queryKey: quoteKey(id ?? ''),
    queryFn: () => quoteApi.quote(id ?? ''),
    enabled: id !== null,
    staleTime: 0,
  });
}

/**
 * A write on a quote: on success the panel shows the server's answer and the list and the
 * scorecard card reload. Failures (409 conflict, 422 closed, 400 fields) stay on the mutation.
 * `onWritten` runs before the list reloads, so a caller can keep the quote in view (0002 M-1).
 */
export function useQuoteWrite<TInput>(
  write: (input: TInput) => Promise<QuoteDetail>,
  onWritten?: (quote: QuoteDetail) => void,
) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: write,
    onSuccess: async (quote) => {
      client.setQueryData(quoteKey(quote.id), quote);
      onWritten?.(quote);
      await Promise.all([
        client.invalidateQueries({ queryKey: pipelineKey }),
        client.invalidateQueries({ queryKey: scorecardKey }),
      ]);
    },
  });
}
