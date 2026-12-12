import { apiSend } from './client';
import type { LoginResponse } from './types';

/** The body of `PUT /api/me/password` (spec 0017): the caller's own password only — no user or organization id is ever sent. */
export interface ChangePasswordBody {
  readonly currentPassword: string;
  readonly newPassword: string;
  readonly newPasswordRepeat: string;
}

/**
 * Changes the signed-in user's password (Hesabım and the forced change at first sign-in). The answer is a replacement
 * token with a fresh lifetime (plan R3): the old one stops working because the change ends every session of the user.
 */
export function changePassword(body: ChangePasswordBody): Promise<LoginResponse> {
  return apiSend<LoginResponse>('PUT', '/api/me/password', body);
}
