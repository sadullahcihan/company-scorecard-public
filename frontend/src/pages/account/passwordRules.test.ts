import { describe, expect, it } from 'vitest';
import { PASSWORD_MESSAGES, checkPasswords, firstRefused } from './passwordRules';

const ok = { currentPassword: 'eski-sifre-123', newPassword: 'yeni-sifre-1234', newPasswordRepeat: 'yeni-sifre-1234' };

// Spec 0017, requirement 3 / AC-2: the same rules as the server validator (ChangeOwnPasswordValidatorTests).
describe('passwordRules', () => {
  it('AC2_valid_passwords_pass', () => {
    expect(checkPasswords(ok)).toEqual({});
  });

  it('AC2_lengths_9_10_128_129', () => {
    const at = (n: number) => checkPasswords({ ...ok, newPassword: 'a'.repeat(n), newPasswordRepeat: 'a'.repeat(n) });
    expect(at(9).newPassword).toBe(PASSWORD_MESSAGES.tooShort);
    expect(at(10)).toEqual({});
    expect(at(128)).toEqual({});
    expect(at(129).newPassword).toBe(PASSWORD_MESSAGES.tooLong);
  });

  it('AC2_spaces_are_part_of_the_password_not_trimmed', () => {
    const spaced = '  yeni sifre  ';
    expect(checkPasswords({ ...ok, newPassword: spaced, newPasswordRepeat: spaced })).toEqual({});
    expect(checkPasswords({ ...ok, newPassword: spaced, newPasswordRepeat: spaced.trim() }).newPasswordRepeat).toBe(
      PASSWORD_MESSAGES.repeatDiffers,
    );
    // 9 visible characters plus a trailing space is 10: allowed.
    expect(checkPasswords({ ...ok, newPassword: 'abcdefghi ', newPasswordRepeat: 'abcdefghi ' })).toEqual({});
  });

  it('AC2_current_required_same_as_current_and_repeat', () => {
    const errors = checkPasswords({
      currentPassword: '',
      newPassword: 'yeni-sifre-1234',
      newPasswordRepeat: 'baska-sifre-12',
    });
    expect(errors).toEqual({
      currentPassword: PASSWORD_MESSAGES.currentRequired,
      newPasswordRepeat: PASSWORD_MESSAGES.repeatDiffers,
    });
    expect(firstRefused(errors)).toBe('currentPassword');
    expect(
      checkPasswords({ ...ok, newPassword: ok.currentPassword, newPasswordRepeat: ok.currentPassword }).newPassword,
    ).toBe(PASSWORD_MESSAGES.sameAsCurrent);
  });
});
