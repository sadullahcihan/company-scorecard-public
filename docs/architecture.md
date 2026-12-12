# Architecture

> Decided at bootstrap 2026-12-06. Stack decision: `docs/decisions/0001-narchitecture-core-2-on-net10.md`.

## System overview
Company Scorecard is a multi-tenant SaaS web application: a **layered monolith** backend in .NET 10
following **nArchitecture** (Clean Architecture + CQRS via `NArchitecture.Core.Mediator`, per-feature
business rules, pipeline behaviors and helpers from the `NArchitecture.Core.*` 2.0 packages — see "What the
walking skeleton took from Core 2.0" below), a
**PostgreSQL 17** database (EF Core + Npgsql), and a separate **React 19 + TypeScript + Vite** SPA
that talks to the API over HTTP only. A monolith fits the v1 load (≤10 users and ≤2,000 quotes per
organization per year, scorecard < 2 s) and a single team; layers keep the domain independent.

## Modules / components and ownership

| Module | Single responsibility | Owns |
|---|---|---|
| `src/Domain` | Entities, enums, value objects (`Money`, `Period`); no dependencies | The domain model and its invariants |
| `src/Application` | Use cases: `Features/<Aggregate>/{Commands,Queries,Rules,Profiles,Constants}`; service interfaces; pipelines | Business rules (BR-n), authorization rules per request |
| `src/Persistence` | EF Core `DbContext` (Npgsql), entity configurations, repositories, migrations, tenant query filter | Database schema and data access |
| `src/Infrastructure` | Adapters for outside services: e-mail (weekly scorecard), Excel import (ClosedXML), `BackgroundService` jobs (BR-18) | Integrations and scheduled work |
| `src/WebAPI` | HTTP endpoints, auth middleware, exception middleware, DI composition root | The HTTP contract |
| `frontend/` | React SPA: 5 screens (Scorecard, Pipeline, Jobs & Revenue Plan, Expenses, Targets) | Presentation only |
| `tests/` | `Application.Tests` (unit + architecture), `Integration.Tests` (API + real PostgreSQL) | — |

Feature aggregates in `Application/Features`: Organizations, Users/Auth, Customers, Quotes, Jobs,
RevenueLines, Expenses, Targets, Scorecard (queries only), Import.

## What the walking skeleton took from Core 2.0 (spec 0005)
- **Used as shipped:** `NArchitecture.Core.Mediator` (`AddMediator`, `AddOpenBehavior`, `IRequest`,
  `ISender`), `RequestValidationBehavior`, `ISecuredRequest`,
  `ITransactionalRequest`, `BaseBusinessRules`, `GetListResponse<T>`, `IPaginate`/`ToPaginateAsync`,
  the Core exception types, `SecurityKeyHelper`, the claim extensions.
- **Own implementations, because the 2.0 version breaks a project rule:** pipeline registration
  (Core's `AddNArchitecturePipelines` puts logging before validation, T-6); `AuthorizationBehavior`
  (Core's is not default deny and lets an "Admin" role bypass); `LoggingBehavior` (Core's serializes
  the whole request, passwords included); token issuing with `JsonWebTokenHandler` + `TimeProvider`,
  HS256 with a ≥ 32-character key (Core's `JwtHelper` uses `DateTime.Now`, HS512 needs 64 bytes);
  password hashing since spec 0013 (`IPasswordCredentialHasher` in Application, `IdentityPasswordCredentialHasher` in `WebAPI/Security`: PBKDF2-HMAC-SHA512 in the Identity V3 format, instead of Core's single-pass `HashingHelper`; spec 0017 removed the last legacy check);
  repositories and the base entity (Core's `EfRepositoryBase`/`Entity<TId>` pull EF Core into Domain,
  rule 1, and use `DateTime.UtcNow`); the exception middleware is subclassed (403 for authorization,
  401 for authentication, camelCase `application/problem+json`); `TransactionBehavior` since spec 0006
  (Core's `TransactionScopeBehavior` opens a Serializable `TransactionScope`, so concurrent quote
  creates failed with 40001 on the counter row; ours uses ReadCommitted, same slot and order, T-6).
- **API (v0.1):** `POST /api/auth/login` → `{accessToken, expiresAt}` | 401; `GET /api/me` →
  `{userName, role, organization: {name, timeZone, currency}}`; `/api/customers` CRUD (paged:
  `pageIndex`, `pageSize` 1–100). Dev URL `http://localhost:5080`; the SPA proxies `/api` to it.
- **API (v0.2, spec 0006):** `GET /api/quotes?status=open|closed|all&responsibleId&search&pageIndex`
  (page size 50) → `{items, count, totalAmount, index, size, pages, hasPrevious, hasNext}`, item with
  `ageDays` (null when closed), `isExpired`, `customer`, `responsible`, `currentRevision`, and (spec 0018, read-only, additive)
  `lostReason` (LOST rows only);
  `GET /api/quotes/{id}`, `/api/quotes/by-number/{number}`, `/api/quotes/responsibles`;
  `POST /api/quotes` → 201; `PUT /api/quotes/{id}`, `POST …/send`, `POST …/close`
  (`outcome` WON|LOST|ABANDONED, `lostReason` PRICE|COMPETITOR|TIMING|OTHER) → 200;
  `POST …/revisions` → 201. Writes carry `version` (PostgreSQL `xmin`); a stale version → 409
  "Teklif bu arada değişti. Yenileyip yeniden deneyin.". Status values on the wire are
  SCREAMING_SNAKE (`DRAFT`, `SENT`, `REVISED_SENT`, `WON`, `LOST`, `ABANDONED`); customers carry `tags`.
  Owner and Sales write; Finance and Viewer read (403 on writes); another organization's quote → 404.

- **API (v0.3, spec 0008):** `GET /api/scorecard/karne?period=month|quarter|year` — `period` required (a missing or
  unknown value is a 400 ValidationProblemDetails, no default guessed); Owner, Sales, Finance and Viewer read it
  (no session → 401); the organization comes from the token only. 200 → `{period: {key, label, from, to},
  quoteCount, open: {count, amount, expiredCount, aging: [{bucket: "0-30"|"31-60"|"61+", count, amount}]}, won,
  lost, abandoned: {count, amount}, winRatePercent (null = nothing won or lost), year: {year, wonCount, months:
  [{month, wonAmount (null = month not yet come)}]}}`; money as numbers (TRY, excl. VAT), dates `YYYY-MM-DD`.
  Every figure is a SQL aggregate over `Quotes` with the tenant filter on (three queries, no row materialized,
  T-3); period and aging cut-offs are local midnights of the organization's zone (`IOrganizationCalendar.StartOfDayAsync`).
- **API (v0.7, spec 0015):** the same route and roles as v0.3 (`Readers`); the 200 body gains
  `cashFlow: {collected, paidExpenses, result, note: "NEGATIVE"|"NO_MOVEMENT"|"NO_EXPENSE_YET"|null} | null` and
  `overdue: {amount, invoiceCount, jobCount, oldestDays (null = none overdue), note: "NONE_OVERDUE"|"NO_INVOICE_YET"|null,
  scope: "ORGANIZATION"|"OWN_JOBS"}`. `cashFlow` is an allow-list (`RoleSets.CashFlowReaders`: Owner, Finance, Viewer): any other
  role gets `null` and its queries never run. `overdue` is today's state for every period and, for Sales, scoped by
  `JobAccessScope` (fail-closed). Aggregates are read-time SQL sums with the tenant filter on (T-3, BR-15): collections and
  paid expenses of the period, and the overdue predicate of the jobs list written once more over `Invoices` joined to the
  scoped `Jobs` (`KarneAgreementTests` pins the two together). `KarneV2DemoTopUp` (key `revenue-v1-expenses-karne-v2`, T-18).
- **API (v0.4, spec 0009):** `GET /api/jobs?status=open|closed|all&responsibleId&collection=overdue&search&pageIndex` (list with
  totals; spec 0018 adds `totals.overdueJobCount`, read-only, additive), `GET /api/jobs/{id}` and `/by-number/{number}` (detail with plan items, invoices, collections, derived states,
  overdue, history), `GET /api/jobs/next-number` (Owner, Sales), `PUT /api/jobs/{id}/plan` (whole plan), `POST
  /api/jobs/{id}/plan-items/{itemId}/invoice`, `POST /api/jobs/{id}/invoices/{invoiceId}/collections`, `POST
  .../invoices/{invoiceId}/cancel`, `POST .../collections/{collectionId}/cancel`, `PUT /api/jobs/{id}/payment-term`. Reads:
  Owner, Finance, Viewer all jobs, Sales only jobs of quotes it is responsible for (others 404); writes: Owner and
  Finance (`RoleSets.JobWriters`), Sales and Viewer 403. Every write carries the job `version` and answers the new detail;
  a stale version is 409 "İş bu arada değişti. Yenileyip yeniden deneyin." (optimistic concurrency on the job row). Money is JSON numbers
  (`numeric(18,2)`, never a double), dates `YYYY-MM-DD`. Invoice and collection tables are fact tables: DB trigger
  `forbid_fact_change` and a DbContext guard refuse edit and delete; only the cancel columns are set, once. Events:
  `EntityType = "Job"`, seven event types, detail `key=value; …`.
- **API (v0.5, spec 0010):** `GET /api/expenses?period=month|quarter|year|all&categoryId&payment=all|paid|toPay|overdue&jobId=<id>|general&search&pageIndex` (50 per page; list with `period {key,label,from,to}` and `totals {count,total,paid,toPay,overdueAmount,overdueCount,byCategory[{categoryId,name,amount,count}]}` from one grouped SQL query over the whole filtered set, largest category first), `GET /api/expenses/{id}`, `GET /api/expenses/jobs` (job picker, Sales: own jobs), `POST /api/expenses`, `PUT /api/expenses/{id}`, `POST /api/expenses/{id}/pay`, `DELETE /api/expenses/{id}?version=`; categories: `GET/POST /api/expense-categories`, `PUT/DELETE /api/expense-categories/{id}`. Writes: Owner and Finance (`RoleSets.ExpenseWriters`), Sales and Viewer 403; every write carries the `version` (xmin) and a stale one is 409 "Gider bu arada değişti. Yenileyip yeniden deneyin."; a missing or unknown filter is a 400 (no default is guessed). Write validation is two-phase (shape, then today/category/job in the handler). Money is JSON numbers (`numeric(18,2)`), dates `YYYY-MM-DD`, status `PAID`/`TO_PAY`. The event log gains a nullable `jsonb` `Payload` column (old and new values, `pastPeriodEdit`); expense events use `EntityType = "Expense"` or `"Category"`. Spec 0010 adds `ExpensesV1DemoTopUp` (key `revenue-v1-expenses`): six months of expenses over every category, some to pay and overdue, linked to jobs when they exist (top-ups run in ordinal key order and `revenue-v1-expenses` sorts after `revenue-v1`, so on a new database the demo jobs exist and some expenses link to them).
- **API (v0.6, spec 0011):** `GET /api/organization/settings` → `{name, fiscalYearStartMonth (1..12), timeZone, currency, version}`,
  `PUT /api/organization/settings` body `{name, fiscalYearStartMonth, version}` (anything else, `timeZone` and `currency` included, is
  ignored) → 200 the same shape, `GET /api/organization/users` → `{items[{id, fullName, email, role, isCurrentUser}], count, ownerCount}`
  (role rank, then name in Turkish collation; no hash, salt, token or timestamp). Owner only (`RoleSets.Owners`) on all three:
  Sales, Finance, Viewer 403, no session 401. The organization comes from the token only; an `organizationId` in body, query or
  header is never read. Name trimmed (inner spaces kept), 1–100 characters; a bad name, month or missing `version` is a 400
  with the field named; a stale `version` is 409 "Kurum bilgileri bu arada değişti." (checked in the handler and again by the xmin
  condition at save). A save that changes nothing is 200 with no write, no event and the same version. Each changed field writes one
  `EventLog` row in the same transaction (`EntityType = "Organization"`, `NameChanged` / `FiscalYearStartChanged`, `Payload`
  `{"old":…,"new":…}`; never an e-mail). The fiscal-year start is stored only: the Karne and every figure stay calendar-year based
  until Hedefler uses it. `Organization.Version` is xmin (T-15); the 409 text follows the entity of the failed entry in `Translate`.
- **API (v0.7, spec 0012):** `GET /api/organization/users` items now carry `status` (`Active`|`Deactivated`) and `version` (the user's access version); `ownerCount` counts active Owners and `deactivatedCount` is new. Owner-only writes, each answering with the whole list plus `changedUserId`: `POST /api/organization/users` `{fullName,email,role,password}` → 201; `PUT …/{id}/role` `{role,version}`; `POST …/{id}/deactivate` and `…/reactivate` `{version}` → 200. Errors: stale version 409, unknown or foreign id 404, a deactivated user's role 400, last active Owner 400, a no-op 200 with no write. **Session check:** every authenticated mediator request first reads the user's `status` and `access_version` by primary key through the tenant filter (`AuthorizationBehavior` + `ISessionValidator`, no cache); a missing, deactivated or version-mismatched user is 401 `SessionEnded`, before the role check. The token carries the version as claim `av`; a token without it counts as no user.
- **API (v0.10, spec 0019):** `POST /api/organization/users/{id}/password-reset` `{version, temporaryPassword}` (Owner only) → 200 the whole list plus `changedUserId`, like the other user writes; 400 `temporaryPassword` (10–128) or `Bu kullanıcının şifresi sıfırlanamaz.` (own account, deactivated user), 404 foreign or unknown id, 409 stale version, 403 non-Owner and restricted session, 401. `TransactionBehavior` runs the `IAfterCommitActions` queue after the commit (the sign-in lock clear). Event kind `PasswordReset` (stored as text, no migration).
- **API (v0.8, spec 0016):** `GET /api/targets?year=current|YYYY` (`RoleSets.TargetReaders`: Owner, Finance, Viewer; Sales 403) → `{year, years[3],
  canEdit, version (null = never saved), monthsWithTarget, totals {target|null, collected|null, difference|null, percent|null, previousYearCollected},
  months[12] {month, target|null, collected|null (null = not begun), difference|null, percent|null, inProgress, previousYearCollected}, quarters[4]
  {…same sums}, history[{savedAt, actorName, changes[{month, old|null, new|null, afterMonthStart}]}] (newest first), changedMonths[]}`; `year` outside
  previous/current/next calendar year is 400. `PUT /api/targets/{year}` (`RoleSets.TargetWriters`: Owner) body `{version|null, months[12] {month,
  amount|null}}` → 200 the same body with `changedMonths` (empty = no change, no write). Amounts are JSON numbers, whole liras 0–999.999.999 (the
  page parses the typed text; the server and the database checks repeat the rules); a refused month is 400 with property `Months[i].Amount`; a stale
  `version` (xmin of the `TargetYear` header, checked early and again at save) or two parallel first saves (unique index) are 409. Tables `target_years`
  (organization, year, metric) and `targets` (header, month as first day, amount `numeric(18,2)`); the history lives in `EventLogs` (`EntityType =
  "Target"`, `EntityId` = header, `Detail` `month=YYYY-MM`, `Payload` `{"old":…,"new":…}`), written in the save's transaction. `GET
  /api/scorecard/karne` gains `target: {amount|null, collected, percent|null, remaining|null, exceededBy|null, state: BELOW|REACHED|EXCEEDED|NO_TARGET|ZERO_TARGET,
  daysLeft, changedDuringPeriod, monthsWithoutTarget[]} | null` — null for any role outside `TargetReaders`, whose target queries never run; `collected`
  is the cash-flow aggregate's figure, not a second query. Hedefler groups collections per month in its own query with the Karne's predicate
  (`KarneTargetAgreementTests` pins band = Gelir − gider = Hedefler months). Calendar periods only (the fiscal-year start is still unused).
  `TargetsV1DemoTopUp` (key `targets-v1`, T-18), then `TargetsCollectionsDemoTopUp` (key `targets-v1-collections`, sorts last; plan 0016 A-5):
  one past service contract whose monthly collections fill the previous year and the current year's months before the current quarter.
- **API (v0.9, spec 0017):** `POST /api/auth/login` gains 429 `{code: "SIGN_IN_LOCKED"}` (address-key lock) and 429
  `{code: "RATE_LIMITED"}` (per client address, an endpoint filter); `GET /api/me` gains `email` and
  `passwordChangeRequired`; `PUT /api/me/password` `{currentPassword, newPassword, newPasswordRepeat}` (every role, own
  password only) → 200 `{accessToken, expiresAt}` (replacement token) | 400 field errors | 429 `SIGN_IN_LOCKED`. A
  restricted session (forced change) gets 403 `{code: "PASSWORD_CHANGE_REQUIRED"}` on every request not marked
  `IAllowedDuringPasswordChange`. Tables: `sign_in_throttles` (key hash, failure times, `locked_until`, `xmin`);
  `users.password_change_required`. The lock store (`ISignInThrottle`) works on its own DbContext outside any ambient
  transaction, so a failure counted inside a refused change is never rolled back.
- **Development demo-data top-ups (spec 0008):** a later spec extends the Development seed by adding one
  `Persistence/Seeding/DemoTopUps/<Name>DemoTopUp.cs` implementing `IDemoDataTopUp` (found by reflection, no list to
  edit). `DemoTopUpRunner` runs each once per organization, in key order, in one transaction with its marker — one
  append-only `EventLog` row (`EntityType = "DemoSeed"`, `EntityId` = the organization, `Event` = the key) — so a
  second run adds nothing; a top-up only adds rows, never changes or deletes one, and runs from
  `DevelopmentDatabaseInitializer` (Development only). Quote numbers come from `QuoteNumberAllocator`.
  Spec 0009 adds `RevenueV1DemoTopUp` (key `revenue-v1`): missing jobs for WON quotes through `Job.FromWonQuote` and the
  static `JobNumberAllocator`, WON quotes up to six, and six jobs with the list scenarios (no plan, planned, invoiced,
  partly collected and overdue, completed, two invoices); jobs that already have a plan or a fact are left alone.

## Communication rules
- WebAPI → Application only through mediator requests (`ICommand`/`IQuery` + handler).
- Application → Persistence/Infrastructure only through interfaces declared in Application.
- Features call each other's behavior through the mediator or shared domain services, not through each
  other's handlers or repositories directly.
- Frontend → backend only via the HTTP API; the API returns computed values (totals, overdue, remaining).
- Background jobs (Infrastructure) dispatch mediator commands; they hold no business logic and run
  per organization with that organization's tenant context.

## Multi-tenancy
- Every tenant-owned entity carries `OrganizationId`.
- A global EF query filter in Persistence restricts every query to the current organization.
- The current `OrganizationId` comes **only** from the authenticated user's token, never from the request body or route.
- `IgnoreQueryFilters()`, raw SQL and `ExecuteUpdate/Delete` on tenant data need a written reason and their own tenant-isolation test (known trap T-2).

## Forbidden dependencies (make them testable)
Asserted by architecture tests (NetArchTest) in `tests/Application.Tests`:
1. `Domain` references no other project and no framework package (EF Core, ASP.NET Core, the mediator).
2. `Application` references only `Domain` and `NArchitecture.Core.*`/library packages — never `Persistence`, `Infrastructure` or `WebAPI`.
3. `Persistence` and `Infrastructure` never reference each other.
4. `WebAPI` contains no business rules: endpoints only send a mediator request and map the result.
5. `frontend` computes no business values (scorecard totals, overdue, remaining amounts) — reviewed, see `docs/testing.md`.
6. Pipeline order is fixed: authorization → validation → transaction → logging (known trap T-6).

## Deliberately out of scope (v1)
Accounting integration (Paraşüt/Logo — v2), multiple currencies (v3), quote PDF generation (v2),
activity/task tracking, public API (v2), SSO (v2), notifications (v2), scenario projections (v3),
accrual basis, month-close lock, gross (VAT-incl.) display, targets other than collected revenue,
Redis cache, Elasticsearch, OTP login, on-prem deployment. Mobile: only the scorecard screen is
responsive; entry screens are desktop.
