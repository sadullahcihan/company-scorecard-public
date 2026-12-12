/** The password rules of spec 0017, requirement 3 — the same as the server's (ChangeOwnPasswordCommandValidator). */
export const PASSWORD_MIN = 10;
export const PASSWORD_MAX = 128;

export const PASSWORD_MESSAGES = {
  currentRequired: 'Mevcut şifreni yaz.',
  tooShort: 'Şifre en az 10 karakter olmalı.',
  tooLong: 'Şifre en çok 128 karakter olabilir.',
  sameAsCurrent: 'Yeni şifre mevcut şifreyle aynı olamaz.',
  repeatDiffers: 'Şifreler aynı değil.',
} as const;

export type PasswordFieldName = 'currentPassword' | 'newPassword' | 'newPasswordRepeat';

/** Field order: the first refused field takes the focus. */
export const PASSWORD_FIELDS: readonly PasswordFieldName[] = ['currentPassword', 'newPassword', 'newPasswordRepeat'];

export type PasswordValues = Readonly<Record<PasswordFieldName, string>>;
export type PasswordErrors = Partial<Record<PasswordFieldName, string>>;

export const EMPTY_PASSWORDS: PasswordValues = { currentPassword: '', newPassword: '', newPasswordRepeat: '' };

/**
 * One message per refused field. Nothing is trimmed (leading and trailing spaces are part of a password); the length is
 * counted in UTF-16 units as the server counts it; there is no composition rule.
 */
export function checkPasswords(values: PasswordValues): PasswordErrors {
  const errors: PasswordErrors = {};
  if (values.currentPassword.length === 0) errors.currentPassword = PASSWORD_MESSAGES.currentRequired;
  if (values.newPassword.length < PASSWORD_MIN) errors.newPassword = PASSWORD_MESSAGES.tooShort;
  else if (values.newPassword.length > PASSWORD_MAX) errors.newPassword = PASSWORD_MESSAGES.tooLong;
  else if (values.currentPassword.length > 0 && values.newPassword === values.currentPassword) {
    errors.newPassword = PASSWORD_MESSAGES.sameAsCurrent;
  }
  if (values.newPasswordRepeat !== values.newPassword) errors.newPasswordRepeat = PASSWORD_MESSAGES.repeatDiffers;
  return errors;
}

export function firstRefused(errors: PasswordErrors): PasswordFieldName | null {
  return PASSWORD_FIELDS.find((field) => errors[field] !== undefined) ?? null;
}
