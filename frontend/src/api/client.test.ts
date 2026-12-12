import { describe, expect, it } from 'vitest';
import { getToken, startSession } from '../auth/session';
import { EXPIRES_AT, TOKEN, json, mockFetch } from '../test/helpers';
import { ApiError, SessionExpiredError, apiSend } from './client';

describe('apiSend', () => {
  it('sends the bearer token and a JSON body and returns the parsed answer', async () => {
    startSession(TOKEN, EXPIRES_AT);
    const fetchMock = mockFetch({ 'POST /api/quotes': () => json(201, { id: 'q1' }) });

    const result = await apiSend<{ id: string }>('POST', '/api/quotes', { title: 'A' });

    expect(result).toEqual({ id: 'q1' });
    const init = fetchMock.mock.calls[0]?.[1] as RequestInit;
    expect(init.method).toBe('POST');
    expect((init.headers as Record<string, string>).Authorization).toBe(`Bearer ${TOKEN}`);
    expect(JSON.parse(String(init.body))).toEqual({ title: 'A' });
  });

  it('turns a 400 with per-field errors into camelCase field messages', async () => {
    startSession(TOKEN, EXPIRES_AT);
    mockFetch({
      'POST /api/quotes': () =>
        json(400, {
          title: 'Validation',
          errors: [
            { property: 'Title', errors: ['Başlık gerekli.'] },
            { property: 'ValidUntil', errors: ['Geçerlilik tarihi gerekli.', 'İkinci'] },
          ],
        }),
    });

    const error = await apiSend('POST', '/api/quotes', {}).catch((e: unknown) => e);

    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).status).toBe(400);
    expect((error as ApiError).fieldErrors).toEqual({
      title: ['Başlık gerekli.'],
      validUntil: ['Geçerlilik tarihi gerekli.', 'İkinci'],
    });
  });

  it('keeps the detail of a business 400 and of the 409 conflict', async () => {
    startSession(TOKEN, EXPIRES_AT);
    mockFetch({
      'POST /api/customers': () => json(400, { detail: 'Bu adla kayıtlı bir müşteri zaten var.' }),
      'POST /api/quotes/q1/send': () =>
        json(409, { title: 'Conflict', detail: 'Teklif bu arada değişti. Yenileyip yeniden deneyin.' }),
    });

    const business = (await apiSend('POST', '/api/customers', {}).catch((e: unknown) => e)) as ApiError;
    const conflict = (await apiSend('POST', '/api/quotes/q1/send', { version: 1 }).catch(
      (e: unknown) => e,
    )) as ApiError;

    expect(business.detail).toBe('Bu adla kayıtlı bir müşteri zaten var.');
    expect(business.fieldErrors).toEqual({});
    expect(conflict.status).toBe(409);
    expect(conflict.detail).toBe('Teklif bu arada değişti. Yenileyip yeniden deneyin.');
  });

  it.each([403, 404, 500])('reports status %i as an ApiError', async (status) => {
    startSession(TOKEN, EXPIRES_AT);
    mockFetch({ 'PUT /api/quotes/q1': () => json(status, { title: 'x' }) });

    const error = (await apiSend('PUT', '/api/quotes/q1', {}).catch((e: unknown) => e)) as ApiError;

    expect(error.status).toBe(status);
  });

  it('ends the session on 401', async () => {
    startSession(TOKEN, EXPIRES_AT);
    mockFetch({ 'POST /api/quotes': () => json(401, { title: 'x' }) });

    await expect(apiSend('POST', '/api/quotes', {})).rejects.toBeInstanceOf(SessionExpiredError);
    expect(getToken()).toBeNull();
  });

  it('reports a network failure as status 0', async () => {
    startSession(TOKEN, EXPIRES_AT);
    mockFetch({ 'POST /api/quotes': () => Promise.reject(new TypeError('offline')) });

    const error = (await apiSend('POST', '/api/quotes', {}).catch((e: unknown) => e)) as ApiError;

    expect(error.status).toBe(0);
  });
});
