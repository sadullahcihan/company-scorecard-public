import { ApiError } from '../../api/client';
import { NO_PROBLEM, toFormProblem, type FormProblem } from '../quotes/formErrors';

export const EXPENSE_NOT_FOUND_MESSAGE = 'Kayıt bulunamadı. Sayfayı yenileyip yeniden dene.';

/** The expense forms' failed write as form state: `toFormProblem` of the quotes forms, with a 404 text that names no quote. */
export function toExpenseProblem(error: unknown, known: readonly string[]): FormProblem {
  if (error instanceof ApiError && error.status === 404) return { ...NO_PROBLEM, summary: EXPENSE_NOT_FOUND_MESSAGE };
  return toFormProblem(error, known);
}
