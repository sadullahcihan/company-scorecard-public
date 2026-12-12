import { apiGet, apiSend } from './client';
import type {
  CloseBody,
  Customer,
  CustomerBody,
  CustomerList,
  PersonRef,
  QuoteDetail,
  QuoteFilterStatus,
  QuoteList,
  QuoteWriteBody,
  RevisionBody,
} from './types';

export const QUOTE_PAGE_SIZE = 50;
/** The customer picker lists the first 100 customers by title (plan 0006, Risks: customer picker). */
export const CUSTOMER_PICKER_SIZE = 100;

export interface QuoteListParams {
  readonly status: QuoteFilterStatus;
  readonly responsibleId: string;
  readonly search: string;
  readonly pageIndex: number;
}

/** `GET /api/quotes?status=&responsibleId=&search=&pageIndex=` — empty filters are left out. */
export function quoteListPath({ status, responsibleId, search, pageIndex }: QuoteListParams): string {
  const query = new URLSearchParams({ status });
  if (responsibleId !== '') query.set('responsibleId', responsibleId);
  if (search.trim() !== '') query.set('search', search.trim());
  query.set('pageIndex', String(pageIndex));
  return `/api/quotes?${query.toString()}`;
}

export const listQuotes = (params: QuoteListParams, signal?: AbortSignal) =>
  apiGet<QuoteList>(quoteListPath(params), signal);

export const getQuote = (id: string, signal?: AbortSignal) => apiGet<QuoteDetail>(`/api/quotes/${id}`, signal);

export const listResponsibles = (signal?: AbortSignal) => apiGet<PersonRef[]>('/api/quotes/responsibles', signal);

export const createQuote = (body: QuoteWriteBody) => apiSend<QuoteDetail>('POST', '/api/quotes', body);

export const updateQuote = (id: string, body: QuoteWriteBody, version: number) =>
  apiSend<QuoteDetail>('PUT', `/api/quotes/${id}`, { ...body, version });

export const sendQuote = (id: string, version: number) =>
  apiSend<QuoteDetail>('POST', `/api/quotes/${id}/send`, { version });

export const addRevision = (id: string, body: RevisionBody) =>
  apiSend<QuoteDetail>('POST', `/api/quotes/${id}/revisions`, body);

export const closeQuote = (id: string, body: CloseBody) =>
  apiSend<QuoteDetail>('POST', `/api/quotes/${id}/close`, body);

export const customerListPath = `/api/customers?pageIndex=0&pageSize=${CUSTOMER_PICKER_SIZE}`;

export const listCustomers = (signal?: AbortSignal) => apiGet<CustomerList>(customerListPath, signal);

export const createCustomer = (body: CustomerBody) => apiSend<Customer>('POST', '/api/customers', body);
