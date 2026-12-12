import { describe, expect, it } from 'vitest';
import { startSession } from '../auth/session';
import { EXPIRES_AT, TOKEN, bodyOf, json, mockFetch, problem } from '../test/helpers';
import {
  ORG_SETTINGS,
  ORG_SETTINGS_SAVED,
  ORG_USERS,
  SETTINGS_SAVE_URL,
  SETTINGS_URL,
  USERS_URL,
} from '../test/settingsFixtures';
import { ApiError } from './client';
import { getOrganizationSettings, getOrganizationUsers, updateOrganizationSettings } from './organization';

describe('organization api', () => {
  it('reads_settings_and_users_from_the_contract_paths', async () => {
    startSession(TOKEN, EXPIRES_AT);
    const fetchMock = mockFetch({
      [SETTINGS_URL]: () => json(200, ORG_SETTINGS),
      [USERS_URL]: () => json(200, ORG_USERS),
    });

    expect(await getOrganizationSettings()).toEqual(ORG_SETTINGS);
    expect(await getOrganizationUsers()).toEqual(ORG_USERS);
    expect(fetchMock).toHaveBeenCalledTimes(2);
  });

  it('puts_only_name_month_and_version_and_returns_the_saved_shape', async () => {
    startSession(TOKEN, EXPIRES_AT);
    const fetchMock = mockFetch({ [SETTINGS_SAVE_URL]: () => json(200, ORG_SETTINGS_SAVED) });

    const saved = await updateOrganizationSettings({
      name: 'Boreas Mühendislik ve Enerji A.Ş.',
      fiscalYearStartMonth: 4,
      version: 3,
    });

    expect(saved).toEqual(ORG_SETTINGS_SAVED);
    expect(bodyOf(fetchMock, 0)).toEqual({
      name: 'Boreas Mühendislik ve Enerji A.Ş.',
      fiscalYearStartMonth: 4,
      version: 3,
    });
  });

  it('a_409_comes_back_as_an_api_error_with_the_status', async () => {
    startSession(TOKEN, EXPIRES_AT);
    mockFetch({ [SETTINGS_SAVE_URL]: () => problem(409, 'Conflict') });

    await expect(updateOrganizationSettings({ name: 'X', fiscalYearStartMonth: 1, version: 1 })).rejects.toMatchObject({
      status: 409,
    } satisfies Partial<ApiError>);
  });
});
