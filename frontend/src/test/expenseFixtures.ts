import type { Mock } from 'vitest';
import { expenseListPath } from '../api/expenses';
import type {
  ExpenseCategory,
  ExpenseItem,
  ExpenseJobRef,
  ExpenseList,
  ExpensePeriodKey,
  ExpenseTotals,
} from '../api/types';

// Fixtures of spec 0010's approved mockup (sample data is invented; today in the mockup is 07.12.2026).
// Job values are fixture data only: spec 0009 supplies the real jobs.

export const JOB_014: ExpenseJobRef = { id: 'j-014', number: 'IS-014', title: 'Kontrol Paneli Yenileme' };
export const JOB_016: ExpenseJobRef = { id: 'j-016', number: 'IS-016', title: 'Pano Retrofit' };
export const JOB_017: ExpenseJobRef = { id: 'j-017', number: 'IS-017', title: 'Saha Veri Toplama' };
export const EXPENSE_JOBS: readonly ExpenseJobRef[] = [JOB_014, JOB_016, JOB_017];

const category = (id: string, name: string, expenseCount: number | null, version = 1): ExpenseCategory => ({
  id,
  name,
  expenseCount,
  version,
});

export const CAT_PERSONEL = category('c-personel', 'Personel', 14);
export const CAT_MALZEME = category('c-malzeme', 'Malzeme', 22);
export const CAT_TASERON = category('c-taseron', 'Taşeron', 9);
export const CAT_KIRA = category('c-kira', 'Kira', 6);
export const CAT_ULASIM = category('c-ulasim', 'Ulaşım', 11);
export const CAT_GENEL = category('c-genel', 'Genel gider', 8);
export const CAT_DANISMANLIK = category('c-danismanlik', 'Danışmanlık', 0);

/** The category dialog's list of mockup tab 16 (Danışmanlık is unused, so it can be deleted). */
export const EXPENSE_CATEGORIES: readonly ExpenseCategory[] = [
  CAT_DANISMANLIK,
  CAT_GENEL,
  CAT_KIRA,
  CAT_MALZEME,
  CAT_PERSONEL,
  CAT_TASERON,
  CAT_ULASIM,
];

/** A row; the defaults are mockup row "PLC ve sürücü seti" (GECİKTİ, 2 days past due). */
export function expenseItem(overrides: Partial<ExpenseItem> = {}): ExpenseItem {
  return {
    id: 'e-plc',
    expenseDate: '2026-12-03',
    amount: 148250.5,
    categoryId: CAT_MALZEME.id,
    categoryName: 'Malzeme',
    supplier: 'Anka Otomasyon Ltd.',
    note: 'PLC ve sürücü seti',
    job: JOB_014,
    paymentStatus: 'TO_PAY',
    paidOn: null,
    dueOn: '2026-12-05',
    isOverdue: true,
    overdueDays: 2,
    version: 3,
    ...overrides,
  };
}

export const E_MAAS = expenseItem({
  id: 'e-maas',
  expenseDate: '2026-12-01',
  amount: 312400,
  categoryId: CAT_PERSONEL.id,
  categoryName: 'Personel',
  supplier: null,
  note: 'Aralık maaş ve SGK',
  job: null,
  paymentStatus: 'PAID',
  paidOn: '2026-12-01',
  dueOn: null,
  isOverdue: false,
  overdueDays: null,
  version: 1,
});
export const E_TASERON = expenseItem({
  id: 'e-tas',
  expenseDate: '2026-12-02',
  amount: 86500,
  categoryId: CAT_TASERON.id,
  categoryName: 'Taşeron',
  supplier: 'Yıldız Elektrik Ltd.',
  note: 'Pano montajı taşeron hakedişi',
  job: JOB_014,
  dueOn: '2026-12-20',
  isOverdue: false,
  overdueDays: null,
  version: 2,
});
export const E_PLC = expenseItem();
export const E_KIRA = expenseItem({
  id: 'e-kira',
  expenseDate: '2026-12-04',
  amount: 64000,
  categoryId: CAT_KIRA.id,
  categoryName: 'Kira',
  supplier: 'Çınar Gayrimenkul',
  note: 'Aralık ofis kirası',
  job: null,
  paymentStatus: 'PAID',
  paidOn: '2026-12-04',
  dueOn: null,
  isOverdue: false,
  overdueDays: null,
  version: 1,
});
export const E_YAKIT = expenseItem({
  id: 'e-yakit',
  expenseDate: '2026-12-05',
  amount: 7820,
  categoryId: CAT_ULASIM.id,
  categoryName: 'Ulaşım',
  supplier: 'Marmara Akaryakıt',
  note: 'Saha ziyareti akaryakıt',
  job: JOB_016,
  paymentStatus: 'PAID',
  paidOn: '2026-12-05',
  dueOn: null,
  isOverdue: false,
  overdueDays: null,
  version: 1,
});
export const E_MUHASEBE = expenseItem({
  id: 'e-muh',
  expenseDate: '2026-12-06',
  amount: 12500,
  categoryId: CAT_GENEL.id,
  categoryName: 'Genel gider',
  supplier: 'Ekin Mali Müşavirlik',
  note: 'Muhasebe ve ofis giderleri',
  job: null,
  dueOn: '2026-12-15',
  isOverdue: false,
  overdueDays: null,
  version: 1,
});
export const E_KABLO = expenseItem({
  id: 'e-kablo',
  expenseDate: '2026-10-14',
  amount: 42000,
  categoryId: CAT_TASERON.id,
  categoryName: 'Taşeron',
  supplier: 'Yıldız Elektrik Ltd.',
  note: 'Saha kablolama taşeron hakedişi',
  job: JOB_016,
  dueOn: '2026-10-30',
  isOverdue: true,
  overdueDays: 38,
  version: 1,
});

/** Mockup tab 1 (Aralık 2026), newest expense date first. */
export const MONTH_ITEMS: readonly ExpenseItem[] = [E_MUHASEBE, E_YAKIT, E_KIRA, E_PLC, E_TASERON, E_MAAS];

export const MONTH_TOTALS: ExpenseTotals = {
  count: 6,
  total: 631470.5,
  paid: 384220,
  toPay: 247250.5,
  overdueAmount: 148250.5,
  overdueCount: 1,
  byCategory: [
    { categoryId: CAT_PERSONEL.id, name: 'Personel', count: 1, amount: 312400 },
    { categoryId: CAT_MALZEME.id, name: 'Malzeme', count: 1, amount: 148250.5 },
    { categoryId: CAT_TASERON.id, name: 'Taşeron', count: 1, amount: 86500 },
    { categoryId: CAT_KIRA.id, name: 'Kira', count: 1, amount: 64000 },
    { categoryId: CAT_ULASIM.id, name: 'Ulaşım', count: 1, amount: 7820 },
    { categoryId: CAT_GENEL.id, name: 'Genel gider', count: 1, amount: 12500 },
  ],
};

const PERIODS: Readonly<Record<ExpensePeriodKey, ExpenseList['period']>> = {
  month: { key: 'month', label: 'Aralık 2026', from: '2026-12-01', to: '2026-12-31' },
  quarter: { key: 'quarter', label: '2026 4. çeyrek', from: '2026-10-01', to: '2026-12-31' },
  year: { key: 'year', label: '2026 yılı', from: '2026-01-01', to: '2026-12-31' },
  all: { key: 'all', label: 'Tüm zamanlar', from: null, to: null },
};

const EMPTY_TOTALS: ExpenseTotals = {
  count: 0,
  total: 0,
  paid: 0,
  toPay: 0,
  overdueAmount: 0,
  overdueCount: 0,
  byCategory: [],
};

export function expenseList(
  items: readonly ExpenseItem[],
  totals: ExpenseTotals,
  period: ExpensePeriodKey = 'month',
  overrides: Partial<ExpenseList> = {},
): ExpenseList {
  return {
    period: PERIODS[period],
    items,
    count: totals.count,
    index: 0,
    size: 50,
    pages: items.length === 0 ? 0 : 1,
    hasPrevious: false,
    hasNext: false,
    totals,
    ...overrides,
  };
}

/** Mockup tab 1: the month list with six expenses. */
export const EXPENSE_LIST_MONTH: ExpenseList = expenseList(MONTH_ITEMS, MONTH_TOTALS);

/** Mockup tab 3: "Geciken" with "Bu yıl" — two overdue expenses. */
export const EXPENSE_LIST_OVERDUE_YEAR: ExpenseList = expenseList(
  [E_PLC, E_KABLO],
  {
    count: 2,
    total: 190250.5,
    paid: 0,
    toPay: 190250.5,
    overdueAmount: 190250.5,
    overdueCount: 2,
    byCategory: [
      { categoryId: CAT_MALZEME.id, name: 'Malzeme', count: 1, amount: 148250.5 },
      { categoryId: CAT_TASERON.id, name: 'Taşeron', count: 1, amount: 42000 },
    ],
  },
  'year',
);

/** Mockup tab 9: a Sales user sees only expenses of own jobs; totals cover only those. */
export const EXPENSE_LIST_SALES: ExpenseList = expenseList([E_YAKIT, E_PLC, E_TASERON], {
  count: 3,
  total: 242570.5,
  paid: 7820,
  toPay: 234750.5,
  overdueAmount: 148250.5,
  overdueCount: 1,
  byCategory: [
    { categoryId: CAT_MALZEME.id, name: 'Malzeme', count: 1, amount: 148250.5 },
    { categoryId: CAT_TASERON.id, name: 'Taşeron', count: 1, amount: 86500 },
    { categoryId: CAT_ULASIM.id, name: 'Ulaşım', count: 1, amount: 7820 },
  ],
});

/** Mockup tab 4 and 5: no expense at all (default filters). */
export const EXPENSE_LIST_EMPTY: ExpenseList = expenseList([], EMPTY_TOTALS);

/** The default request of the page: the month, no other filter. */
export const EXPENSE_MONTH_URL = expenseListPath({
  period: 'month',
  categoryId: '',
  payment: 'all',
  jobId: '',
  search: '',
  pageIndex: 0,
});
export const EXPENSE_YEAR_OVERDUE_URL = expenseListPath({
  period: 'year',
  categoryId: '',
  payment: 'overdue',
  jobId: '',
  search: '',
  pageIndex: 0,
});

/** The JSON bodies the page sent to `METHOD url`, in order (the fetch mock's calls). */
export function sentBodies(fetchMock: Mock, method: string, url: string): unknown[] {
  return fetchMock.mock.calls
    .filter(([target, init]) => target === url && ((init as RequestInit | undefined)?.method ?? 'GET') === method)
    .map(([, init]) =>
      (init as RequestInit | undefined)?.body ? JSON.parse(String((init as RequestInit).body)) : undefined,
    );
}

/** A 400 ProblemDetails with one message per field (PascalCase property names, as the API sends them). */
export function fieldProblem(fields: Record<string, string>) {
  return {
    type: 'about:blank',
    title: 'Validation',
    status: 400,
    errors: Object.entries(fields).map(([property, message]) => ({ property, errors: [message] })),
  };
}
