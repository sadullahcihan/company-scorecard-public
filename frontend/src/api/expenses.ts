import { apiGet, apiSend } from './client';
import type {
  ExpenseCategory,
  ExpenseItem,
  ExpenseJobRef,
  ExpenseList,
  ExpensePaymentFilter,
  ExpensePeriodKey,
  ExpenseWriteBody,
} from './types';

export const EXPENSE_PAGE_SIZE = 50;

export interface ExpenseListParams {
  readonly period: ExpensePeriodKey;
  readonly categoryId: string;
  readonly payment: ExpensePaymentFilter;
  /** '' = every job, 'general' = only expenses without a job, otherwise a job id. */
  readonly jobId: string;
  readonly search: string;
  readonly pageIndex: number;
}

/** `GET /api/expenses?period=&categoryId=&payment=&jobId=&search=&pageIndex=` — the period is required, empty filters are left out. */
export function expenseListPath({ period, categoryId, payment, jobId, search, pageIndex }: ExpenseListParams): string {
  const query = new URLSearchParams({ period });
  if (categoryId !== '') query.set('categoryId', categoryId);
  if (payment !== 'all') query.set('payment', payment);
  if (jobId !== '') query.set('jobId', jobId);
  if (search.trim() !== '') query.set('search', search.trim());
  query.set('pageIndex', String(pageIndex));
  return `/api/expenses?${query.toString()}`;
}

export const listExpenses = (params: ExpenseListParams, signal?: AbortSignal) =>
  apiGet<ExpenseList>(expenseListPath(params), signal);

export const EXPENSE_JOBS_PATH = '/api/expenses/jobs';
export const listExpenseJobs = (signal?: AbortSignal) => apiGet<ExpenseJobRef[]>(EXPENSE_JOBS_PATH, signal);

export const createExpense = (body: ExpenseWriteBody) => apiSend<ExpenseItem>('POST', '/api/expenses', body);

export const updateExpense = (id: string, body: ExpenseWriteBody, version: number) =>
  apiSend<ExpenseItem>('PUT', `/api/expenses/${id}`, { ...body, version });

export const markExpensePaid = (id: string, paidOn: string | null, version: number) =>
  apiSend<ExpenseItem>('POST', `/api/expenses/${id}/pay`, { paidOn, version });

export const deleteExpense = (id: string, version: number) =>
  apiSend<void>('DELETE', `/api/expenses/${id}?version=${version}`);

export const EXPENSE_CATEGORIES_PATH = '/api/expense-categories';
export const listExpenseCategories = (signal?: AbortSignal) =>
  apiGet<ExpenseCategory[]>(EXPENSE_CATEGORIES_PATH, signal);

export const createExpenseCategory = (name: string) =>
  apiSend<ExpenseCategory>('POST', EXPENSE_CATEGORIES_PATH, { name });

export const renameExpenseCategory = (id: string, name: string, version: number) =>
  apiSend<ExpenseCategory>('PUT', `${EXPENSE_CATEGORIES_PATH}/${id}`, { name, version });

export const deleteExpenseCategory = (id: string, version: number) =>
  apiSend<void>('DELETE', `${EXPENSE_CATEGORIES_PATH}/${id}?version=${version}`);
