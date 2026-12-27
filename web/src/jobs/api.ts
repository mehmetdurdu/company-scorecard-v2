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
  hasRevenuePlan: boolean;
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
  revenuePlan: RevenuePlan | null;
  version: number;
  canEdit: boolean;
  /** Owner and Finance, on an AKTİF job (spec 0004, Requirement 9). */
  canEditPlan: boolean;
};

/** Spec 0004: how the contract amount was spread over months. */
export type AllocationTemplate = 'OneTime' | 'EqualInstallments' | 'Manual';

/** A stored line; `overdue` (GECİKTİ) is the server's, with the organization's today (BR-5). */
export type RevenueLine = { period: string; amount: string; status: 'Pending'; overdue: boolean };

export type RevenuePlan = {
  template: AllocationTemplate;
  installments: number | null;
  firstPeriod: string | null;
  lines: RevenueLine[];
  total: string;
  updatedAt: string;
  updatedBy: string;
};

/** A line as the editor sends it: the amount is a decimal string, or the text as typed when it is not a number. */
export type PlanLineInput = { period: string; amount: string };

/** Template parameters: the server makes the lines (spec 0004, G1; AD-6). */
export type TemplateInput = {
  template: AllocationTemplate;
  installments: number | null;
  firstPeriod: string | null;
};

/**
 * The server's judgement of the editor's lines (AD-6): total, difference to the contract amount, the mismatch
 * message and line errors; `equal` — no line error and the total is the contract amount.
 */
export type RevenuePlanPreview = {
  lines: { period: string; amount: string }[];
  total: string;
  difference: string;
  equal: boolean;
  message: string | null;
  errors: Record<string, string[]>;
};

export type SavePlanInput = TemplateInput & { lines: PlanLineInput[] };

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

export const allocationTemplateLabels: Record<AllocationTemplate, string> = {
  OneTime: 'Tek seferlik',
  EqualInstallments: 'N eşit taksit',
  Manual: 'Elle',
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
  previewTemplate: (jobId: string, input: TemplateInput) =>
    sendJson<RevenuePlanPreview>('POST', `/api/jobs/${jobId}/revenue-plan/preview`, input),
  previewLines: (jobId: string, lines: PlanLineInput[]) =>
    sendJson<RevenuePlanPreview>('POST', `/api/jobs/${jobId}/revenue-plan/preview`, { lines }),
  savePlan: (job: JobDetail, input: SavePlanInput) =>
    sendJson<JobDetail>('PUT', `/api/jobs/${job.id}/revenue-plan`, { version: job.version, ...input }),
};
