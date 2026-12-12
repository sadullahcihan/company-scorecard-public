import type { TargetHistoryGroup, TargetMonth, TargetQuarter, TargetYear } from '../api/types';

// Spec 0016 fixtures. The figures are the API's (the page never computes them); here they are written out from the AC-1 worked example.

export const TARGETS_CURRENT_URL = 'GET /api/targets?year=current';
export const targetsUrl = (year: number) => `GET /api/targets?year=${year}`;
export const targetsSaveUrl = (year: number) => `PUT /api/targets/${year}`;

/** AC-1: the 2026 targets, Oca–Ara. */
export const T2026 = [180000, 180000, 200000, 200000, 220000, 220000, 200000, 150000, 220000, 300000, 280000, 320000];
/** AC-1: the 2026 collections; Kasım has kuruş, Aralık is running. */
export const A2026 = [150000, 170000, 210000, 190000, 240000, 200000, 180000, 120000, 270000, 250000, 400000.5, 30000];
/** The previous year's collections (mockup). */
export const A2025 = [120000, 140000, 160000, 150000, 170000, 160000, 150000, 90000, 200000, 210000, 230000, 260000];

const percent = (collected: number, target: number | null) =>
  target === null || target === 0 ? null : Math.round((collected * 100) / target);
const sum = (values: readonly (number | null)[]) =>
  values.some((v) => v !== null) ? values.reduce<number>((total, v) => total + (v ?? 0), 0) : null;
const round2 = (value: number) => Math.round(value * 100) / 100;

/** A year as the API answers it, from targets (null = none) and collections (null = not begun); the running month is `running` (1–12). */
export function targetYear({
  year = 2026,
  targets = T2026,
  collected = A2026,
  previous = A2025,
  running = 12,
  canEdit = true,
  version = 7,
  history = HISTORY_2026,
  changedMonths = [],
}: {
  year?: number;
  targets?: readonly (number | null)[];
  collected?: readonly (number | null)[];
  previous?: readonly number[];
  running?: number | null;
  canEdit?: boolean;
  version?: number | null;
  history?: readonly TargetHistoryGroup[];
  changedMonths?: readonly number[];
} = {}): TargetYear {
  const months: TargetMonth[] = targets.map((target, index) => {
    const actual = collected[index] ?? null;
    return {
      month: index + 1,
      target,
      collected: actual,
      difference: target !== null && actual !== null ? round2(actual - target) : null,
      percent: actual !== null ? percent(actual, target) : null,
      inProgress: running === index + 1,
      previousYearCollected: previous[index] ?? 0,
    };
  });
  const quarters: TargetQuarter[] = [0, 1, 2, 3].map((q) => {
    const slice = months.slice(q * 3, q * 3 + 3);
    const target = sum(slice.map((m) => m.target));
    const actual = sum(slice.map((m) => m.collected));
    return {
      quarter: q + 1,
      target,
      collected: actual === null ? null : round2(actual),
      difference: target !== null && actual !== null ? round2(actual - target) : null,
      percent: actual !== null ? percent(actual, target) : null,
      inProgress: slice.some((m) => m.inProgress),
      previousYearCollected: sum(slice.map((m) => m.previousYearCollected)) ?? 0,
    };
  });
  const target = sum(months.map((m) => m.target));
  const actual = sum(months.map((m) => m.collected));
  return {
    year,
    years: [2025, 2026, 2027],
    canEdit,
    version,
    monthsWithTarget: months.filter((m) => m.target !== null).length,
    totals: {
      target,
      collected: actual === null ? null : round2(actual),
      difference: target !== null && actual !== null ? round2(actual - target) : null,
      percent: actual !== null ? percent(actual, target) : null,
      previousYearCollected: sum(previous) ?? 0,
    },
    months,
    quarters,
    history,
    changedMonths,
  };
}

/** AC-6 / AC-9: Aralık changed on 20.11 (not after its start), Ekim on 03.11 (after), and the first save of twelve months. */
export const HISTORY_2026: readonly TargetHistoryGroup[] = [
  {
    savedAt: '2026-11-20T11:05:00Z',
    actorName: 'Selim Boreas',
    changes: [{ month: 12, old: 300000, new: 320000, afterMonthStart: false }],
  },
  {
    savedAt: '2026-11-03T06:40:00Z',
    actorName: 'Selim Boreas',
    changes: [{ month: 10, old: 360000, new: 300000, afterMonthStart: true }],
  },
  {
    savedAt: '2026-01-06T07:12:00Z',
    actorName: 'Eski Kullanıcı',
    changes: T2026.map((amount, index) => ({
      month: index + 1,
      old: null,
      new: index === 9 ? 360000 : index === 11 ? 300000 : amount,
      afterMonthStart: index === 0,
    })),
  },
];

export const TARGETS_2026 = targetYear();

/** 2027 on 10.12.2026: no target, no month begun. */
export const TARGETS_2027 = targetYear({
  year: 2027,
  targets: Array<number | null>(12).fill(null),
  collected: Array<number | null>(12).fill(null),
  previous: A2026.map((a) => a),
  running: null,
  version: null,
  history: [],
});

/** The answer of the AC-4 save: Kasım 260.000 and Aralık 360.000. */
export const TARGETS_2026_SAVED = targetYear({
  targets: T2026.map((t, i) => (i === 10 ? 260000 : i === 11 ? 360000 : t)),
  version: 8,
  changedMonths: [11, 12],
  history: [
    {
      savedAt: '2026-12-06T08:32:00Z',
      actorName: 'Selim Boreas',
      changes: [
        { month: 11, old: 280000, new: 260000, afterMonthStart: true },
        { month: 12, old: 320000, new: 360000, afterMonthStart: true },
      ],
    },
    ...HISTORY_2026,
  ],
});
