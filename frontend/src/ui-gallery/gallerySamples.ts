// Örnek veri — fixed sample data for the /_ui gallery only (spec 0007 mockup). Never real data.
import type { ChartMonth } from '../ui/BarChart';
import type { StatusKey } from '../ui/statusTokens';

export const SAMPLE_LABEL = 'Örnek veri';

export type SampleQuote = {
  id: string;
  title: string;
  revision: string;
  customer: string;
  amount: number;
  status: StatusKey;
  age: string;
};

export const SAMPLE_QUOTES: SampleQuote[] = [
  {
    id: 'TKF-2026-041',
    title: 'Depo Otomasyon Sistemi',
    revision: 'R2',
    customer: 'Vega Lojistik',
    amount: 395000,
    status: 'REVISED_SENT',
    age: '21 g',
  },
  {
    id: 'TKF-2026-044',
    title: 'Yıllık Bakım Sözleşmesi',
    revision: 'R0',
    customer: 'Kuzey Enerji',
    amount: 480000,
    status: 'SENT',
    age: '6 g',
  },
  {
    id: 'TKF-2026-046',
    title: 'Saha Veri Toplama',
    revision: 'R0',
    customer: 'Meridyen Tarım',
    amount: 260000,
    status: 'DRAFT',
    age: '2 g',
  },
  {
    id: 'TKF-2026-036',
    title: 'Kontrol Paneli Yenileme',
    revision: 'R1',
    customer: 'Liman İşletmesi',
    amount: 285000,
    status: 'WON',
    age: '—',
  },
];

/** The total as the API would send it (the gallery never sums). */
export const SAMPLE_QUOTES_TOTAL = 1420000;

export const SAMPLE_HEROES = {
  target: { actual: 1100000, target: 1600000, percent: 69 },
  pipeline: { amount: 2140000, openCount: 9 },
  net: { amount: 186000, revenue: 412000, expense: 226000 },
  overdue: { amount: 94000, lines: 3 },
};

export const SAMPLE_Q4: ChartMonth[] = [
  { label: 'Eki', name: 'Ekim', target: 520000, actual: 480000 },
  { label: 'Kas', name: 'Kasım', target: 540000, actual: 610000 },
  { label: 'Ara', name: 'Aralık', target: 540000, actual: null },
];

export type FormatterSample =
  { input: number | null; kind: 'tam' | 'kısa' } | { input: string; kind: 'tarih' | 'tarih-saat (Europe/Istanbul)' };

/** The mockup's "Biçimleyiciler" rows, then the short-format boundaries of AC-8. */
export const FORMATTER_SAMPLES: FormatterSample[] = [
  { input: 395000, kind: 'tam' },
  { input: 395000, kind: 'kısa' },
  { input: 2140000, kind: 'kısa' },
  { input: -226000, kind: 'tam' },
  { input: 0, kind: 'tam' },
  { input: null, kind: 'tam' },
  { input: '2026-11-28', kind: 'tarih' },
  { input: '2026-11-28T09:05:00Z', kind: 'tarih-saat (Europe/Istanbul)' },
  { input: '2026-11-28T22:30:00Z', kind: 'tarih-saat (Europe/Istanbul)' },
  { input: 999, kind: 'kısa' },
  { input: 1000, kind: 'kısa' },
  { input: 1499, kind: 'kısa' },
  { input: 1500, kind: 'kısa' },
  { input: 999499, kind: 'kısa' },
  { input: 999600, kind: 'kısa' },
  { input: 1000000, kind: 'kısa' },
  { input: 1005000, kind: 'kısa' },
];
