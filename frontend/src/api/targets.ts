import { apiGet, apiSend } from './client';
import type { TargetYear, TargetYearBody } from './types';

/** `GET /api/targets?year=current|YYYY` — the year is required; the server answers previous, current or next calendar year only. */
export const targetsPath = (year: number | 'current') => `/api/targets?year=${year}`;

export const getTargets = (year: number | 'current', signal?: AbortSignal) =>
  apiGet<TargetYear>(targetsPath(year), signal);

/** `PUT /api/targets/{year}`: the twelve months in one request; 409 when the year changed since `version` was read. */
export const saveTargets = (year: number, body: TargetYearBody) =>
  apiSend<TargetYear>('PUT', `/api/targets/${year}`, body);
