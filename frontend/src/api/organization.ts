import { apiGet, apiSend } from './client';

// Plan 0011, API contract v0.6; plan 0012 adds v0.7 (user status, version and the four user writes). The types live here in phase A (A-2): `types.ts` is also changed by 0009 and 0010.

/** `GET` / `PUT /api/organization/settings` 200 body. `timeZone` and `currency` are facts, never sent back. */
export interface OrganizationSettings {
  readonly name: string;
  /** 1 = Ocak … 12 = Aralık. */
  readonly fiscalYearStartMonth: number;
  readonly timeZone: string;
  readonly currency: string;
  readonly version: number;
}

/** `PUT /api/organization/settings` body; the organization comes from the token, never from the body. */
export interface OrganizationSettingsBody {
  readonly name: string;
  readonly fiscalYearStartMonth: number;
  readonly version: number;
}

/** A user's status; the English enum name. */
export type UserStatus = 'Active' | 'Deactivated';

/** One row of `GET /api/organization/users`; nothing else per user (no hash, salt, token or timestamps). */
export interface OrganizationUser {
  readonly id: string;
  readonly fullName: string;
  readonly email: string;
  /** The English enum name (`Owner`, `Sales`, `Finance`, `Viewer`). */
  readonly role: string;
  readonly status: UserStatus;
  /** The user's access version: a role or status change must carry it back (409 when it moved on). */
  readonly version: number;
  readonly isCurrentUser: boolean;
}

/** `GET /api/organization/users` 200 body; the counts come from the API, not from the page. `ownerCount` counts active Owners only. */
export interface OrganizationUsers {
  readonly items: readonly OrganizationUser[];
  readonly count: number;
  readonly ownerCount: number;
  readonly deactivatedCount: number;
}

/** What every user write answers: the whole list as the server orders and counts it, and the user it was about. */
export interface UsersChanged extends OrganizationUsers {
  readonly changedUserId: string;
}

/** `POST /api/organization/users` body. The organization comes from the token, never from the body. */
export interface AddUserBody {
  readonly fullName: string;
  readonly email: string;
  readonly role: string;
  readonly password: string;
}

export const getOrganizationSettings = (signal?: AbortSignal) =>
  apiGet<OrganizationSettings>('/api/organization/settings', signal);

export const updateOrganizationSettings = (body: OrganizationSettingsBody) =>
  apiSend<OrganizationSettings>('PUT', '/api/organization/settings', body);

export const getOrganizationUsers = (signal?: AbortSignal) =>
  apiGet<OrganizationUsers>('/api/organization/users', signal);

export const addUser = (body: AddUserBody) => apiSend<UsersChanged>('POST', '/api/organization/users', body);

export const changeUserRole = (id: string, role: string, version: number) =>
  apiSend<UsersChanged>('PUT', `/api/organization/users/${id}/role`, { role, version });

export const deactivateUser = (id: string, version: number) =>
  apiSend<UsersChanged>('POST', `/api/organization/users/${id}/deactivate`, { version });

/** `POST …/password-reset` (spec 0019, API v0.10): the Owner's temporary password for another active user; the answer is the refreshed list. */
export const resetUserPassword = (id: string, version: number, temporaryPassword: string) =>
  apiSend<UsersChanged>('POST', `/api/organization/users/${id}/password-reset`, { version, temporaryPassword });

export const reactivateUser = (id: string, version: number) =>
  apiSend<UsersChanged>('POST', `/api/organization/users/${id}/reactivate`, { version });
