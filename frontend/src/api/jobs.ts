import { apiGet, apiSend } from './client';
import type {
  CancelBody,
  CollectionBody,
  InvoiceBody,
  JobCollectionFilter,
  JobDetail,
  JobFilterStatus,
  JobList,
  PaymentTermBody,
  PlanBody,
} from './types';

export const JOB_PAGE_SIZE = 50;

export interface JobListParams {
  readonly status: JobFilterStatus;
  readonly responsibleId: string;
  readonly collection: JobCollectionFilter;
  readonly search: string;
  readonly pageIndex: number;
}

/** `GET /api/jobs?status=&responsibleId=&collection=&search=&pageIndex=` — empty filters are left out. */
export function jobListPath({ status, responsibleId, collection, search, pageIndex }: JobListParams): string {
  const query = new URLSearchParams({ status });
  if (responsibleId !== '') query.set('responsibleId', responsibleId);
  if (collection !== 'all') query.set('collection', collection);
  if (search.trim() !== '') query.set('search', search.trim());
  query.set('pageIndex', String(pageIndex));
  return `/api/jobs?${query.toString()}`;
}

export const listJobs = (params: JobListParams, signal?: AbortSignal) => apiGet<JobList>(jobListPath(params), signal);

export const getJobByNumber = (number: string, signal?: AbortSignal) =>
  apiGet<JobDetail>(`/api/jobs/by-number/${encodeURIComponent(number)}`, signal);

export const getNextJobNumber = (signal?: AbortSignal) => apiGet<{ number: string }>('/api/jobs/next-number', signal);

export const savePlan = (id: string, body: PlanBody) => apiSend<JobDetail>('PUT', `/api/jobs/${id}/plan`, body);

export const recordInvoice = (jobId: string, itemId: string, body: InvoiceBody) =>
  apiSend<JobDetail>('POST', `/api/jobs/${jobId}/plan-items/${itemId}/invoice`, body);

export const recordCollection = (jobId: string, invoiceId: string, body: CollectionBody) =>
  apiSend<JobDetail>('POST', `/api/jobs/${jobId}/invoices/${invoiceId}/collections`, body);

export const cancelInvoice = (jobId: string, invoiceId: string, body: CancelBody) =>
  apiSend<JobDetail>('POST', `/api/jobs/${jobId}/invoices/${invoiceId}/cancel`, body);

export const cancelCollection = (jobId: string, collectionId: string, body: CancelBody) =>
  apiSend<JobDetail>('POST', `/api/jobs/${jobId}/collections/${collectionId}/cancel`, body);

export const changePaymentTerm = (jobId: string, body: PaymentTermBody) =>
  apiSend<JobDetail>('PUT', `/api/jobs/${jobId}/payment-term`, body);
