import { apiGet } from './client';
import type { KarnePeriodKey, KarneResponse } from './types';

/** `GET /api/scorecard/karne?period=month|quarter|year` — the period is required, the API guesses no default. */
export const karnePath = (period: KarnePeriodKey) => `/api/scorecard/karne?period=${period}`;

export const getKarne = (period: KarnePeriodKey, signal?: AbortSignal) =>
  apiGet<KarneResponse>(karnePath(period), signal);
