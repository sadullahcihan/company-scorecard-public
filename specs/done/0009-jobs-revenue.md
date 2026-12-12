# Spec 0009 — Jobs and revenue: jobs from won quotes, revenue plan, invoices, collections

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0009-plan.md`
- Self-critique: done

## Intent
Once a quote is won, nobody in a small company can say what is still to be billed, what has been
invoiced and what money is actually in: it lives in Excel next to the quotes. With this spec every
won quote becomes a job (İş) by itself; Finance (or the Owner) plans the revenue of the job as
installments and progress payments (taksit / hakediş), records the invoice of each one and every
collection against it, partial ones included. Success: one screen, İşler ve Gelir, shows per job the
contract, what is invoiced, what is collected, what remains, and a red mark where an invoice is past
its due date and not fully paid; no figure is typed twice and no plan can drift from the contract
amount. These collections are the facts the later scorecard will count as actuals. Not done:
expenses (a separate later spec), e-invoice integration, VAT, the Karne cards, job cancellation, a
job opened by hand.

Clarify decisions (2026-12-07, owner): (1) a WON quote becomes a job in the same transaction as the
close — job number, customer, title, contract amount = the quote's contract amount, link to the
quote; a job is never created by hand in this spec; existing WON quotes get their job by a one-time
backfill; (2) a job has a revenue plan of installments / progress payments, each with an amount and
an expected date, and the plan's sum equals the contract amount; (3) each plan item goes planned →
invoiced (invoice number, date, amount) → collected, partial collections allowed (date, amount,
note; several per invoice; remaining = invoiced − collected; overpayment refused); (4) overdue =
invoiced, not fully collected, past its due date (invoice date + payment term days of the job,
default 30), computed in the organization's time zone; (5) expenses are out of scope; (6) screens:
İşler ve Gelir list, job detail with the plan table, invoice and collection dialogs, every state;
(7) the Development seeder adds jobs with plans for the demo WON quotes, some invoiced, some partly
collected, some overdue, idempotent on an existing dev database.

Analyst decisions beyond the owner's list (open for the owner at the gate, each with its reasoning
in "Open questions" of the handoff): roles and visibility (Requirement 14); the backfill runs inside
the schema migration (Requirement 2); a plan that does not equal the contract is shown with its
difference and cannot be saved (Requirement 4); the invoiced amount equals the plan item's amount
(Requirement 6); the payment term is copied onto each invoice when it is issued (Requirement 8);
wrong entries are corrected by cancelling with a reason, never by editing or deleting (Requirement
12); job status is computed, not typed (Requirement 13).

## Requirements
1. **Job from a won quote.** When a quote is closed as KAZANILDI, the system creates its job in the
   same transaction: a job number `İŞ-NNN` (stored `IS-NNN`, sequential per organization, never
   reused, no two jobs share one), the quote's customer and title, the contract amount equal to the
   quote's contract amount (the current revision's amount at the close), a link to the quote, and the
   quote's responsible. If the job cannot be created the quote is not closed. A quote has at most one
   job. A job is never created, deleted, or its contract amount, customer or title changed by hand
   in this spec. A job starts without a plan and with a payment term of 30 days.
2. **Backfill of existing won quotes.** The same migration that introduces jobs gives every
   already-WON quote its job (ordered by closing time, then quote number, so numbers follow history),
   with the same field rules as Requirement 1 and an event "job created" whose user is "Sistem".
   It is idempotent: a quote that already has a job gets nothing new, running it twice changes
   nothing, and one organization's numbering never touches another's.
3. **Revenue plan.** A job's plan is a list of items (taksit or hakediş). Each item has a name
   (required, at most 100 characters), a type (Taksit or Hakediş), an expected date (required, any
   date) and an amount (TRY, greater than zero, at most 999.999.999,99, two decimals). A plan has at
   most 60 items and is shown ordered by expected date, then by position. The plan is edited as a
   whole and saved in one step.
4. **Plan equals contract.** The sum of a job's plan items must equal the contract amount to the
   kuruş. A plan that does not is never saved (partial plans are not stored). In the editor the
   difference is shown live with its direction ("₺40.000 eksik" / "fazla") and the save action is
   disabled; the live figure is advisory, calculated in whole kuruş, and the server decides: a save
   whose sum differs is refused with a 400 that names the difference. A job with no saved plan shows
   "plan yok" with sum ₺0 against the contract amount.
5. **Item states.** An item's state follows from the facts recorded on it, never typed:
   PLANLANDI (no active invoice), FATURA KESİLDİ (invoiced, nothing collected), KISMEN TAHSİL
   (collected part of the invoice), TAHSİL EDİLDİ (collected in full). An item that has an active
   invoice cannot be removed and its amount cannot change; its name, type and expected date still can.
   A planned item whose expected date has passed shows the neutral "tarih geçti" info tag; it is
   not overdue (only invoices are).
6. **Invoice (fatura).** Finance or the Owner records an invoice on a planned item: invoice number
   (required, at most 40 characters, unique within the organization ignoring letter case and
   surrounding spaces), invoice date (required, not after today in the organization's time zone) and
   the invoiced amount, which equals the item's amount (a different amount is refused; to bill
   another amount the plan is edited first, subject to Requirement 4). An item has at most one
   active invoice. Recording an invoice does not change the plan.
7. **Collection (tahsilat).** Finance or the Owner records a collection on an invoiced item: date
   (required, not before the invoice date, not after today in the organization's time zone), amount
   (greater than zero, two decimals) and an optional note (at most 200 characters). An item may have
   several collections. Remaining = invoiced − collected (active collections only). A collection
   whose amount exceeds the remaining is refused and nothing is saved; a collection that brings the
   remaining to zero makes the item TAHSİL EDİLDİ.
8. **Due date and overdue.** The due date of an invoice is its invoice date plus the payment term
   days that the job had when the invoice was recorded (the term is copied onto the invoice, so
   changing the job's term later never moves an existing due date). The term is a whole number from
   0 to 365, default 30, changed by Finance or the Owner and applying only to later invoices. An item
   is overdue when its invoice has a remaining amount above zero and today, in the organization's
   time zone (Europe/Istanbul by default), is after the due date; on the due date itself it is not
   overdue. Overdue is computed, never stored, and is shown as a red GECİKTİ pill with the number of
   days overdue; a job is overdue while any of its items is.
9. **Money.** All amounts are TRY, excluding VAT ("KDV hariç"), stored and shown to two decimals.
   Every total (per item, per job, per list) is computed by the server from the stored facts; no
   floating point is used anywhere; sums are exact (e.g. 0,10 + 0,20 = 0,30). The front end shows
   what the API returns, with the one advisory exception in Requirement 4.
10. **Job figures.** For a job: Sözleşme = contract amount; Faturalanan = sum of active invoices;
    Tahsil edilen = sum of active collections; Kalan = Sözleşme − Tahsil edilen (what is still to
    come in, invoiced or not); Geciken = sum of the remaining amounts of its overdue invoices.
11. **List (İşler ve Gelir).** One row per job: title, number, responsible, customer, the four
    amounts above and status with the overdue mark. Filters: Durum (açık = AKTİF, default; kapalı =
    TAMAMLANDI; tümü), Sorumlu (hidden for Sales, Requirement 14), Tahsilat (tümü / geciken), and a
    text search over title, job number, customer and invoice number (case-insensitive, Turkish
    rules for İ/i and I/ı). 50 jobs per page, last changed first (a job changes when its plan, an
    invoice, a collection or its term changes). Above the table four figures — Sözleşme,
    Faturalanan, Tahsil edilen, Geciken — and the heading's job count cover all jobs matching the
    filter (not only the page), computed by the API. There is no "new job" action.
12. **Corrections.** A mistake is corrected by cancelling, never by editing or deleting a fact.
    Finance or the Owner cancels a collection with a required reason (at most 200 characters), and
    cancels an invoice with a required reason only when it has no active collection; the item then
    returns to PLANLANDI. A cancelled invoice or collection stays visible in the job's history,
    marked cancelled with who, when and why, and is excluded from every sum, state and overdue
    check; a cancelled invoice's number is not reused.
13. **Job status.** AKTİF while anything of the plan is not fully collected or the plan is missing;
    TAMAMLANDI when the plan exists, equals the contract and every item is TAHSİL EDİLDİ. The status
    is computed, not typed, and goes back to AKTİF if a collection is cancelled. A job is never
    closed by hand; CANCELLED jobs are a later spec.
14. **Roles and visibility.** Owner and Finance see all jobs and change plans, invoices,
    collections, corrections and payment terms. Sales sees only the jobs of quotes they are
    responsible for (list, count, totals, details), read-only, so they can follow collection of their
    own work; another Sales user's job behaves as if it does not exist. Viewer sees all jobs,
    read-only. Every write by Sales or Viewer is refused (403). Reasoning: it mirrors 0006 (Owner
    writes, specialists write their own area — Sales quotes, Finance money — everyone else reads) and
    docs/security.md (Finance owns jobs, revenue lines, collections); Sales keeps visibility of its own
    jobs because the money outcome of a win is what a salesperson follows up, but not of colleagues'
    contracts because collections are the most sensitive figures in the product.
15. **Concurrent changes.** Two users changing the same job at once (plan, invoice, collection,
    correction or term): the second change is refused with a "changed in the meantime" message and
    nothing is lost or duplicated; in particular two collections that together exceed the remaining
    amount never both succeed.
16. **Audit history.** Every job creation, plan save, invoice, collection, cancellation and term
    change is appended to the organization's event log with what, which job (and item), who and when;
    entries are never changed or deleted. The job detail shows the latest entries as "Geçmiş".
17. **Quote screen change.** The Teklif Hattı close confirmation for KAZANILDI tells the user the job
    number that will be created; a won quote's side panel shows its job (number, link to it) for users
    who may see that job. The earlier note "job conversion arrives with the Jobs & Revenue spec" is
    removed.
18. **Tenant data.** Jobs, plans, invoices, collections and events belong to the organization;
    another organization's data behaves as if it does not exist (404, never 403), also for guessed ids
    and job numbers, and an invoice number used in another organization neither blocks nor reveals
    anything.
19. **Demo data.** The Development seeder gives the demo WON quotes their jobs (through the same
    conversion as Requirement 1, adding WON demo quotes where fewer than six exist) and plans for
    them so that the list shows: one job without a plan, one planned only, one invoiced and not
    collected, one partly collected, one fully collected (TAMAMLANDI), and at least two overdue, one
    of them partly collected; dates are relative to today. It is idempotent on an existing database
    (a job that already has a plan or any recorded fact is left as it is; missing jobs are topped up)
    and adds no secrets or new login accounts.

## User experience
- **Flow:** İşler ve Gelir → list (open) → select a job → job detail (plan table, invoices and
  collections inline, history) → Planı düzenle (edit table → Planı kaydet) → Fatura kes (dialog) →
  Tahsilat ekle (dialog, repeatable) → Düzelt (cancel a collection or an invoice) → Vade günü Değiştir.
  Entry from a won quote: Teklif Hattı → Kazanıldı confirmation names the job → the won quote's
  panel links to the job.
- **States:**
  - List: loading · filled · closed filter · overdue filter · empty · no filter results · error ·
    Sales (own jobs) · read-only (Viewer).
  - Job detail: filled (Finance) · overdue invoice · no plan · loading · error · job not found ·
    read-only (Viewer / Sales).
  - Plan editor: editing · difference (save disabled) · validation error.
  - Invoice dialog: new · validation error. Collection dialog: partial · overpayment refused.
  - Corrections: cancel collection · cancel invoice · change payment term.
  - Error: changed in the meantime.
  - Teklif Hattı (0006 screens changed): won confirmation · won quote with its job.
- **Design reference:** https://claude.ai/artifact/QUevXTCQ8dE9vBCqNT3Z6X — version 1796644594-ba1c (source outside the repo)
  (source file outside the repo; visual language 1796558008-b9cf; the coordinator adds the published
  artifact URL and version id before approval). Tabs by `#<index>`: Liste — Yükleniyor, Dolu (açık
  işler), Kapalı filtresi, Geciken filtresi, Boş, Filtre sonucu yok, Hata, Satış — kendi işleri,
  Görüntüleyici (salt okunur) · İş detayı — Dolu (Finans), Geciken fatura, Plan yok, Yükleniyor,
  Hata, İş bulunamadı, Görüntüleyici (salt okunur) · Plan — Düzenle, Fark var (kaydedilemez),
  Doğrulama hatası · Fatura — Fatura kes, Doğrulama hatası · Tahsilat — Tahsilat ekle (kısmi),
  Fazla tahsilat reddedildi · Düzeltme — Tahsilatı iptal et, Faturayı iptal et, Vade günü değiştir ·
  Hata — Başkası değiştirdi · Teklif Hattı (0006 değişikliği) — Kazanıldı onayı, Kazanılmış teklif —
  iş bağlantısı. New patterns (called out at the gate): the amber KISMEN TAHSİL pill (amber was
  defined only for REVİZYONDA), the red GECİKTİ pill used beside a status pill, the plan editor's
  difference bar, and inline collection lines inside a table cell.
- **Accessibility:** table rows focusable and openable with Enter; dialogs keep focus inside, Esc
  closes, focus returns to the opener; every plan editor input has a label naming its row; field
  errors linked to their fields and focus on the error summary; status and overdue are text, not
  colour alone; the disabled save action keeps readable text; WCAG AA contrast; 44px targets (36px
  minimum for the compact in-table actions in the detail, each still reachable by keyboard).

## Constraints & out of scope
- Sensitive area: Tenant isolation · Money calculations · Authorization · Audit history
  (`docs/domain.md`) — every fix round re-reviewed; each isolation, authorization, money and
  append-only criterion proven red by one deliberate break; ship stops for the owner.
- Builds on specs 0005, 0006 and 0007 (tenant filter, default deny, ProblemDetails, quote close,
  event log, UI kit). It changes the database schema (new job data, backfill) and the quote close
  path; spec 0008 (Karne v1) works from quote data only and neither depends on nor edits this spec's
  tables. Only one spec changes the schema at a time (parallel-run rule): this one must be planned
  after confirming that 0008 does not.
- Money: decimal TRY, two decimals, nothing floating, totals from the server, amounts exclude VAT
  ("KDV hariç"). Amounts of the quote stay as in 0006; the job copies them.
- Out of scope: expenses (own spec), e-invoice integration or invoice PDF, VAT and withholding,
  multiple currencies, the Karne cards and targets, job cancellation, opening or deleting a job by
  hand, editing a job's contract amount, customer or title, allocation templates (equal
  installments, monthly recurring, open-ended) and automatic generation of plan items, reminders or
  e-mails for overdue invoices, Excel import, attachments, month-close lock.
- **Split: proposed** 0009 (Requirements 1–4, 11, 14, 17–19: job, plan, list, detail) and a follow-up
  (Requirements 5–10, 12–13, 15–16: invoices, collections, overdue, corrections); **kept as one — owner, 2026-12-07**, reason: the owner named one
  chain (plan → invoice → collection → overdue) and the list is not useful without its overdue and
  collected figures; the plan will separate it into two build tracks.
- Proposed `docs/domain.md` changes (not applied in ANALYZE; the Developer applies them in the
  docs step of BUILD once the owner approves the spec):
  - Intro: "not accounting (no invoices, VAT, official ledger)" becomes "no VAT, no official ledger;
    an invoice is only a tracked number, date and amount on a plan item".
  - Glossary: Job — from a won quote only in v1 (BR-5's "opened directly" deferred), id `IS-NNN`;
    replace "Allocation template" and "RevenueLine" (month-based lines) with **Plan item**
    (Gelir Planı Kalemi: taksit / hakediş with amount and expected date), add **Invoice** (Fatura) and
    **Payment term** (Vade günü); "Collection" now belongs to an invoice and may be partial; "Overdue"
    becomes invoice-based.
  - BR-6: job status is computed (AKTİF / TAMAMLANDI), CANCELLED deferred. BR-7, BR-17, BR-18
    (allocation templates, rolling lines) superseded by "plan sum equals contract to the kuruş".
    BR-8 and BR-16 superseded by the item states of Requirement 5 and partial collections without
    splitting an item. New BRs: invoice amount equals item amount; due date = invoice date + term
    copied at invoicing; collection never exceeds remaining; cancellation instead of edit or delete.
  - BR-9 stays (Actual = collections, cash basis) with the collection date as its date; BR-14
    extended to the new job events; key invariant "a bounded job's lines sum to the contract amount"
    reworded to the plan.
  - Chain line: `Quote —won→ Job —plan→ Plan items —invoice→ collection → Actual → Target comparison`.
- `docs/architecture.md` (API v0.3) and `docs/security.md` (role table: Sales "reads own jobs",
  Finance/Owner write jobs' plan, invoices, collections) are updated at the docs step of BUILD.
- Self-critique decisions (2026-12-07, owner, all as recommended): one spec built in two tracks;
  Sales reads only jobs of quotes it is responsible for; an invoice is for the item's full amount
  (partial invoicing → backlog); no equal-installment generator (backlog); corrections are
  cancellations with a reason, never edits or deletes; docs/domain.md, docs/security.md and
  docs/architecture.md are updated at BUILD's docs step; the new pills (KISMEN TAHSİL, GECİKTİ), the
  plan editor's difference bar and collection lines in a table cell are accepted patterns.

## Acceptance criteria
- [x] AC-1 — Closing a quote as KAZANILDI creates in the same transaction `İŞ-NNN` (next number of the organization, per Requirement 1) with the quote's customer, title, contract amount equal to the current revision's amount (e.g. R2 ₺395.000), the quote link, its responsible, no plan and a 30-day term; two quotes won at the same moment get different consecutive numbers; a forced failure of the job creation leaves the quote unclosed; a quote never gets a second job, and no request can create, delete or change a job's contract amount, customer or title (Teklif Hattı (0006 değişikliği) — Kazanıldı onayı, Kazanılmış teklif — iş bağlantısı; İş detayı — Plan yok).
- [x] AC-2 — The migration gives every existing WON quote its job in closing order (event user "Sistem"); a second run changes nothing; a quote with a job already gets none; organizations are numbered independently (no tab; proven on a database holding 0006 data).
- [x] AC-3 — Plan items are validated (name required and ≤ 100, type, expected date required, amount > 0, ≤ 999.999.999,99, two decimals, ≤ 60 items) with a 400 ProblemDetails message per field; the editor shows the summary and the field messages and moves focus to the summary (Plan — Doğrulama hatası).
- [x] AC-4 — A plan whose sum differs from the contract by even ₺0,01 is refused with a 400 naming the difference; nothing is saved; the editor shows the difference and its direction live with "Planı kaydet" disabled; a sum equal to the contract saves in one step; an item with an active invoice cannot be removed nor change its amount (Plan — Düzenle, Fark var (kaydedilemez), Doğrulama hatası).
- [x] AC-5 — Recording an invoice sets the item to FATURA KESİLDİ with number, date and the item's amount; refused with a message per field: number empty, over 40 characters or already used in the organization (also in another letter case or with spaces), date after today in Europe/Istanbul, an amount different from the item's, an item that already has an active invoice (Fatura — Fatura kes, Doğrulama hatası).
- [x] AC-6 — Collections: several per invoice are accepted; remaining = invoiced − collected after each; the item is KISMEN TAHSİL until the remaining is zero, then TAHSİL EDİLDİ; refused with no change: amount ≤ 0, over the remaining (₺200.000 against ₺156.000 remaining; the message names the remaining), date before the invoice date or after today, note over 200 characters, an item without an invoice (Tahsilat — Tahsilat ekle (kısmi), Fazla tahsilat reddedildi; İş detayı — Dolu (Finans)).
- [x] AC-7 — Overdue is computed with a fixed clock in Europe/Istanbul: an invoice dated 28.10.2026 with 30 days is not overdue on 27.11.2026, is overdue (1 day) on 28.11.2026 at the Istanbul midnight boundary, stays overdue when partly collected, and stops being overdue the moment the remainder is collected; a job's term change applies only to later invoices and leaves existing due dates; an unissued, past-date item is never overdue (İş detayı — Geciken fatura; Liste — Geciken filtresi, Dolu (açık işler); Düzeltme — Vade günü değiştir).
- [x] AC-8 — Cancelling a collection (reason required) or an invoice (reason required; refused while it has an active collection) keeps the record visible in the history as cancelled with who, when, why, excludes it from every sum, state and overdue check, returns the remaining or the item state accordingly, and does not free the invoice number; a COMPLETED job goes back to AKTİF when a collection is cancelled (Düzeltme — Tahsilatı iptal et, Faturayı iptal et; İş detayı — Dolu (Finans)).
- [x] AC-9 — Job status and figures: AKTİF / TAMAMLANDI follow Requirement 13 (a job with a complete, fully collected plan is TAMAMLANDI; a job without a plan or with a plan whose items are not all collected is AKTİF); Sözleşme, Faturalanan, Tahsil edilen, Kalan and Geciken follow Requirement 10, all computed by the server (Liste — Dolu (açık işler), Kapalı filtresi; İş detayı — Dolu (Finans), Plan yok).
- [x] AC-10 — Money correctness: sums of amounts such as 0,10 + 0,20, 33.333,33 × 3 against 100.000,00 and 999.999.999,99 are exact in every total (item, job, list); no stored or computed money value passes through floating point; the list total and count come from the API and cover all pages (Liste — Dolu (açık işler)).
- [x] AC-11 — The list filters by status (open default, closed, all), responsible, collection (all / overdue) and search text ("istanbul" finds "İSTANBUL", "ışık" finds "IŞIK", an invoice number finds its job); 50 per page, last changed first; heading count and the four figures cover all matching jobs (Liste — Dolu (açık işler), Kapalı filtresi, Geciken filtresi).
- [x] AC-12 — List and detail states exist and match: loading, empty (no jobs), no filter results, error, no plan, job not found, with no technical detail in errors (Liste — Yükleniyor, Boş, Filtre sonucu yok, Hata; İş detayı — Yükleniyor, Hata, İş bulunamadı, Plan yok).
- [x] AC-13 — Two concurrent writes to the same job (any of plan, invoice, collection, cancellation, term): one succeeds, the other gets 409 ProblemDetails "changed in the meantime"; two collections that together exceed the remaining never both succeed and no duplicate or lost row exists (Hata — Başkası değiştirdi).
- [x] AC-14 — Every job creation, plan save, invoice, collection, cancellation and term change writes one event (job, item, event, user, time; the backfill's user is "Sistem"); the log offers no update or delete and an attempt to change an entry fails; the detail shows the latest entries (Audit history — proven red by one deliberate break; İş detayı — Dolu (Finans)).
- [x] AC-15 — Authorization: Owner and Finance perform every write; Sales and Viewer get 403 on every write endpoint; Viewer reads all jobs; Sales reads only jobs of quotes they are responsible for — list, count, totals and detail — and gets 404 for a colleague's job, also by guessed id and number; the write actions are absent for Sales and Viewer (Authorization — each proven red by one deliberate break) (Liste — Satış — kendi işleri, Görüntüleyici (salt okunur); İş detayı — Görüntüleyici (salt okunur), İş bulunamadı).
- [x] AC-16 — Tenant isolation: another organization's jobs, plans, invoices, collections and events are 404 for a user of organization A by id and by number, are absent from lists, counts, totals and search (including invoice numbers), and an invoice number used in organization B does not block the same number in A and reveals nothing; an `OrganizationId` in a request body is ignored (Tenant isolation — proven red by one deliberate break: a skipped filter turns a test red).
- [x] AC-17 — The Development seeder tops up an existing database idempotently (second run adds nothing, a job with any recorded fact or plan is untouched) with the demo set of Requirement 19 across the list's states, creating jobs through the same conversion and adding no secret or account (no tab; seeded list compared with Liste — Dolu (açık işler), Kapalı filtresi, Geciken filtresi).
- [x] AC-18 — UI states match the approved mockup tabs by the VERIFY checklist (`workflows/project-overrides.md`), including keyboard path, focus handling in dialogs and the plan editor, labels on every input, text (not colour alone) for status and overdue, and WCAG AA contrast.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed (`docs/domain.md` changes listed above, `docs/architecture.md` API v0.3, `docs/security.md` role table)
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | |
| Fix rounds | |
| Review findings: real / noise / deferred | |
| Regressions introduced | |
| Bugs escaped to production | |
