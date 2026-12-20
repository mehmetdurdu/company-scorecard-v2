import { http, HttpResponse } from 'msw';
import { setupServer } from 'msw/node';
import type { Pipeline, PipelineItem, QuoteDetail } from '../quotes/api';
import type { Scorecard } from '../scorecard/useScorecard';

export const emptyScorecard: Scorecard = {
  organizationName: 'Boreas Mühendislik A.Ş.',
  userDisplayName: 'Selim Boreas',
  role: 'Owner',
  quarter: '2026 Q4',
  month: 12,
  heroCards: [
    { key: 'target-vs-actual', value: null },
    { key: 'open-pipeline', value: null },
    { key: 'month-income-minus-expense', value: null },
    { key: 'overdue-collections', value: null },
  ],
};

export const problem = (status: number, code: string, title: string, errors?: Record<string, string[]>) =>
  HttpResponse.json(
    { status, code, title, errors },
    { status, headers: { 'Content-Type': 'application/problem+json' } },
  );

export const token = (accessToken = 'access-1') =>
  HttpResponse.json({ accessToken, expiresAt: '2026-12-20T09:15:00Z' });

export const users = [
  { id: 'u-owner', displayName: 'Selim Boreas', role: 'Owner' },
  { id: 'u-sales', displayName: 'Aslı Demir', role: 'Sales' },
];

const item = (over: Partial<PipelineItem>): PipelineItem => ({
  id: 'q-1',
  number: 'TKF-2026-003',
  currentRevision: 'R2',
  title: 'Güneş santrali EPC',
  customerTitle: 'Kuzey Enerji A.Ş.',
  currentAmount: '1840000.00',
  status: 'InRevision',
  lossReason: null,
  ageDays: 25,
  expired: false,
  ownerUserId: 'u-owner',
  ownerName: 'Selim Boreas',
  ...over,
});

export const pipelineItems: PipelineItem[] = [
  item({}),
  item({
    id: 'q-2',
    number: 'TKF-2026-004',
    currentRevision: 'R0',
    title: 'Liman vinci bakım sözleşmesi',
    customerTitle: 'Marmara Liman İşletmeleri',
    currentAmount: '248000.00',
    status: 'Sent',
    ageDays: 12,
    ownerUserId: 'u-sales',
    ownerName: 'Aslı Demir',
  }),
  item({
    id: 'q-3',
    number: 'TKF-2026-005',
    currentRevision: 'R0',
    title: 'Arıtma tesisi otomasyon yazılımı',
    customerTitle: 'Vega Lojistik A.Ş.',
    currentAmount: '129750.50',
    status: 'Sent',
    ageDays: 40,
    expired: true,
    ownerUserId: 'u-sales',
    ownerName: 'Aslı Demir',
  }),
  item({
    id: 'q-4',
    number: 'TKF-2026-001',
    currentRevision: 'R1',
    title: 'Depo otomasyonu — Faz 1',
    customerTitle: 'Vega Lojistik A.Ş.',
    currentAmount: '380000.00',
    status: 'Won',
    ageDays: null,
  }),
  item({
    id: 'q-5',
    number: 'TKF-2026-002',
    currentRevision: 'R0',
    title: 'Soğuk hava deposu yenileme',
    customerTitle: 'Kuzey Gıda',
    currentAmount: '612500.00',
    status: 'Lost',
    lossReason: 'Price',
    ageDays: null,
  }),
];

export const pipeline: Pipeline = {
  quarter: '2026 Q4',
  openTotal: '2217750.50',
  openCount: 3,
  inRevisionCount: 1,
  wonCount: 1,
  lostCount: 1,
  winRateByCount: 50,
  winRateByAmount: 38,
  items: pipelineItems.slice(0, 3),
};

export const quoteDetail = (over: Partial<QuoteDetail> = {}): QuoteDetail => ({
  id: 'q-1',
  number: 'TKF-2026-003',
  title: 'Güneş santrali EPC',
  customerId: 'c-1',
  customerTitle: 'Kuzey Enerji A.Ş.',
  ownerUserId: 'u-owner',
  ownerName: 'Selim Boreas',
  validUntil: '2027-01-04',
  expired: false,
  status: 'InRevision',
  lossReason: null,
  currentAmount: '1840000.00',
  currentRevision: 'R2',
  version: 7,
  canEdit: true,
  canReassign: true,
  revisions: [
    {
      label: 'R0',
      amount: '1920000.00',
      scopeNote: 'İlk teklif.',
      createdOn: '2026-11-25',
      createdBy: 'Selim Boreas',
    },
    {
      label: 'R1',
      amount: '1860000.00',
      scopeNote: 'İndirim',
      createdOn: '2026-11-26',
      createdBy: 'Selim Boreas',
    },
    {
      label: 'R2',
      amount: '1840000.00',
      scopeNote: 'Ödeme 3 taksit',
      createdOn: '2026-11-26',
      createdBy: 'Selim Boreas',
    },
  ],
  ...over,
});

/** Default world: no session cookie; a valid sign-in works; the scorecard is empty. */
export const handlers = [
  http.post('*/api/auth/refresh', () => problem(401, 'auth/session-expired', 'Oturumunuzun süresi doldu.')),
  http.post('*/api/auth/login', () => token()),
  http.post('*/api/auth/logout', () => new HttpResponse(null, { status: 204 })),
  http.get('*/api/scorecard', ({ request }) =>
    request.headers.get('Authorization')
      ? HttpResponse.json(emptyScorecard)
      : problem(401, 'unauthorized', 'Giriş gerekli.'),
  ),
  http.get('*/api/quotes', () => HttpResponse.json(pipeline)),
  http.get('*/api/quotes/:id', ({ params }) => HttpResponse.json(quoteDetail({ id: String(params.id) }))),
  http.get('*/api/users/assignable', () => HttpResponse.json(users)),
  http.get('*/api/customers', () => HttpResponse.json({ options: [], exactMatch: null })),
];

export const server = setupServer(...handlers);
