import type { OrganizationSettings, OrganizationUser, OrganizationUsers, UsersChanged } from '../api/organization';

export const SETTINGS_URL = 'GET /api/organization/settings';
export const SETTINGS_SAVE_URL = 'PUT /api/organization/settings';
export const USERS_URL = 'GET /api/organization/users';

/** Mockup tab "Dolu (Kurum Sahibi)": Boreas Mühendislik A.Ş., fiscal year from Ocak, version 3. */
export const ORG_SETTINGS: OrganizationSettings = {
  name: 'Boreas Mühendislik A.Ş.',
  fiscalYearStartMonth: 1,
  timeZone: 'Europe/Istanbul',
  currency: 'TRY',
  version: 3,
};

export function orgSettings(overrides: Partial<OrganizationSettings> = {}): OrganizationSettings {
  return { ...ORG_SETTINGS, ...overrides };
}

/** The mockup's saved state after "Kaydedildi": new name, Nisan, next version. */
export const ORG_SETTINGS_SAVED: OrganizationSettings = orgSettings({
  name: 'Boreas Mühendislik ve Enerji A.Ş.',
  fiscalYearStartMonth: 4,
  version: 4,
});

export function orgUser(overrides: Partial<OrganizationUser> = {}): OrganizationUser {
  return {
    id: 'u-selim',
    fullName: 'Selim Boreas',
    email: 'selim@boreas.example',
    role: 'Owner',
    status: 'Active',
    version: 1,
    isCurrentUser: false,
    ...overrides,
  };
}

/** The mockup's six users in the API's order: role rank, then Turkish name order ("Aydın" before "Çelik"). */
export const ORG_USER_ITEMS: readonly OrganizationUser[] = [
  orgUser({ isCurrentUser: true }),
  orgUser({ id: 'u-derya', fullName: 'Derya Yıldız', email: 'derya@boreas.example' }),
  orgUser({ id: 'u-mert', fullName: 'Mert Aydın', email: 'mert@boreas.example', role: 'Sales' }),
  orgUser({ id: 'u-burak', fullName: 'Burak Çelik', email: 'burak@boreas.example', role: 'Sales' }),
  orgUser({ id: 'u-ceren', fullName: 'Ceren Aksoy', email: 'ceren@boreas.example', role: 'Finance' }),
  orgUser({ id: 'u-ayse', fullName: 'Ayşe Kara', email: 'ayse@boreas.example', role: 'Viewer' }),
];

export function orgUsers(items: readonly OrganizationUser[] = ORG_USER_ITEMS): OrganizationUsers {
  return {
    items,
    count: items.length,
    ownerCount: items.filter((user) => user.role === 'Owner' && user.status === 'Active').length,
    deactivatedCount: items.filter((user) => user.status === 'Deactivated').length,
  };
}

/** `GET /api/organization/users` body of the mockup: 6 users, 2 owners. */
export const ORG_USERS: OrganizationUsers = orgUsers();

/** The answer of a user write: the whole list and the user it was about. */
export function usersChanged(items: readonly OrganizationUser[], changedUserId: string): UsersChanged {
  return { ...orgUsers(items), changedUserId };
}

export const USER_ADD_URL = 'POST /api/organization/users';
export const userRoleUrl = (id: string) => `PUT /api/organization/users/${id}/role`;
export const userDeactivateUrl = (id: string) => `POST /api/organization/users/${id}/deactivate`;
export const userResetUrl = (id: string) => `POST /api/organization/users/${id}/password-reset`;
export const userReactivateUrl = (id: string) => `POST /api/organization/users/${id}/reactivate`;

/** A deactivated user as the list shows one (muted, "PASİF"). */
export const DEACTIVATED_USER: OrganizationUser = orgUser({
  id: 'u-cem',
  fullName: 'Cem Eski',
  email: 'cem@boreas.example',
  role: 'Viewer',
  status: 'Deactivated',
  version: 3,
});

/** The mockup's six users and one deactivated user after them. */
export const ORG_USER_ITEMS_WITH_DEACTIVATED: readonly OrganizationUser[] = [...ORG_USER_ITEMS, DEACTIVATED_USER];

/** A ProblemDetails body of a 400 on one field (PascalCase property, as the API sends it). */
export function fieldProblemBody(property: string, message: string) {
  return {
    type: 'about:blank',
    title: 'Validation',
    status: 400,
    detail: 'Doğrulama hatası',
    errors: [{ property, errors: [message] }],
  };
}

/** A ProblemDetails body with a plain `detail`. */
export function detailProblemBody(status: number, detail: string) {
  return { type: 'about:blank', title: 'Problem', status, detail };
}
