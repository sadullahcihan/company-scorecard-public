# Domain

> Source: `sirket-karnesi-domain-brief.pdf` (domain brief v1.0, Dec 2026), decided at bootstrap
> 2026-12-06. Where this file and the brief differ, this file wins (it records the decisions).

**Founding principle:** target actuals are never typed in — they flow from the chain. A design that
makes the user enter the same fact twice turns the product into an Excel copy and is rejected.
The product is not a CRM (no activity history, marketing) and not accounting (no VAT, no official ledger;
an invoice is only a tracked number, date and amount on a plan item). Amounts are management figures, **excluding VAT**, in one currency per organization.

**Chain:** Quote (versioned) —won→ Job —plan→ Plan items —invoice→ collection → Actual → Target comparison.

## Ubiquitous language

| Term (code) | Turkish (UI) | Meaning | Notes / not to be confused with |
|---|---|---|---|
| Organization | Kurum | The tenant: name, currency (one), fiscal-year start (a month 1–12, default Ocak; stored only, spec 0011; the Karne and Hedefler still use calendar periods, spec 0016), time zone (default `Europe/Istanbul`), expense categories | All tenant data hangs off it; full isolation |
| User | Kullanıcı | A person in one organization with one role: `Owner`, `Sales`, `Finance`, `Viewer` | Roles: `docs/security.md`. Status `Active` or `Deactivated` (spec 0012): a deactivated user cannot sign in, keeps account, role, password and responsible links |
| Customer | Müşteri | Light card: title, contact, tags. The anchor quotes and jobs attach to | Deliberately no CRM depth |
| Quote | Teklif | An offer to a customer, id `TKF-YYYY-NNN`, with a status and a revision chain | Not a Job; a revision is not a new quote |
| QuoteRevision | Revizyon | Append-only version R0, R1, … of a quote: amount, scope note, date | The latest revision is the current one |
| Pipeline | Teklif Hattı | The set of open quotes (DRAFT, SENT, REVISED_SENT), their age and status | |
| Win rate | Kazanma oranı | WON / (WON + LOST) over a period | ABANDONED is excluded |
| Job | İş (sözleşme) | A contract from a won quote (v1; opening one directly is deferred). Id stored `IS-NNN`, shown `İŞ-NNN` | Contract amount = won quote's latest revision |
| Plan item | Gelir Planı Kalemi | A taksit or hakediş of a job: name, type, expected date, amount; the items sum to the contract amount | Replaces month-based revenue lines |
| Invoice | Fatura | A tracked number, date and amount of one plan item (the item's full amount); never edited, cancelled once with a reason | Not an accounting document |
| Payment term | Vade günü | Days after the invoice date until payment is due; per job, copied onto each invoice when it is recorded | Changing it affects later invoices only |
| Collection | Tahsilat | Cash in against an invoice, with a date and optional note; may be partial; never edited, cancelled once with a reason | Belongs to an invoice, not to a plan item |
| Overdue | Geciken tahsilat | An invoice with a remaining amount whose due date has passed (today in the organization's zone) — **computed, not stored** | Not a status value |
| Expense | Gider | Date, category, amount (TRY excl. VAT), supplier, note, payment status (paid / to pay), paid-on or due-on, optional job link; recurrence is not built (BR-12, backlog) | Belongs to the organization; linked to a job it is that job's cost, otherwise general overhead (genel gider) |
| Target | Hedef | Amount per (organization, calendar month, metric), whole liras 0–999.999.999; v1 metric: `COLLECTED_REVENUE` only. A month may have no target; ₺0 is a target, not "none" (spec 0016) | Quarter/year = sum of the months that have one; stored fact, every figure built from it derived at read time (BR-15) |
| Target history | Hedef geçmişi | One append-only event-log record per changed month of a save (set, changed, cleared): month, old, new, actor, time; "ay başladıktan sonra" when recorded on or after the month's first day (spec 0016) | BR-11, BR-14 |
| Hedefler | Hedefler | The screen where the Owner sets a calendar year's monthly targets beside the year's and last year's Tahsil edilen (non-cancelled collections by collection date, the Karne's definition) | Spec 0016 |
| Actual | Gerçekleşme | Sum of COLLECTED revenue lines in a period (cash basis) | Never entered manually |
| EventLog | Olay kaydı | Append-only record of state transitions, revisions, target changes, edits: entity, event, actor, time | |
| Scorecard | Karne | Computed view: target vs actual, open pipeline, revenue − expense, overdue, 3-month projection | Not an entity, never stored |
| Period | Dönem | A calendar month `YYYY-MM` (value object) | |

## Business rules

- **BR-1:** Quote ids are `TKF-YYYY-NNN`, job ids `IS-NNN` (displayed `İŞ-NNN`); sequences are per organization.
- **BR-2:** Quote statuses: `DRAFT → SENT → (REVISED_SENT) → WON | LOST | ABANDONED`; any other transition is rejected.
- **BR-3:** Revisions are append-only (R0, R1, …); an old revision is never changed or deleted; the current amount is the latest revision's. R0 is stored when the quote leaves DRAFT (a draft's edits overwrite the quote's own fields); from then on `quote_revisions` and `event_logs` refuse UPDATE/DELETE/TRUNCATE by trigger and in the DbContext (spec 0006).
- **BR-4:** A LOST quote closes with a reason code: `PRICE | COMPETITOR | TIMING | OTHER`.
- **BR-5:** A WON quote converts to a job whose contract amount is the latest revision's amount. Opening a job without a quote is deferred (spec 0009): in v1 a job exists only from a won quote.
- **BR-6:** Job status is computed: AKTİF, or TAMAMLANDI when a plan exists, its sum equals the contract and every item is fully collected. CANCELLED is deferred (spec 0009).
- **BR-7 (superseded by spec 0009: the plan sum equals the contract to the kuruş):** Allocation templates: one-off, N equal instalments, monthly recurring (with end / open-ended), manual. For bounded templates the lines sum exactly to the contract amount; the rounding remainder goes to the last line (`MidpointRounding.AwayFromZero`).
- **BR-8 (superseded by spec 0009: derived item states PLANNED, INVOICED, PARTIALLY_COLLECTED, COLLECTED):** Revenue line statuses: `PENDING → COLLECTED` (collection date required). OVERDUE is not a status: PENDING with a past period, evaluated against "today" in the organization's time zone.
- **BR-9:** Actual = sum of COLLECTED lines (cash basis). Never entered manually.
- **BR-10:** Targets are set per month; quarter and year targets are sums of months. A manual quarter target may be entered; a difference from the month sum is shown as a warning. *(Second sentence deferred by spec 0016 Q3: quarter and year targets are always sums of months; manual quarter targets are a backlog entry.)*
- **BR-11:** Every target change is kept in history: who, when, old value.
- **BR-12:** A recurring expense produces projections for future months; it becomes an actual expense only when confirmed.
- **BR-13:** Amounts exclude VAT and are in the organization's single currency.
- **BR-14:** Every state transition, revision, target change and edit of a past period is written to the append-only EventLog.
- **BR-15:** Scorecard totals are queries/views; no aggregate table is stored.
- **BR-16 (superseded by spec 0009: partial collections never split an item):** A partial collection splits the line: the collected part becomes COLLECTED, the remainder a new PENDING line in the same period; the parts sum to the original amount.
- **BR-17 (superseded by spec 0009):** After any change to a job's lines (manual edit, split), bounded templates still sum to the contract amount; otherwise the change is rejected.
- **BR-18 (superseded by spec 0009):** Bounded jobs get lines up to the contract end. Open-ended monthly jobs keep lines for a rolling 12 months ahead of today (extended by a background job). The scorecard projection shows 3 months ahead.
- **Karne v1 definitions (spec 0008):** the *open pipeline* is quotes in SENT and REVISED_SENT at their current revision's amount (drafts and closed quotes excluded) and shows today's state whatever period is selected. *Age* is whole days in the organization's time zone since the first sending, in the buckets 0–30, 31–60 and 61+; *expired* is a validity date before today (valid through today is not expired; display only, the status does not change). A quote belongs to a period by its closing date; *won* sums the contract amount, *lost* and *abandoned* the quote's current amount. *Win rate* = won / (won + lost) by count, a whole percent with halves away from zero, abandoned excluded, none when nothing was won or lost. Periods (Bu ay, Bu çeyrek, Bu yıl) are calendar periods bounded by local midnight in the organization's time zone, the last day inclusive; the monthly chart covers the calendar year of the period by closing month.
- **Karne v2 definitions (spec 0015):** *Gelir − gider* is on a cash basis (BR-9, BR-19): *Tahsil edilen* = the non-cancelled collections dated in the period (both ends inclusive), *Ödenen gider* = the expenses marked Ödendi whose payment date is in the period, job-linked or general (an Ödenecek expense is never counted; this settles B-43), *result* = Tahsil edilen − Ödenen gider, computed by the server in decimal; a negative result is a minus sign in ink, never red. With no expense at all the card says so ("Henüz gider girilmedi — sonuç yalnız tahsilattır", it wins over "Bu dönemde tahsilat ve ödeme yok"). *Geciken tahsilat* is today's state (it does not follow the period): the remaining amount (invoice − non-cancelled collections) of every non-cancelled invoice whose due date is before today, with the number of invoices, of distinct jobs and the age in days of the oldest; the same rule as the İşler ve Gelir Geciken figure. "No invoice yet" counts any invoice, a cancelled one included, within the caller's scope. Sales sees Geciken tahsilat for the jobs it is responsible for only ("Senin işlerin") and never receives Gelir − gider. The fiscal-year start is not used ("Bu yıl" is the calendar year).
- **Jobs and revenue (spec 0009):** an invoice's amount equals its plan item's amount and an item has at most one active invoice; the due date is the invoice date plus the payment term copied at invoicing; a collection never exceeds the invoice's remaining amount; an invoice or collection is never edited or deleted, only cancelled once with a reason (cancelled rows stay visible, an invoice number is not reused); BR-9 stands with the collection date as the date of an actual; every job write is an EventLog entry (BR-14) and a stale write is a 409.
- **Expenses (spec 0010, BR-20):** an expense is a fact edited in place and really deleted; every create, edit, payment and delete is an EventLog entry with old and new values in the `Payload` (a delete keeps the deleted values), flagged when it touches a past period (BR-14, BR-19); status is derived from paid-on (PAID, requires paid-on, no due-on) or due-on (TO_PAY, requires due-on, no paid-on), enforced by a database check; overdue means TO_PAY with due-on before today in the organization's zone and is computed, never stored; amounts are greater than zero, at most 999.999.999,99, two decimals, never rounded, summed in decimal on the server; a category name is unique per organization under Turkish case rules, a category in use cannot be deleted, and the six default categories are seeded for every organization (database function and trigger); Owner and Finance write, Viewer reads all, Sales reads only expenses linked to jobs it is responsible for (general expenses and other jobs do not exist for it, 404); a stale write is a 409.
- **BR-19 (v1 decisions):** cash basis only; no month-close lock (past-period edits are allowed, logged per BR-14 and flagged on the scorecard); net (excl. VAT) display only, labeled "KDV hariç".

## Key domain invariants

- One tenant never sees, counts or infers another tenant's data.
- A job's plan items sum exactly to its contract amount.
- Actuals come only from collections; there is no write path for an actual.
- QuoteRevision, EventLog, Invoice and Collection rows are never updated or deleted (cancellation columns are set once).
- Scorecard numbers are derived from stored facts at read time; nothing derived is persisted.

## Sensitive areas

- **Tenant isolation** — any query, endpoint or background job touching tenant data.
- **Money calculations** — allocation, rounding, splits, totals, scorecard aggregates.
- **Authorization** — role checks; `Viewer` must never write.
- **Audit history** — target history and EventLog append-only guarantees.
- **Authentication** — password storage and verification, sign-in, token issuing.
