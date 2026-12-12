import { ApiError } from '../../api/client';

/** What a form shows after a failed write: the summary, one message per field, or the conflict. */
export interface FormProblem {
  readonly summary: string | null;
  readonly fields: Readonly<Record<string, string>>;
  readonly conflict: boolean;
}

export const NO_PROBLEM: FormProblem = { summary: null, fields: {}, conflict: false };

export const FORBIDDEN_MESSAGE = 'Bu işlem için yetkin yok.';
export const NOT_FOUND_MESSAGE = 'Teklif bulunamadı. Sayfayı yenileyip yeniden dene.';
export const UNAVAILABLE_MESSAGE = 'İşlem şu an tamamlanamadı. Biraz sonra yeniden dene.';

/**
 * Turns a failed write into form state (spec 0006, AC-2, AC-7, AC-10): 400 per-field messages for the
 * fields the form shows (`known`), 409 as the conflict, 403 and 404 as plain messages.
 */
export function toFormProblem(error: unknown, known: readonly string[]): FormProblem {
  if (!(error instanceof ApiError)) return { ...NO_PROBLEM, summary: UNAVAILABLE_MESSAGE };
  if (error.status === 409) return { summary: null, fields: {}, conflict: true };
  if (error.status === 403) return { ...NO_PROBLEM, summary: FORBIDDEN_MESSAGE };
  if (error.status === 404) return { ...NO_PROBLEM, summary: NOT_FOUND_MESSAGE };
  if (error.status !== 400) return { ...NO_PROBLEM, summary: UNAVAILABLE_MESSAGE };

  const fields: Record<string, string> = {};
  const other: string[] = [];
  for (const [property, messages] of Object.entries(error.fieldErrors)) {
    const first = messages[0];
    if (first === undefined) continue;
    if (known.includes(property)) fields[property] = first;
    else other.push(first);
  }
  if (error.detail !== null && Object.keys(error.fieldErrors).length === 0) other.push(error.detail);
  const count = Object.keys(fields).length;
  const parts: string[] = [];
  if (count > 0) parts.push(`Formda ${count} hata var. Düzeltip yeniden dene.`);
  parts.push(...other);
  return { summary: parts.length > 0 ? parts.join(' ') : UNAVAILABLE_MESSAGE, fields, conflict: false };
}

/** The summary for fields the form refused before sending anything. */
export function localProblem(fields: Record<string, string>): FormProblem {
  const count = Object.keys(fields).length;
  return { summary: `Formda ${count} hata var. Düzeltip yeniden dene.`, fields, conflict: false };
}
