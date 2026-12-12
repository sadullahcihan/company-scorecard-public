/**
 * The address shape of spec 0012 (requirement 3), mirrored by the server's validator: one "@", a non-empty local part,
 * a domain with a dot that neither starts nor ends with one, and no white space. The text is checked after trimming.
 */
export function emailShapeOk(email: string): boolean {
  const text = email.trim();
  if (/\s/u.test(text)) return false;
  const at = text.indexOf('@');
  if (at <= 0 || at !== text.lastIndexOf('@')) return false;
  const domain = text.slice(at + 1);
  return domain.includes('.') && !domain.startsWith('.') && !domain.endsWith('.');
}
