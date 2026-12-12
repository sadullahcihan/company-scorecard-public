import { act, render } from '@testing-library/react';
import { vi, type Mock } from 'vitest';
import { App } from '../App';
import type {
  CustomerList,
  JobCollection,
  JobDetail,
  JobInvoice,
  JobList,
  JobListItem,
  JobPlanItem,
  KarneResponse,
  Me,
  PersonRef,
  QuoteDetail,
  QuoteList,
  QuoteListItem,
  QuoteRevision,
} from '../api/types';
import { startSession } from '../auth/session';

export const TOKEN = 'header.payload.signature';
export const EXPIRES_AT = '2026-12-06T06:15:00Z'; // FIXED_NOW + 15 minutes

export const OWNER_ME: Me = {
  userName: 'Selim Boreas',
  email: 'selim@boreas.example',
  role: 'Owner',
  organization: { name: 'Boreas Mühendislik A.Ş.', timeZone: 'Europe/Istanbul', currency: 'TRY' },
  passwordChangeRequired: false,
};

export const VIEWER_ME: Me = { ...OWNER_ME, userName: 'Ayşe Demir', role: 'Viewer' };

export const SALES_ME: Me = { ...OWNER_ME, userName: 'Aslı Demir', role: 'Sales' };
export const FINANCE_ME: Me = { ...OWNER_ME, userName: 'Fatma Yıldız', role: 'Finance' };

export const ASLI: PersonRef = { id: 'u-asli', fullName: 'Aslı Demir' };
export const SELIM: PersonRef = { id: 'u-selim', fullName: 'Selim Boreas' };

export function json(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': status >= 400 ? 'application/problem+json' : 'application/json' },
  });
}

export const problem = (status: number, title: string) => json(status, { type: 'about:blank', title, status });

export type Handler = (init: RequestInit | undefined) => Response | Promise<Response>;

/** Stubs global fetch; each route ("METHOD /path") answers with its queued handlers in order (the last repeats). */
export function mockFetch(routes: Record<string, Handler | Handler[]>): Mock {
  const queues = new Map(
    Object.entries(routes).map(([key, value]) => [key, Array.isArray(value) ? [...value] : [value]]),
  );
  const fetchMock = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = typeof input === 'string' ? input : input instanceof URL ? input.pathname : input.url;
    const key = `${(init?.method ?? 'GET').toUpperCase()} ${url}`;
    const queue = queues.get(key);
    if (queue === undefined || queue.length === 0) throw new Error(`Unexpected fetch: ${key}`);
    const handler = queue.length > 1 ? queue.shift()! : queue[0]!;
    return handler(init);
  });
  vi.stubGlobal('fetch', fetchMock);
  return fetchMock;
}

/** A promise you resolve later — holds a request in flight. */
export function deferred<T>() {
  let resolve!: (value: T) => void;
  let reject!: (reason: unknown) => void;
  const promise = new Promise<T>((res, rej) => {
    resolve = res;
    reject = rej;
  });
  return { promise, resolve, reject };
}

export function renderApp(path: string, options: { signedIn?: boolean } = {}) {
  if (options.signedIn) startSession(TOKEN, EXPIRES_AT);
  window.history.replaceState(null, '', path);
  return render(<App />);
}

export function bodyOf(fetchMock: Mock, index: number): unknown {
  const init = fetchMock.mock.calls[index]?.[1] as RequestInit | undefined;
  return JSON.parse(String(init?.body));
}

/** A pipeline row; the defaults are the mockup's TKF-2026-041 (REVİZYONDA, R2, ₺395.000). */
export function quoteItem(overrides: Partial<QuoteListItem> = {}): QuoteListItem {
  return {
    id: 'q-041',
    number: 'TKF-2026-041',
    title: 'Depo Otomasyon Sistemi',
    customer: { id: 'c-vega', title: 'Vega Lojistik' },
    responsible: ASLI,
    currentRevision: 2,
    amount: 395000,
    status: 'REVISED_SENT',
    ageDays: 21,
    isExpired: false,
    validUntil: '2026-12-15',
    lastChangedAt: '2026-11-28T09:00:00Z',
    version: 7,
    lostReason: null,
    ...overrides,
  };
}

export const OPEN_ITEMS: readonly QuoteListItem[] = [
  quoteItem(),
  quoteItem({
    id: 'q-044',
    number: 'TKF-2026-044',
    title: 'Yıllık Bakım Sözleşmesi',
    customer: { id: 'c-kuzey', title: 'Kuzey Enerji' },
    responsible: SELIM,
    currentRevision: 0,
    amount: 480000,
    status: 'SENT',
    ageDays: 6,
    version: 2,
  }),
  quoteItem({
    id: 'q-039',
    number: 'TKF-2026-039',
    title: 'Hat Modernizasyonu',
    customer: { id: 'c-doruk', title: 'Doruk Gıda' },
    currentRevision: 1,
    amount: 720000,
    status: 'SENT',
    ageDays: 33,
    isExpired: true,
    validUntil: '2026-12-01',
    version: 3,
  }),
  quoteItem({
    id: 'q-046',
    number: 'TKF-2026-046',
    title: 'Saha Veri Toplama',
    customer: { id: 'c-meridyen', title: 'Meridyen Tarım' },
    currentRevision: 0,
    amount: 260000,
    status: 'DRAFT',
    ageDays: 2,
    version: 1,
  }),
  quoteItem({
    id: 'q-045',
    number: 'TKF-2026-045',
    title: 'Pano Retrofit',
    customer: { id: 'c-atlas', title: 'Atlas Tekstil' },
    responsible: SELIM,
    currentRevision: 0,
    amount: 285000,
    status: 'SENT',
    ageDays: 4,
    version: 2,
  }),
];

export const CLOSED_ITEMS: readonly QuoteListItem[] = [
  quoteItem({
    id: 'q-036',
    number: 'TKF-2026-036',
    title: 'Kontrol Paneli Yenileme',
    customer: { id: 'c-liman', title: 'Liman İşletmesi' },
    currentRevision: 1,
    amount: 285000,
    status: 'WON',
    ageDays: null,
    version: 4,
  }),
  quoteItem({
    id: 'q-034',
    number: 'TKF-2026-034',
    title: 'Enerji İzleme Yazılımı',
    customer: { id: 'c-atlas', title: 'Atlas Tekstil' },
    responsible: SELIM,
    currentRevision: 3,
    amount: 340000,
    status: 'LOST',
    ageDays: null,
    version: 6,
  }),
];

export function quoteList(items: readonly QuoteListItem[], overrides: Partial<QuoteList> = {}): QuoteList {
  return {
    items,
    index: 0,
    size: 50,
    count: items.length,
    pages: items.length === 0 ? 0 : 1,
    hasPrevious: false,
    hasNext: false,
    totalAmount: items.reduce((sum, item) => sum + item.amount, 0),
    ...overrides,
  };
}

export const EMPTY_QUOTE_LIST: QuoteList = quoteList([]);

function revision(number: number, amount: number, extra: Partial<QuoteRevision> = {}): QuoteRevision {
  return {
    number,
    amount,
    validUntil: '2026-12-15',
    scopeNote: null,
    changeNote: null,
    createdAt: '2026-11-12T09:00:00Z',
    createdBy: ASLI,
    isCurrent: false,
    ...extra,
  };
}

/** The detail of TKF-2026-041 with its R0..R2 chain (mockup "Dolu"). */
export const DETAIL_041: QuoteDetail = {
  ...quoteItem(),
  job: null,
  scopeNote: 'Depo otomasyonu, 60 gün teslim',
  createdAt: '2026-11-10T09:00:00Z',
  sentAt: '2026-11-12T09:00:00Z',
  closedAt: null,
  closedBy: null,
  lostReason: null,
  lostNote: null,
  contractAmount: null,
  revisions: [
    revision(0, 450000, { scopeNote: '60 gün teslim' }),
    revision(1, 420000, { changeNote: 'kapsamdan saha eğitimi çıktı', createdAt: '2026-11-21T09:00:00Z' }),
    revision(2, 395000, { changeNote: 'ödeme 3 taksite bölündü', createdAt: '2026-11-28T09:00:00Z', isCurrent: true }),
  ],
};

export const DETAIL_046_DRAFT: QuoteDetail = {
  ...OPEN_ITEMS[3]!,
  job: null,
  scopeNote: 'Sensör ağı ve veri toplama',
  createdAt: '2026-12-04T09:00:00Z',
  sentAt: null,
  closedAt: null,
  closedBy: null,
  lostReason: null,
  lostNote: null,
  contractAmount: null,
  revisions: [
    revision(0, 260000, {
      scopeNote: 'Sensör ağı ve veri toplama',
      createdAt: '2026-12-04T09:00:00Z',
      isCurrent: true,
    }),
  ],
};

export const DETAIL_036_WON: QuoteDetail = {
  ...CLOSED_ITEMS[0]!,
  job: { id: 'j-007', number: 'IS-007' },
  scopeNote: null,
  createdAt: '2026-11-01T09:00:00Z',
  sentAt: '2026-11-03T09:00:00Z',
  closedAt: '2026-12-02T09:00:00Z',
  closedBy: ASLI,
  lostReason: null,
  lostNote: null,
  contractAmount: 285000,
  revisions: [
    revision(0, 310000, { scopeNote: 'ilk teklif', createdAt: '2026-11-03T09:00:00Z' }),
    revision(1, 285000, { changeNote: 'indirim', createdAt: '2026-11-18T09:00:00Z', isCurrent: true }),
  ],
};

export const CUSTOMER_LIST: CustomerList = {
  items: [
    { id: 'c-kuzey', title: 'Kuzey Enerji', contact: null, tags: [] },
    { id: 'c-meridyen', title: 'Meridyen Tarım', contact: null, tags: ['tarım'] },
    { id: 'c-vega', title: 'Vega Lojistik', contact: 'Ece Kaya', tags: [] },
  ],
  count: 3,
  hasNext: false,
};

/** The twelve monthly won amounts of the approved mockup (2026, in TRY; December is the current month). */
const MOCKUP_MONTHS = [210000, 0, 340000, 285000, 0, 520000, 160000, 0, 275000, 420000, 395000, 450000];

const monthsOf = (amounts: readonly (number | null)[]) =>
  amounts.map((wonAmount, index) => ({ month: index + 1, wonAmount }));

/** Karne, mockup tab "Dolu (Bu çeyrek)": 6 open quotes ₺2,14M, 4 won ₺1,27M, 3 lost ₺872K, 1 abandoned ₺120K, 57 %. */
export const KARNE_QUARTER: KarneResponse = {
  period: { key: 'quarter', label: '2026 4. çeyrek', from: '2026-10-01', to: '2026-12-31' },
  quoteCount: 30,
  open: {
    count: 6,
    amount: 2140000,
    expiredCount: 2,
    aging: [
      { bucket: '0-30', count: 3, amount: 890000 },
      { bucket: '31-60', count: 2, amount: 780000 },
      { bucket: '61+', count: 1, amount: 470000 },
    ],
  },
  won: { count: 4, amount: 1265000 },
  lost: { count: 3, amount: 872000 },
  abandoned: { count: 1, amount: 120000 },
  winRatePercent: 57,
  year: { year: 2026, wonCount: 11, months: monthsOf(MOCKUP_MONTHS) },
  cashFlow: { collected: 680000.5, paidExpenses: 360750.5, result: 319250, note: null },
  overdue: { amount: 342000, invoiceCount: 3, jobCount: 3, oldestDays: 40, note: null, scope: 'ORGANIZATION' },
  // Spec 0016 mockup tab "Hedefe göre durum (Bu çeyrek)" (AC-9).
  target: {
    amount: 900000,
    collected: 680000.5,
    percent: 76,
    remaining: 219999.5,
    exceededBy: null,
    state: 'BELOW',
    daysLeft: 22,
    changedDuringPeriod: true,
    monthsWithoutTarget: [],
  },
};

/** Mockup tab "Bu ay" (Aralık 2026). */
export const KARNE_MONTH: KarneResponse = {
  ...KARNE_QUARTER,
  period: { key: 'month', label: 'Aralık 2026', from: '2026-12-01', to: '2026-12-31' },
  won: { count: 1, amount: 450000 },
  lost: { count: 1, amount: 310000 },
  abandoned: { count: 0, amount: 0 },
  winRatePercent: 50,
  target: {
    amount: 320000,
    collected: 30000,
    percent: 9,
    remaining: 290000,
    exceededBy: null,
    state: 'BELOW',
    daysLeft: 22,
    changedDuringPeriod: false,
    monthsWithoutTarget: [],
  },
};

/** Mockup tab "Bu yıl" (2026 yılı). */
export const KARNE_YEAR: KarneResponse = {
  ...KARNE_QUARTER,
  period: { key: 'year', label: '2026 yılı', from: '2026-01-01', to: '2026-12-31' },
  won: { count: 11, amount: 3060000 },
  lost: { count: 8, amount: 2640000 },
  abandoned: { count: 3, amount: 410000 },
  winRatePercent: 58,
  target: {
    amount: 2670000,
    collected: 2410000.5,
    percent: 90,
    remaining: 259999.5,
    exceededBy: null,
    state: 'BELOW',
    daysLeft: 22,
    changedDuringPeriod: true,
    monthsWithoutTarget: [],
  },
};

/** Mockup tab "Dönemde sonuç yok": quotes exist, none closed in the period, so the win rate is null. */
export const KARNE_NO_RESULT: KarneResponse = {
  ...KARNE_QUARTER,
  period: { key: 'month', label: 'Ocak 2027', from: '2027-01-01', to: '2027-01-31' },
  won: { count: 0, amount: 0 },
  lost: { count: 0, amount: 0 },
  abandoned: { count: 0, amount: 0 },
  winRatePercent: null,
  year: { year: 2027, wonCount: 0, months: monthsOf([0, ...Array<number | null>(11).fill(null)]) },
};

/** Mockup tab "Boş (hiç teklif yok)": the organization has no quote at all. */
export const KARNE_EMPTY: KarneResponse = {
  period: KARNE_QUARTER.period,
  quoteCount: 0,
  open: {
    count: 0,
    amount: 0,
    expiredCount: 0,
    aging: [
      { bucket: '0-30', count: 0, amount: 0 },
      { bucket: '31-60', count: 0, amount: 0 },
      { bucket: '61+', count: 0, amount: 0 },
    ],
  },
  won: { count: 0, amount: 0 },
  lost: { count: 0, amount: 0 },
  abandoned: { count: 0, amount: 0 },
  winRatePercent: null,
  year: { year: 2026, wonCount: 0, months: monthsOf([...Array<number>(12).fill(0)]) },
  cashFlow: { collected: 0, paidExpenses: 0, result: 0, note: 'NO_EXPENSE_YET' },
  overdue: { amount: 0, invoiceCount: 0, jobCount: 0, oldestDays: null, note: 'NO_INVOICE_YET', scope: 'ORGANIZATION' },
  // Targets and collections exist without quotes (spec 0016, requirement 14).
  target: {
    amount: 900000,
    collected: 0,
    percent: 0,
    remaining: 900000,
    exceededBy: null,
    state: 'BELOW',
    daysLeft: 22,
    changedDuringPeriod: false,
    monthsWithoutTarget: [],
  },
};

// ---- Karne v2 fixtures (spec 0015, the spec's numbers) ----

/** Mockup tab "Bu ay (negatif sonuç)": ₺30.000 collected, ₺150.000 paid, result −₺120.000. */
export const KARNE_V2_NEGATIVE: KarneResponse = {
  ...KARNE_MONTH,
  cashFlow: { collected: 30000, paidExpenses: 150000, result: -120000, note: 'NEGATIVE' },
};

/** Mockup tab "Geciken yok": invoices exist, none overdue. */
export const KARNE_V2_NONE_OVERDUE: KarneResponse = {
  ...KARNE_QUARTER,
  overdue: { amount: 0, invoiceCount: 0, jobCount: 0, oldestDays: null, note: 'NONE_OVERDUE', scope: 'ORGANIZATION' },
};

/** Mockup tab "Henüz gider yok": no expense at all in the organization. */
export const KARNE_V2_NO_EXPENSE: KarneResponse = {
  ...KARNE_QUARTER,
  cashFlow: { collected: 680000.5, paidExpenses: 0, result: 680000.5, note: 'NO_EXPENSE_YET' },
};

/** Mockup tab "Dönemde hareket yok": expenses exist, nothing moved in the period. */
export const KARNE_V2_NO_MOVEMENT: KarneResponse = {
  ...KARNE_QUARTER,
  cashFlow: { collected: 0, paidExpenses: 0, result: 0, note: 'NO_MOVEMENT' },
};

/** Mockup tab "Satış (yalnız kendi işleri)": no cash flow, overdue of İŞ-003 only. */
export const KARNE_V2_SALES: KarneResponse = {
  ...KARNE_QUARTER,
  cashFlow: null,
  target: null,
  overdue: { amount: 180000, invoiceCount: 1, jobCount: 1, oldestDays: 20, note: null, scope: 'OWN_JOBS' },
};

export const KARNE_QUARTER_URL = 'GET /api/scorecard/karne?period=quarter';
export const KARNE_MONTH_URL = 'GET /api/scorecard/karne?period=month';
export const KARNE_YEAR_URL = 'GET /api/scorecard/karne?period=year';

// ---- İşler ve Gelir fixtures (plan 0009) ----

/** A job row; the defaults are the mockup's İŞ-006 (Depo Otomasyon Sistemi, ₺395.000, no invoices yet). */
export function jobItem(overrides: Partial<JobListItem> = {}): JobListItem {
  return {
    id: 'j-006',
    number: 'IS-006',
    title: 'Depo Otomasyon Sistemi',
    customer: { id: 'c-vega', title: 'Vega Lojistik' },
    responsible: ASLI,
    quote: { id: 'q-041', number: 'TKF-2026-041' },
    contractAmount: 395000,
    invoicedAmount: 0,
    collectedAmount: 0,
    remainingAmount: 395000,
    overdueAmount: 0,
    hasOverdue: false,
    status: 'ACTIVE',
    hasPlan: true,
    lastChangedAt: '2026-12-05T09:00:00Z',
    ...overrides,
  };
}

export const JOB_ITEMS: readonly JobListItem[] = [
  jobItem({ invoicedAmount: 118500, collectedAmount: 118500, remainingAmount: 276500 }),
  jobItem({
    id: 'j-005',
    number: 'IS-005',
    title: 'Kontrol Paneli Yenileme',
    customer: { id: 'c-liman', title: 'Liman İşletmesi' },
    contractAmount: 285000,
    invoicedAmount: 285000,
    collectedAmount: 100000,
    remainingAmount: 185000,
    overdueAmount: 185000,
    hasOverdue: true,
  }),
  jobItem({
    id: 'j-004',
    number: 'IS-004',
    title: 'Pano Retrofit',
    customer: { id: 'c-atlas', title: 'Atlas Tekstil' },
    responsible: SELIM,
    contractAmount: 120000,
    remainingAmount: 120000,
    hasPlan: false,
  }),
];

export function jobList(items: readonly JobListItem[], overrides: Partial<JobList> = {}): JobList {
  const sum = (pick: (job: JobListItem) => number) => items.reduce((total, job) => total + pick(job), 0);
  return {
    items,
    index: 0,
    size: 50,
    count: items.length,
    pages: items.length === 0 ? 0 : 1,
    hasPrevious: false,
    hasNext: false,
    totals: {
      contractAmount: sum((j) => j.contractAmount),
      invoicedAmount: sum((j) => j.invoicedAmount),
      collectedAmount: sum((j) => j.collectedAmount),
      overdueAmount: sum((j) => j.overdueAmount),
      overdueJobCount: items.filter((j) => j.overdueAmount > 0).length,
    },
    ...overrides,
  };
}

export const EMPTY_JOB_LIST: JobList = jobList([]);

export function planItem(overrides: Partial<JobPlanItem> = {}): JobPlanItem {
  return {
    id: 'pi-1',
    position: 0,
    name: 'Peşinat',
    type: 'INSTALLMENT',
    expectedDate: '2026-12-20',
    amount: 118500,
    state: 'PLANNED',
    isPastExpectedDate: false,
    collectedAmount: 0,
    remainingAmount: 118500,
    invoices: [],
    ...overrides,
  };
}

/** The detail of İŞ-006 with a three-item plan equal to the contract (mockup "Dolu"). */
export const JOB_DETAIL_006: JobDetail = {
  ...jobItem(),
  paymentTermDays: 30,
  version: 5,
  planAmount: 395000,
  planDifference: 0,
  planItems: [
    planItem(),
    planItem({
      id: 'pi-2',
      position: 1,
      name: 'Hakediş 1',
      type: 'PROGRESS_PAYMENT',
      expectedDate: '2027-02-15',
      amount: 100000,
      remainingAmount: 100000,
    }),
    planItem({
      id: 'pi-3',
      position: 2,
      name: 'Bakiye',
      expectedDate: '2027-04-01',
      amount: 176500,
      remainingAmount: 176500,
    }),
  ],
  history: [
    { event: 'PlanSaved', detail: 'job=IS-006; items=3; amount=395000.00', at: '2026-12-05T09:00:00Z', by: SELIM },
    {
      event: 'JobCreated',
      detail: 'job=IS-006; quote=TKF-2026-041; amount=395000.00',
      at: '2026-12-04T09:00:00Z',
      by: null,
    },
  ],
};

/** The same job before any plan exists. */
export const JOB_DETAIL_NO_PLAN: JobDetail = {
  ...JOB_DETAIL_006,
  hasPlan: false,
  planAmount: 0,
  planDifference: 395000,
  planItems: [],
  history: [JOB_DETAIL_006.history[1]!],
};

// ---- Invoice and collection fixtures (plan 0009, T2) ----

export function jobInvoice(overrides: Partial<JobInvoice> = {}): JobInvoice {
  return {
    id: 'inv-1',
    number: 'FT-2026-118',
    invoiceDate: '2026-11-20',
    amount: 118500,
    paymentTermDays: 30,
    dueDate: '2026-12-20',
    collectedAmount: 0,
    remainingAmount: 118500,
    isOverdue: false,
    overdueDays: 0,
    createdBy: SELIM,
    cancelled: null,
    collections: [],
    ...overrides,
  };
}

export function jobCollection(overrides: Partial<JobCollection> = {}): JobCollection {
  return {
    id: 'col-1',
    date: '2026-11-25',
    amount: 50000,
    note: null,
    createdBy: SELIM,
    cancelled: null,
    ...overrides,
  };
}

/** İŞ-006 whose first item (Peşinat, ₺118.500) is invoiced FT-2026-118 and collected ₺50.000 in one collection; the rest is planned. */
export const JOB_DETAIL_006_INVOICED: JobDetail = {
  ...JOB_DETAIL_006,
  version: 9,
  invoicedAmount: 118500,
  collectedAmount: 50000,
  remainingAmount: 345000,
  planItems: [
    planItem({
      state: 'PARTIALLY_COLLECTED',
      collectedAmount: 50000,
      remainingAmount: 68500,
      invoices: [
        jobInvoice({
          collectedAmount: 50000,
          remainingAmount: 68500,
          collections: [jobCollection({ note: 'Havale, 1. kısım' })],
        }),
      ],
    }),
    ...JOB_DETAIL_006.planItems.slice(1),
  ],
};

/**
 * Deterministic clock for debounce tests: fakes only setTimeout/clearTimeout (call before render) and
 * returns an `advance(ms)` that moves the fake clock and flushes the resulting React updates and promises.
 */
export function useFakeDebounceClock() {
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
  return (ms: number) => act(() => vi.advanceTimersByTimeAsync(ms));
}
