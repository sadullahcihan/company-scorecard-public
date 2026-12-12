const ROLE_LABELS: Readonly<Record<string, string>> = {
  Owner: 'Kurum Sahibi',
  Sales: 'Satış',
  Finance: 'Finans',
  Viewer: 'Görüntüleyici',
};

/** Turkish name of an API role (the API sends English names; Turkish exists only in the UI). */
export function roleLabel(role: string): string {
  return ROLE_LABELS[role] ?? role;
}

/** Upper case with Turkish rules (i → İ), never the invariant `toUpperCase` (T-4). */
export function upperTr(text: string): string {
  return text.toLocaleUpperCase('tr-TR');
}

/** Avatar initials: first letter of the first and last word of the user's name. */
export function initials(userName: string): string {
  const words = userName
    .trim()
    .split(/\s+/)
    .filter((word) => word.length > 0);
  if (words.length === 0) return '';
  const first = Array.from(words[0] ?? '')[0] ?? '';
  const last = words.length > 1 ? (Array.from(words[words.length - 1] ?? '')[0] ?? '') : '';
  return upperTr(first + last);
}

export function isOwner(role: string): boolean {
  return role === 'Owner';
}

/** Job writers: Owner and Finance (spec 0009, Requirement 14); Sales sees only their own jobs and cannot write. */
export function canWriteJobs(role: string | null | undefined): boolean {
  return role === 'Owner' || role === 'Finance';
}

/** Sales sees only the jobs they are responsible for, so the responsible filter is hidden. */
export function isSales(role: string | null | undefined): boolean {
  return role === 'Sales';
}

/** Quote writers: Owner and Sales (spec 0006, requirement 10); Finance and Viewer only read. */
export function canWriteQuotes(role: string | null | undefined): boolean {
  return role === 'Owner' || role === 'Sales';
}

/** Expense writers: Owner and Finance (spec 0010, requirement 11); Sales and Viewer only read. */
export function canWriteExpenses(role: string | null | undefined): boolean {
  return role === 'Owner' || role === 'Finance';
}
