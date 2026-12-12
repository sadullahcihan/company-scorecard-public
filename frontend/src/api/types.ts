export type Role = 'Owner' | 'Sales' | 'Finance' | 'Viewer';

export interface Organization {
  readonly name: string;
  readonly timeZone: string;
  readonly currency: string;
}

/** `GET /api/me` (plan 0005, API contract). */
export interface Me {
  readonly userName: string;
  readonly email: string;
  readonly role: Role | string;
  readonly organization: Organization;
  /** Spec 0017: true until a user added by the Owner replaces the initial password; the session may then only do that. */
  readonly passwordChangeRequired: boolean;
}

/** `POST /api/auth/login` 200 body. */
export interface LoginResponse {
  readonly accessToken: string;
  readonly expiresAt: string;
}

/** Quote status as the API sends it (BR-2); Turkish names exist only in the UI. */
export type QuoteStatus = 'DRAFT' | 'SENT' | 'REVISED_SENT' | 'WON' | 'LOST' | 'ABANDONED';
export type LostReason = 'PRICE' | 'COMPETITOR' | 'TIMING' | 'OTHER';
export type CloseOutcome = 'WON' | 'LOST' | 'ABANDONED';
export type QuoteFilterStatus = 'open' | 'closed' | 'all';

export interface PersonRef {
  readonly id: string;
  readonly fullName: string;
}

export interface CustomerRef {
  readonly id: string;
  readonly title: string;
}

/** One row of `GET /api/quotes` (plan 0006, API contract). */
export interface QuoteListItem {
  readonly id: string;
  readonly number: string;
  readonly title: string;
  readonly customer: CustomerRef;
  readonly responsible: PersonRef;
  readonly currentRevision: number;
  readonly amount: number;
  readonly status: QuoteStatus;
  /** Days since the first sending (a draft: since creation); null when the quote is closed. */
  readonly ageDays: number | null;
  readonly isExpired: boolean;
  readonly validUntil: string;
  readonly lastChangedAt: string;
  readonly version: number;
  /** Why a LOST quote was lost; null for every other status (spec 0018, CB-13). */
  readonly lostReason: LostReason | null;
}

/** `GET /api/quotes` 200 body; `count` and `totalAmount` cover every matching quote, not the page. */
export interface QuoteList {
  readonly items: readonly QuoteListItem[];
  readonly index: number;
  readonly size: number;
  readonly count: number;
  readonly pages: number;
  readonly hasPrevious: boolean;
  readonly hasNext: boolean;
  readonly totalAmount: number;
}

export interface QuoteRevision {
  readonly number: number;
  readonly amount: number;
  readonly validUntil: string;
  readonly scopeNote: string | null;
  readonly changeNote: string | null;
  readonly createdAt: string;
  readonly createdBy: PersonRef;
  readonly isCurrent: boolean;
}

/** `GET /api/quotes/{id}` and the 200/201 body of every quote write. */
export interface QuoteDetail extends QuoteListItem {
  /** The job the quote became when it was won; null for other quotes and for a job the caller may not see (plan 0009). */
  readonly job: JobLink | null;
  readonly scopeNote: string | null;
  readonly createdAt: string;
  readonly sentAt: string | null;
  readonly closedAt: string | null;
  readonly closedBy: PersonRef | null;
  readonly lostNote: string | null;
  readonly contractAmount: number | null;
  readonly revisions: readonly QuoteRevision[];
}

export interface Customer {
  readonly id: string;
  readonly title: string;
  readonly contact: string | null;
  readonly tags: readonly string[];
}

export interface CustomerList {
  readonly items: readonly Customer[];
  readonly count: number;
  readonly hasNext: boolean;
}

/** `POST /api/quotes` and `PUT /api/quotes/{id}` body. `amount` is a number or null when the text did not parse. */
export interface QuoteWriteBody {
  readonly customerId: string | null;
  readonly title: string;
  readonly amount: number | null;
  readonly validUntil: string | null;
  readonly scopeNote: string | null;
}

export interface RevisionBody {
  readonly amount: number | null;
  readonly validUntil: string | null;
  readonly scopeNote: string | null;
  readonly changeNote: string;
  readonly version: number;
}

export interface CloseBody {
  readonly outcome: CloseOutcome;
  readonly lostReason?: LostReason;
  readonly lostNote?: string | null;
  readonly version: number;
}

export interface CustomerBody {
  readonly title: string;
  readonly contact: string | null;
  readonly tags: readonly string[];
}

/** The Karne period the page asks for (spec 0008); the API has no default and refuses any other value. */
export type KarnePeriodKey = 'month' | 'quarter' | 'year';

export interface KarneBucket {
  /** "0-30", "31-60" or "61+". */
  readonly bucket: string;
  readonly count: number;
  readonly amount: number;
}

export interface KarneTotal {
  readonly count: number;
  readonly amount: number;
}

/** `GET /api/scorecard/karne?period=` 200 body (plan 0008, API contract). Money is TRY excluding VAT; every figure is computed by the server. */
export interface KarneResponse {
  readonly period: { readonly key: KarnePeriodKey; readonly label: string; readonly from: string; readonly to: string };
  /** All quotes of the organization; 0 drives the "no quote at all" state. */
  readonly quoteCount: number;
  readonly open: {
    readonly count: number;
    readonly amount: number;
    readonly expiredCount: number;
    readonly aging: readonly KarneBucket[];
  };
  readonly won: KarneTotal;
  readonly lost: KarneTotal;
  readonly abandoned: KarneTotal;
  /** Null when no quote was won or lost in the period. */
  readonly winRatePercent: number | null;
  readonly year: {
    readonly year: number;
    readonly wonCount: number;
    /** `wonAmount` is null for a month that has not come yet. */
    readonly months: readonly { readonly month: number; readonly wonAmount: number | null }[];
  };
  /** Gelir − gider of the period (spec 0015, API v0.7); null for Sales: its figures are never sent. */
  readonly cashFlow: KarneCashFlow | null;
  /** Geciken tahsilat as of today, the same for every period. */
  readonly overdue: KarneOverdue;
  /** Hedefe göre durum of the period (spec 0016, API v0.8); null for Sales: no target, percentage or Tahsil edilen is ever sent to it. */
  readonly target: KarneTarget | null;
}

export type KarneTargetState = 'BELOW' | 'REACHED' | 'EXCEEDED' | 'NO_TARGET' | 'ZERO_TARGET';

/** The target band; every figure is the server's (the page only formats). `collected` is the same figure as `cashFlow.collected`. */
export interface KarneTarget {
  /** Sum of the period's months that have a target; null when none has. */
  readonly amount: number | null;
  readonly collected: number;
  /** Whole percent, may exceed 100; null without a target or with a ₺0 target. */
  readonly percent: number | null;
  /** Set when BELOW or REACHED. */
  readonly remaining: number | null;
  /** Set when EXCEEDED. */
  readonly exceededBy: number | null;
  readonly state: KarneTargetState;
  /** Last day of the period − today + 1 (organization time zone). */
  readonly daysLeft: number;
  readonly changedDuringPeriod: boolean;
  /** Month numbers (1–12) of the period without a target. */
  readonly monthsWithoutTarget: readonly number[];
}

export type KarneCashFlowNote = 'NEGATIVE' | 'NO_MOVEMENT' | 'NO_EXPENSE_YET';

export interface KarneCashFlow {
  readonly collected: number;
  readonly paidExpenses: number;
  /** Computed by the server (collected − paidExpenses); the page never subtracts. */
  readonly result: number;
  readonly note: KarneCashFlowNote | null;
}

export type KarneOverdueNote = 'NONE_OVERDUE' | 'NO_INVOICE_YET';

export interface KarneOverdue {
  readonly amount: number;
  readonly invoiceCount: number;
  readonly jobCount: number;
  /** Null when nothing is overdue. */
  readonly oldestDays: number | null;
  readonly note: KarneOverdueNote | null;
  /** OWN_JOBS for Sales ("Senin işlerin"). */
  readonly scope: 'ORGANIZATION' | 'OWN_JOBS';
}

/** The expense period the page asks for (spec 0010); `all` is "Tümü". The API requires it and guesses no default. */
export type ExpensePeriodKey = 'month' | 'quarter' | 'year' | 'all';
export type ExpensePaymentFilter = 'all' | 'paid' | 'toPay' | 'overdue';
/** Payment status as the API sends it; Turkish names exist only in the UI. */
export type PaymentStatus = 'PAID' | 'TO_PAY';

/** A job as the expense API names it; `number` is the stored `IS-NNN` (the page shows `İŞ-NNN`). */
export interface ExpenseJobRef {
  readonly id: string;
  readonly number: string;
  readonly title: string;
}

/** One row of `GET /api/expenses` (plan 0010, API contract). */
export interface ExpenseItem {
  readonly id: string;
  readonly expenseDate: string;
  readonly amount: number;
  readonly categoryId: string;
  readonly categoryName: string;
  readonly supplier: string | null;
  readonly note: string | null;
  readonly job: ExpenseJobRef | null;
  readonly paymentStatus: PaymentStatus;
  readonly paidOn: string | null;
  readonly dueOn: string | null;
  /** Computed by the server from today in the organization's zone; never stored. */
  readonly isOverdue: boolean;
  readonly overdueDays: number | null;
  readonly version: number;
}

export interface ExpenseCategoryTotal {
  readonly categoryId: string;
  readonly name: string;
  readonly count: number;
  readonly amount: number;
}

/** Totals of the whole filtered set (same on every page); the page only shows them. */
export interface ExpenseTotals {
  readonly count: number;
  readonly total: number;
  readonly paid: number;
  readonly toPay: number;
  readonly overdueAmount: number;
  readonly overdueCount: number;
  readonly byCategory: readonly ExpenseCategoryTotal[];
}

/** `GET /api/expenses` 200 body. `period.from` and `to` are null for `all`. */
export interface ExpenseList {
  readonly period: {
    readonly key: ExpensePeriodKey;
    readonly label: string;
    readonly from: string | null;
    readonly to: string | null;
  };
  readonly items: readonly ExpenseItem[];
  readonly count: number;
  readonly index: number;
  readonly size: number;
  readonly pages: number;
  readonly hasPrevious: boolean;
  readonly hasNext: boolean;
  readonly totals: ExpenseTotals;
}

/** `GET /api/expense-categories` row; `expenseCount` is null for Sales (it would reveal overhead). */
export interface ExpenseCategory {
  readonly id: string;
  readonly name: string;
  readonly expenseCount: number | null;
  readonly version: number;
}

/** `POST /api/expenses` and `PUT /api/expenses/{id}` body. `amount` is a number or null when the text did not parse. */
export interface ExpenseWriteBody {
  readonly expenseDate: string | null;
  readonly amount: number | null;
  readonly categoryId: string | null;
  readonly supplier: string | null;
  readonly note: string | null;
  readonly jobId: string | null;
  readonly paymentStatus: PaymentStatus;
  readonly paidOn: string | null;
  readonly dueOn: string | null;
}

// ---- İşler ve Gelir (plan 0009, API contract) ----

export interface JobLink {
  readonly id: string;
  readonly number: string;
}

export type JobStatus = 'ACTIVE' | 'COMPLETED';
export type JobFilterStatus = 'open' | 'closed' | 'all';
export type JobCollectionFilter = 'all' | 'overdue';
export type PlanItemType = 'INSTALLMENT' | 'PROGRESS_PAYMENT';
export type PlanItemState = 'PLANNED' | 'INVOICED' | 'PARTIALLY_COLLECTED' | 'COLLECTED';

/** One row of `GET /api/jobs`. Money is TRY excluding VAT, computed by the server. */
export interface JobListItem {
  readonly id: string;
  readonly number: string;
  readonly title: string;
  readonly customer: CustomerRef;
  readonly responsible: PersonRef;
  readonly quote: JobLink;
  readonly contractAmount: number;
  readonly invoicedAmount: number;
  readonly collectedAmount: number;
  readonly remainingAmount: number;
  readonly overdueAmount: number;
  readonly hasOverdue: boolean;
  readonly status: JobStatus;
  readonly hasPlan: boolean;
  readonly lastChangedAt: string;
}

export interface JobTotals {
  readonly contractAmount: number;
  readonly invoicedAmount: number;
  readonly collectedAmount: number;
  readonly overdueAmount: number;
  /** Number of matching jobs with an overdue invoice (spec 0018, CB-8). */
  readonly overdueJobCount: number;
}

/** `count` and `totals` cover every matching job, not the page. */
export interface JobList {
  readonly items: readonly JobListItem[];
  readonly index: number;
  readonly size: number;
  readonly count: number;
  readonly pages: number;
  readonly hasPrevious: boolean;
  readonly hasNext: boolean;
  readonly totals: JobTotals;
}

export interface JobCancellation {
  readonly at: string;
  readonly by: PersonRef;
  readonly reason: string;
}

export interface JobCollection {
  readonly id: string;
  readonly date: string;
  readonly amount: number;
  readonly note: string | null;
  readonly createdBy: PersonRef;
  readonly cancelled: JobCancellation | null;
}

export interface JobInvoice {
  readonly id: string;
  readonly number: string;
  readonly invoiceDate: string;
  readonly amount: number;
  readonly paymentTermDays: number;
  readonly dueDate: string;
  readonly collectedAmount: number;
  readonly remainingAmount: number;
  readonly isOverdue: boolean;
  readonly overdueDays: number;
  readonly createdBy: PersonRef;
  readonly cancelled: JobCancellation | null;
  readonly collections: readonly JobCollection[];
}

export interface JobPlanItem {
  readonly id: string;
  readonly position: number;
  readonly name: string;
  readonly type: PlanItemType;
  readonly expectedDate: string;
  readonly amount: number;
  readonly state: PlanItemState;
  readonly isPastExpectedDate: boolean;
  readonly collectedAmount: number;
  readonly remainingAmount: number;
  readonly invoices: readonly JobInvoice[];
}

/** An event of the job's history; `by` null = "Sistem". */
export interface JobHistoryEntry {
  readonly event: string;
  readonly detail: string | null;
  readonly at: string;
  readonly by: PersonRef | null;
}

/** `GET /api/jobs/by-number/{number}` and the 200 body of every job write. */
export interface JobDetail extends JobListItem {
  readonly paymentTermDays: number;
  readonly version: number;
  readonly planAmount: number;
  /** Contract minus plan: positive = the plan is short. */
  readonly planDifference: number;
  readonly planItems: readonly JobPlanItem[];
  readonly history: readonly JobHistoryEntry[];
}

export interface PlanItemBody {
  readonly id?: string;
  readonly name: string;
  readonly type: PlanItemType;
  readonly expectedDate: string | null;
  /** A number, or null when the text did not parse (the API answers with the field message). */
  readonly amount: number | null;
}

export interface PlanBody {
  readonly items: readonly PlanItemBody[];
  readonly version: number;
}

/** `POST /api/jobs/{id}/plan-items/{itemId}/invoice` — the amount is the item's own (spec 0009, requirement 6). */
export interface InvoiceBody {
  readonly number: string;
  readonly invoiceDate: string | null;
  readonly amount: number;
  readonly version: number;
}

/** `POST /api/jobs/{id}/invoices/{invoiceId}/collections`; `amount` null = the text did not parse. */
export interface CollectionBody {
  readonly date: string | null;
  readonly amount: number | null;
  readonly note: string | null;
  readonly version: number;
}

/** The body of both cancellations: a reason, 1–200 characters. */
export interface CancelBody {
  readonly reason: string;
  readonly version: number;
}

/** `PUT /api/jobs/{id}/payment-term`; `days` null = the text did not parse. */
export interface PaymentTermBody {
  readonly days: number | null;
  readonly version: number;
}

// ---- Hedefler (spec 0016, API contract v0.8) ----

/** One month of `GET /api/targets`: `target` null = no target; `collected` null = the month has not begun; the rest null when not computable. */
export interface TargetMonth {
  readonly month: number;
  readonly target: number | null;
  readonly collected: number | null;
  readonly difference: number | null;
  readonly percent: number | null;
  readonly inProgress: boolean;
  readonly previousYearCollected: number;
}

/** A quarter: sums of its months, computed by the server. */
export interface TargetQuarter extends Omit<TargetMonth, 'month'> {
  readonly quarter: number;
}

export interface TargetTotals {
  readonly target: number | null;
  readonly collected: number | null;
  readonly difference: number | null;
  readonly percent: number | null;
  readonly previousYearCollected: number;
}

/** One changed month of a save; `old` / `new` null = no target. */
export interface TargetChange {
  readonly month: number;
  readonly old: number | null;
  readonly new: number | null;
  readonly afterMonthStart: boolean;
}

export interface TargetHistoryGroup {
  /** UTC instant of the save. */
  readonly savedAt: string;
  readonly actorName: string | null;
  readonly changes: readonly TargetChange[];
}

/** `GET /api/targets?year=` and `PUT /api/targets/{year}` 200 body. `version` null = no target was ever saved for the year. */
export interface TargetYear {
  readonly year: number;
  /** Previous, current and next calendar year. */
  readonly years: readonly number[];
  readonly canEdit: boolean;
  readonly version: number | null;
  readonly monthsWithTarget: number;
  readonly totals: TargetTotals;
  readonly months: readonly TargetMonth[];
  readonly quarters: readonly TargetQuarter[];
  /** Newest first. */
  readonly history: readonly TargetHistoryGroup[];
  /** Months the save changed (empty on a read and on "Değişiklik yok."). */
  readonly changedMonths: readonly number[];
}

/** `PUT /api/targets/{year}` body: all twelve months; `amount` null = no target. */
export interface TargetYearBody {
  readonly version: number | null;
  readonly months: readonly { readonly month: number; readonly amount: number | null }[];
}
