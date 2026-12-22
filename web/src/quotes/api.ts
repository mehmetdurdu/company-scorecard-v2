import { getJson, sendJson } from '../auth/apiClient';
import type { Role } from '../scorecard/useScorecard';

export type QuoteStatus = 'Draft' | 'Sent' | 'InRevision' | 'Won' | 'Lost' | 'Abandoned';
export type LossReason = 'Price' | 'Competitor' | 'Timing' | 'Other';
export type QuoteAction = 'Send' | 'StartRevision' | 'Win' | 'Lose' | 'Abandon';
export type StatusFilter = 'Open' | 'All' | QuoteStatus;

export type PipelineItem = {
  id: string;
  number: string;
  currentRevision: string;
  title: string;
  customerTitle: string;
  currentAmount: string;
  status: QuoteStatus;
  lossReason: LossReason | null;
  ageDays: number | null;
  expired: boolean;
  ownerUserId: string;
  ownerName: string;
  /** A won quote with a job opened from it (spec 0003, Req. 11): no longer "iş bekliyor". */
  hasJob: boolean;
};

export type Pipeline = {
  quarter: string;
  openTotal: string;
  openCount: number;
  inRevisionCount: number;
  wonCount: number;
  lostCount: number;
  winRateByCount: number | null;
  winRateByAmount: number | null;
  items: PipelineItem[];
};

export type QuoteRevision = {
  label: string;
  amount: string;
  scopeNote: string | null;
  createdOn: string;
  createdBy: string;
};

/** The job a won quote became (spec 0003): "İş açıldı: İŞ-NNN". */
export type QuoteJob = { id: string; number: string; address: string };

export type QuoteDetail = {
  id: string;
  number: string;
  title: string;
  customerId: string;
  customerTitle: string;
  ownerUserId: string;
  ownerName: string;
  validUntil: string;
  expired: boolean;
  status: QuoteStatus;
  lossReason: LossReason | null;
  currentAmount: string;
  currentRevision: string;
  version: number;
  canEdit: boolean;
  canReassign: boolean;
  revisions: QuoteRevision[];
  job: QuoteJob | null;
  /** "İş aç" is offered: a won quote with no job yet, for the Owner. */
  canOpenJob: boolean;
};

export type CustomerOption = { id: string; title: string; quoteCount: number };
export type CustomerSearch = { options: CustomerOption[]; exactMatch: CustomerOption | null };
export type AssignableUser = { id: string; displayName: string; role: Role };

export type PipelineFilters = { status: StatusFilter; quarter: string | null; owner: string | null };

export type OpenQuoteInput = {
  customerId?: string;
  newCustomerTitle?: string;
  newCustomerContact?: string;
  title: string;
  amount: string;
  scopeNote?: string;
  validUntil?: string;
  ownerUserId?: string;
};

export const statusLabels: Record<QuoteStatus, string> = {
  Draft: 'TASLAK',
  Sent: 'GÖNDERİLDİ',
  InRevision: 'REVİZYONDA',
  Won: 'KAZANILDI',
  Lost: 'KAYBEDİLDİ',
  Abandoned: 'VAZGEÇİLDİ',
};

export const lossReasonLabels: Record<LossReason, string> = {
  Price: 'Fiyat',
  Competitor: 'Rakip',
  Timing: 'Zamanlama',
  Other: 'Diğer',
};

export const isOpen = (status: QuoteStatus) =>
  status === 'Draft' || status === 'Sent' || status === 'InRevision';

/** "2026 Q4" → query string parts; null keeps the server's default (today's quarter). */
function pipelineQuery({ status, quarter, owner }: PipelineFilters) {
  const params = new URLSearchParams({ status });
  if (quarter) {
    const [year = '', q = ''] = quarter.split(' Q');
    params.set('year', year);
    params.set('quarter', q);
  }
  if (owner) params.set('owner', owner);
  return params.toString();
}

export const quoteApi = {
  pipeline: (filters: PipelineFilters) => getJson<Pipeline>(`/api/quotes?${pipelineQuery(filters)}`),
  quote: (id: string) => getJson<QuoteDetail>(`/api/quotes/${id}`),
  customers: (q: string) => getJson<CustomerSearch>(`/api/customers?q=${encodeURIComponent(q)}`),
  assignableUsers: () => getJson<AssignableUser[]>('/api/users/assignable'),
  open: (input: OpenQuoteInput) => sendJson<QuoteDetail>('POST', '/api/quotes', input),
  revise: (quote: QuoteDetail, amount: string, scopeNote: string) =>
    sendJson<QuoteDetail>('POST', `/api/quotes/${quote.id}/revisions`, {
      version: quote.version,
      amount,
      scopeNote: scopeNote || null,
    }),
  transition: (quote: QuoteDetail, action: QuoteAction, lossReason?: LossReason) =>
    sendJson<QuoteDetail>('POST', `/api/quotes/${quote.id}/transitions`, {
      version: quote.version,
      action,
      lossReason: lossReason ?? null,
    }),
  reassign: (quote: QuoteDetail, ownerUserId: string) =>
    sendJson<QuoteDetail>('PUT', `/api/quotes/${quote.id}/owner`, { version: quote.version, ownerUserId }),
};
