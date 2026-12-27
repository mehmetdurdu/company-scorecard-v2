import { useQuery } from '@tanstack/react-query';
import { ApiError } from '../auth/apiClient';
import { jobApi, type CollectInput, type JobDetail } from './api';
import { useJobWrite } from './useJob';

/** The organization's today, from the server (the same answer the job forms use): the form's default date. */
export function useOrganizationToday() {
  return useQuery({
    queryKey: ['jobs', 'today'],
    queryFn: async () => (await jobApi.list('Active')).today,
  }).data;
}

/** "Tahsilatı kaydet" on the version the panel shows; the panel then shows the server's answer (spec 0005). */
export function useCollect(job: JobDetail, onWritten?: (job: JobDetail) => void) {
  return useJobWrite(
    ({ lineId, ...input }: { lineId: string } & CollectInput) => jobApi.collectLine(job, lineId, input),
    onWritten,
  );
}

/** "Tahsilatı geri al" on the version the panel shows (spec 0005, Requirement 4). */
export function useUndoCollection(job: JobDetail, onWritten?: (job: JobDetail) => void) {
  return useJobWrite((lineId: string) => jobApi.undoCollection(job, lineId), onWritten);
}

/** Why a collection was not written at all (S-7, S-9, S-10): the form then offers only the way out. */
export function collectionBlockOf(error: unknown): 'conflict' | 'cancelled' | 'forbidden' | null {
  if (!(error instanceof ApiError)) return null;
  if (error.code === 'job/conflict') return 'conflict';
  if (error.code === 'job/cancelled') return 'cancelled';
  return error.status === 403 ? 'forbidden' : null;
}
