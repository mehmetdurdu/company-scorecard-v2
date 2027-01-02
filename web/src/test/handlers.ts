import { http, HttpResponse } from 'msw';
import { setupServer } from 'msw/node';
import type { ExpenseCategories, ExpenseRow, Expenses } from '../expenses/api';
import type { JobDetail, JobList, JobListItem, RevenueLine, RevenuePlan } from '../jobs/api';
import type { Pipeline, PipelineItem, QuoteDetail } from '../quotes/api';
import type { Scorecard } from '../scorecard/useScorecard';
import type { Targets } from '../targets/api';

export const emptyScorecard: Scorecard = {
  organizationName: 'Boreas Mühendislik A.Ş.',
  userDisplayName: 'Selim Boreas',
  role: 'Owner',
  quarter: '2026 Q4',
  month: 12,
  heroCards: [
    { key: 'target-vs-actual', value: null },
    { key: 'open-pipeline', value: null },
    // Spec 0007: the card is always filled (plan R1 a, b): ₺0 − ₺0, no expense this month.
    { key: 'month-income-minus-expense', value: '0.00', count: 0, income: '0.00', expense: '0.00' },
    { key: 'overdue-collections', value: null },
  ],
  expenseBreakdown: [],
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
  hasJob: false,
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
  job: null,
  canOpenJob: false,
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

const jobItem = (over: Partial<JobListItem>): JobListItem => ({
  id: 'j-4',
  number: 'İŞ-004',
  address: 'IS-004',
  title: 'Bakım ve işletme sözleşmesi 2027',
  sourceQuoteId: null,
  sourceQuoteNumber: null,
  customerTitle: 'Vega Lojistik A.Ş.',
  contractAmount: '240000.00',
  status: 'Active',
  startDate: '2026-11-20',
  hasRevenuePlan: false,
  ...over,
});

/** The seeded Boreas jobs, every filter's rows (spec 0003, Requirement 16). */
export const jobItems: JobListItem[] = [
  jobItem({}),
  jobItem({
    id: 'j-1',
    number: 'İŞ-001',
    address: 'IS-001',
    title: 'Fabrika enerji izleme sistemi',
    sourceQuoteId: 'q-7',
    sourceQuoteNumber: 'TKF-2025-001',
    customerTitle: 'Atlas Tekstil A.Ş.',
    contractAmount: '215000.00',
    startDate: '2025-12-20',
    hasRevenuePlan: true,
  }),
  jobItem({
    id: 'j-3',
    number: 'İŞ-003',
    address: 'IS-003',
    title: 'Depo raf sistemi montajı',
    customerTitle: 'Marmara Liman İşletmeleri',
    contractAmount: '58000.00',
    status: 'Cancelled',
    startDate: '2026-10-21',
  }),
  jobItem({
    id: 'j-2',
    number: 'İŞ-002',
    address: 'IS-002',
    title: 'Kazan dairesi revizyonu',
    customerTitle: 'Kuzey Gıda San. Tic. A.Ş.',
    contractAmount: '74500.50',
    status: 'Completed',
    startDate: '2026-08-22',
    hasRevenuePlan: true,
  }),
];

export const jobList = (over: Partial<JobList> = {}): JobList => ({
  summary: { activeTotal: '455000.00', active: 2, completed: 1, cancelled: 1 },
  items: jobItems.slice(0, 2),
  canOpen: true,
  today: '2026-12-20',
  ...over,
});

export const jobDetail = (over: Partial<JobDetail> = {}): JobDetail => ({
  id: 'j-4',
  number: 'İŞ-004',
  address: 'IS-004',
  title: 'Bakım ve işletme sözleşmesi 2027',
  customerId: 'c-vega',
  customerTitle: 'Vega Lojistik A.Ş.',
  contractAmount: '240000.00',
  startDate: '2026-11-20',
  status: 'Active',
  sourceQuoteId: null,
  sourceQuoteNumber: null,
  openedBy: 'Selim Boreas',
  openedAt: '2026-11-15T09:00:00Z',
  closedOn: null,
  closedBy: null,
  cancelNote: null,
  hasRevenuePlan: false,
  revenuePlan: null,
  version: 11,
  canEdit: true,
  canEditPlan: true,
  canCollect: false,
  ...over,
});

/** A 3-installment plan of ₺285.000 from Kasım 2026: November is GECİKTİ on 2026-12-20 (spec 0004, S-1). */
export const samplePlan = (over: Partial<RevenuePlan> = {}): RevenuePlan => ({
  template: 'EqualInstallments',
  installments: 3,
  firstPeriod: '2026-11',
  lines: [
    {
      id: 'l-1',
      period: '2026-11',
      amount: '95000.00',
      status: 'Pending',
      overdue: true,
      collectedOn: null,
      note: null,
    },
    {
      id: 'l-2',
      period: '2026-12',
      amount: '95000.00',
      status: 'Pending',
      overdue: false,
      collectedOn: null,
      note: null,
    },
    {
      id: 'l-3',
      period: '2027-01',
      amount: '95000.00',
      status: 'Pending',
      overdue: false,
      collectedOn: null,
      note: null,
    },
  ],
  total: '285000.00',
  updatedAt: '2026-12-20T09:00:00Z',
  updatedBy: 'Murat Kaya',
  collected: '0.00',
  overdue: '95000.00',
  remaining: '285000.00',
  ...over,
});

/** A plan line (spec 0005): pending unless a collection date is given. */
export const planLine = (over: Partial<RevenueLine> = {}): RevenueLine => ({
  id: 'l-x',
  period: '2026-12',
  amount: '95000.00',
  status: over.collectedOn ? 'Collected' : 'Pending',
  overdue: false,
  collectedOn: null,
  note: null,
  ...over,
});

/** The list for a status filter, from the seeded rows. */
export const jobListFor = (status: string | null, over: Partial<JobList> = {}) =>
  jobList({
    items: jobItems.filter((j) =>
      status === 'All' ? true : j.status === (status === null ? 'Active' : status),
    ),
    ...over,
  });

/**
 * Boreas' 2026 targets as seeded on 20.12.2026 (spec 0006, G6): ₺80.000 a month, November corrected to ₺70.000, Q4
 * manual ₺240.000 (months' total ₺230.000, fark ₺10.000); December's last-year actual ₺71.666,66.
 */
export const sampleTargets = (over: Partial<Targets> = {}): Targets => {
  const year = over.year ?? 2026;
  const months = Array.from({ length: 12 }, (_, i) => ({
    month: i + 1,
    period: `${year}-${String(i + 1).padStart(2, '0')}`,
    target: i === 10 ? '70000.00' : '80000.00',
    lastYearActual: i === 11 ? '71666.66' : '0.00',
    changed: i === 10,
  }));
  const quarters = [1, 2, 3, 4].map((q) => ({
    quarter: q,
    period: `${year}-Q${q}`,
    manual: q === 4 ? '240000.00' : null,
    monthsTotal: q === 4 ? '230000.00' : '240000.00',
    target: '240000.00',
    difference: q === 4 ? '10000.00' : null,
    changed: false,
  }));
  return {
    year,
    version: 5,
    years: [2025, 2026, 2027],
    months,
    quarters,
    yearTarget: '960000.00',
    history: [
      {
        id: 'h-3',
        period: `${year}-11`,
        old: '80000.00',
        new: '70000.00',
        actor: 'Selim Boreas',
        at: '2026-12-20T11:05:00Z',
        pastPeriodCorrection: true,
      },
      {
        id: 'h-2',
        period: `${year}-12`,
        old: null,
        new: '80000.00',
        actor: 'Selim Boreas',
        at: '2026-12-19T09:00:00Z',
        pastPeriodCorrection: false,
      },
      {
        id: 'h-1',
        period: `${year}-11`,
        old: null,
        new: '80000.00',
        actor: 'Selim Boreas',
        at: '2026-12-19T09:00:00Z',
        pastPeriodCorrection: false,
      },
    ],
    ...over,
  };
};

/** A year with no target yet (version 0). */
export const emptyTargets = (year: number): Targets => ({
  ...sampleTargets({ year }),
  version: 0,
  months: sampleTargets({ year }).months.map((m) => ({ ...m, target: null, changed: false })),
  quarters: sampleTargets({ year }).quarters.map((q) => ({
    ...q,
    manual: null,
    monthsTotal: null,
    target: null,
    difference: null,
  })),
  yearTarget: null,
  history: [],
});

/** Spec 0007: Boreas's December 2026 (seed figures), newest first; the categories of the demo seed. */
export const expenseCategoryChoices = [
  { id: 'cat-kira', name: 'Kira' },
  { id: 'cat-maas', name: 'Maaş' },
  { id: 'cat-yazilim', name: 'Yazılım' },
  { id: 'cat-pazarlama', name: 'Pazarlama' },
  { id: 'cat-ofis', name: 'Ofis' },
  { id: 'cat-diger', name: 'Diğer' },
];

export const expenseRow = (over: Partial<ExpenseRow> = {}): ExpenseRow => ({
  id: 'e-kira',
  version: 1,
  date: '2026-12-01',
  categoryId: 'cat-kira',
  categoryName: 'Kira',
  description: 'Ofis kirası',
  amount: '35000.00',
  ...over,
});

export const decemberRows: ExpenseRow[] = [
  expenseRow({
    id: 'e-pazarlama',
    date: '2026-12-20',
    categoryId: 'cat-pazarlama',
    categoryName: 'Pazarlama',
    description: 'Reklam kampanyası',
    amount: '8000.00',
  }),
  expenseRow({
    id: 'e-ofis',
    date: '2026-12-20',
    categoryId: 'cat-ofis',
    categoryName: 'Ofis',
    description: 'Ofis malzemeleri',
    amount: '1180.00',
  }),
  expenseRow({
    id: 'e-yazilim',
    date: '2026-12-20',
    categoryId: 'cat-yazilim',
    categoryName: 'Yazılım',
    description: 'Yazılım abonelikleri',
    amount: '4250.50',
  }),
  expenseRow({
    id: 'e-maas',
    date: '2026-12-05',
    categoryId: 'cat-maas',
    categoryName: 'Maaş',
    description: 'Maaşlar',
    amount: '120000.00',
  }),
  expenseRow({}),
];

export const expensesOf = (over: Partial<Expenses> = {}): Expenses => ({
  month: '2026-12',
  categoryId: null,
  today: '2026-12-20',
  earliestMonth: '2000-01',
  currentMonth: '2026-12',
  categories: expenseCategoryChoices,
  rows: decemberRows,
  total: '168430.50',
  count: 5,
  ...over,
});

export const expenseCategories = (over: Partial<ExpenseCategories> = {}): ExpenseCategories => ({
  categories: [
    { id: 'cat-diger', version: 1, name: 'Diğer', usage: 0 },
    { id: 'cat-kira', version: 1, name: 'Kira', usage: 3 },
    { id: 'cat-maas', version: 1, name: 'Maaş', usage: 3 },
    { id: 'cat-ofis', version: 1, name: 'Ofis', usage: 1 },
    { id: 'cat-pazarlama', version: 1, name: 'Pazarlama', usage: 1 },
    { id: 'cat-yazilim', version: 1, name: 'Yazılım', usage: 3 },
  ],
  max: 50,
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
  http.get('*/api/jobs', ({ request }) =>
    HttpResponse.json(jobListFor(new URL(request.url).searchParams.get('status'))),
  ),
  http.get('*/api/targets', ({ request }) => {
    const year = new URL(request.url).searchParams.get('year');
    return HttpResponse.json(year === null || year === '2026' ? sampleTargets() : emptyTargets(Number(year)));
  }),
  http.get('*/api/expenses', ({ request }) => {
    const query = new URL(request.url).searchParams;
    const month = query.get('month') ?? '2026-12';
    return HttpResponse.json(
      month === '2026-12'
        ? expensesOf()
        : expensesOf({ month, rows: [], total: '0.00', count: 0, categoryId: query.get('categoryId') }),
    );
  }),
  http.get('*/api/expense-categories', () => HttpResponse.json(expenseCategories())),
  http.get('*/api/jobs/:id', ({ params }) => {
    const item = jobItems.find((j) => j.id === params.id);
    // The plan's lines stay out of the default world (0003's suites read the page's one table); 0004's tests set them.
    return HttpResponse.json(
      jobDetail(item ? { ...item, canEditPlan: item.status === 'Active' } : { id: String(params.id) }),
    );
  }),
];

export const server = setupServer(...handlers);
