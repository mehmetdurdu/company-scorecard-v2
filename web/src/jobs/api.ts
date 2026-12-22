import { getJson, sendJson } from '../auth/apiClient';

export type JobStatus = 'Active' | 'Completed' | 'Cancelled';
export type JobAction = 'Complete' | 'Cancel';
export type JobStatusFilter = 'Active' | 'All' | 'Completed' | 'Cancelled';

export type JobListItem = {
  id: string;
  number: string;
  address: string;
  title: string;
  sourceQuoteId: string | null;
  sourceQuoteNumber: string | null;
  customerTitle: string;
  contractAmount: string;
  status: JobStatus;
  startDate: string;
};

/** The header line: all time, whatever the filter (spec 0003, G4). */
export type JobSummary = { activeTotal: string; active: number; completed: number; cancelled: number };

/** `today` is the organization's today: the forms' default start date. */
export type JobList = { summary: JobSummary; items: JobListItem[]; canOpen: boolean; today: string };

export type JobDetail = {
  id: string;
  number: string;
  address: string;
  title: string;
  customerId: string;
  customerTitle: string;
  contractAmount: string;
  startDate: string;
  status: JobStatus;
  sourceQuoteId: string | null;
  sourceQuoteNumber: string | null;
  openedBy: string;
  openedAt: string;
  closedOn: string | null;
  closedBy: string | null;
  cancelNote: string | null;
  hasRevenuePlan: boolean;
  version: number;
  canEdit: boolean;
};

export type OpenDirectJobInput = {
  customerId?: string;
  newCustomerTitle?: string;
  newCustomerContact?: string;
  title: string;
  amount: string;
  startDate: string;
};

export type OpenJobFromQuoteInput = { title: string; startDate: string };

export const jobStatusLabels: Record<JobStatus, string> = {
  Active: 'AKTİF',
  Completed: 'TAMAMLANDI',
  Cancelled: 'İPTAL',
};

export const jobApi = {
  list: (status: JobStatusFilter) => getJson<JobList>(`/api/jobs?status=${status}`),
  job: (id: string) => getJson<JobDetail>(`/api/jobs/${id}`),
  openDirect: (input: OpenDirectJobInput) => sendJson<JobDetail>('POST', '/api/jobs', input),
  openFromQuote: (quoteId: string, input: OpenJobFromQuoteInput) =>
    sendJson<JobDetail>('POST', `/api/quotes/${quoteId}/job`, input),
  transition: (job: JobDetail, action: JobAction, note?: string) =>
    sendJson<JobDetail>('POST', `/api/jobs/${job.id}/transitions`, {
      version: job.version,
      action,
      note: note?.trim() ? note : null,
    }),
};
