import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { Mock } from 'vitest';
import { OWNER_ME, json, mockFetch, renderApp, type Handler } from './helpers';
import { ORG_SETTINGS, ORG_USERS, SETTINGS_URL, USERS_URL } from './settingsFixtures';

/** The three GETs Ayarlar makes for an Owner, plus the routes of the test. */
export function ownerRoutes(extra: Record<string, Handler | Handler[]> = {}): Record<string, Handler | Handler[]> {
  return {
    'GET /api/me': () => json(200, OWNER_ME),
    [SETTINGS_URL]: () => json(200, ORG_SETTINGS),
    [USERS_URL]: () => json(200, ORG_USERS),
    ...extra,
  };
}

/** Opens Ayarlar as the Owner and waits for the user table. */
export async function openSettings(routes: Record<string, Handler | Handler[]>) {
  const fetchMock = mockFetch(routes);
  const user = userEvent.setup();
  renderApp('/ayarlar', { signedIn: true });
  await screen.findByRole('table', { name: 'Kurumun kullanıcıları' });
  return { user, fetchMock };
}

/** The JSON bodies sent to one route ("METHOD /path"), in order. */
export function sentTo(fetchMock: Mock, route: string): unknown[] {
  return fetchMock.mock.calls
    .filter(
      (call) => `${((call[1] as RequestInit | undefined)?.method ?? 'GET').toUpperCase()} ${String(call[0])}` === route,
    )
    .map((call) => JSON.parse(String((call[1] as RequestInit).body)) as unknown);
}

/** How many times one route ("METHOD /path") was requested. */
export function callsTo(fetchMock: Mock, route: string): number {
  return fetchMock.mock.calls.filter(
    (call) => `${((call[1] as RequestInit | undefined)?.method ?? 'GET').toUpperCase()} ${String(call[0])}` === route,
  ).length;
}
