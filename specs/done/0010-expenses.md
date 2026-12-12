# Spec 0010 — Giderler: expenses, payment status, categories

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0010-plan.md`
- Self-critique: done

## Intent
Today the owner of a Boreas-sized company keeps expenses in Excel: rent, salaries, subcontractors and
materials sit in one sheet, nobody can tell which job a cost belongs to, and unpaid bills surface
only when a supplier calls. With this spec the Owner or Finance user records each expense once —
date, amount, category, supplier, note — optionally against a job (then it is that job's cost;
otherwise general overhead), says whether it is paid or still to be paid, and sees the month's
spending, what is still payable and what is overdue on one screen, with totals by category. Success:
every expense is entered once, totals and overdue amounts come from the server and add up exactly,
and every change leaves a trace in the event log. Not done: the Karne cards (revenue − expense),
recurring expenses, receipts, VAT, other currencies, approvals.

Owner-approved decisions (2026-12-07): (1) an expense has a date, an amount (TRY, excluding VAT,
greater than zero), a category, an optional free-text supplier and a note, and may link to a job
(spec 0009) — linked means job cost, unlinked means general overhead (genel gider); (2) categories
belong to the organization and are managed by Owner and Finance; the seeded defaults are Personel,
Malzeme, Taşeron, Kira, Ulaşım, Genel gider; a category in use cannot be deleted, renaming is
allowed; (3) payment status is Ödendi (with a payment date) or Ödenecek (with a due date); overdue is
an Ödenecek expense whose due date is before today in Europe/Istanbul; (4) Owner and Finance create,
edit and delete; Sales reads the expenses of jobs it is responsible for (overhead is invisible to
Sales); Viewer reads everything; (5) the list has the Karne-style period filter (Bu ay, Bu çeyrek, Bu
yıl) plus category, payment status and job filters, search, and totals by category from the API;
(6) the job link needs spec 0009's Job; (7) the Development seeder adds about six months of expenses
per demo organization.

Analyst decisions beyond those defaults (owner confirms at approval, see Self-critique): an expense
is edited in place and every create, edit, payment marking, and deletion is appended to the event log
with old and new values (the expense itself is not revision-chained like a quote, because an expense
is a record of fact, not a contract); a deleted expense is really removed and its values stay in the
event log; the period filter works on the expense date and has a fourth value "Tümü"; the default
period is Bu ay.

## Requirements
1. **Expense.** Owner and Finance record an expense with: expense date (required, not after today and
   not before 01.01.2020), amount in TRY excluding VAT (required, greater than zero, at most
   999.999.999,99 with at most two decimals), category (required, one of the organization's
   categories), supplier (optional free text, at most 120 characters), note (optional, at most 500
   characters), an optional job, and a payment status. There is no expense number.
2. **Job link.** An expense may be linked to one job of the organization, of any status; it is then
   that job's cost. Without a link it is a general expense, shown as "Genel". The link may be set,
   changed or removed by editing. The category is independent of the link (an unlinked expense may
   have any category, including "Genel gider"). A job of another organization cannot be linked.
3. **Payment status.** Ödendi needs a payment date (not after today); Ödenecek needs a due date (not
   before the expense date). Marking an Ödenecek expense as paid takes one step from the list with a
   payment date. Editing may turn Ödendi back into Ödenecek; the payment date is then cleared and a
   due date is required.
4. **Overdue.** An expense is overdue (GECİKTİ) when it is Ödenecek and its due date is before today in
   the organization's time zone (Europe/Istanbul); on its due date it is not yet overdue; a paid
   expense is never overdue. Overdue is computed, never stored. The list shows how many days it is
   past due.
5. **List.** Giderler lists expenses with date, note, supplier, category, job (number and title, or
   "Genel"), amount and payment status, newest expense date first (ties: most recently created), 50
   per page. Filters: period (Bu ay — the default, Bu çeyrek, Bu yıl, Tümü), category, payment status
   (Tümü, Ödendi, Ödenecek, Geciken), job (Tümü, Genel, or one job), and a text search over note,
   supplier and category name (case-insensitive with Turkish rules for İ/i and I/ı). Months, quarters
   and years are calendar periods bounded by midnight in Europe/Istanbul, the last day inclusive, the
   same as the Karne (spec 0008); an expense belongs to a period by its expense date.
6. **Totals.** For the filtered set (all pages) the API returns the count, the total amount, the
   amount paid, the amount to be paid, the overdue amount and count, and the total by category.
   The paid and to-be-paid amounts add up to the total, the category totals add up to the total, and
   the front end computes nothing. The heading names the period and states the date range and
   "KDV hariç".
7. **Categories.** Every organization has categories; a new organization starts with Personel, Malzeme,
   Taşeron, Kira, Ulaşım, Genel gider, and existing organizations get them when this spec ships.
   Owner and Finance add a category, rename it, and delete it. A name is required, at most 40
   characters, and unique within the organization ignoring letter case (Turkish rules). A category
   used by at least one expense cannot be deleted, however the request arrives; renaming it renames
   it everywhere. With no category at all, an expense cannot be saved and the form says a category must
   be added first.
8. **Delete.** Owner and Finance delete an expense after a confirmation; it disappears from the list and
   from every total.
9. **Concurrent change.** Two users changing or deleting the same expense, or changing the same
   category, at the same time: the second request is refused with a "changed in the meantime"
   message and nothing is lost or duplicated.
10. **Audit.** Every expense create, edit, payment marking and deletion, and every category add, rename
    and delete, is appended to the organization's event log (what, which record, who, when, the old and
    new values; a deletion keeps the deleted values). A change to an expense whose expense date lies in
    a month before the current month is flagged in its entry as a past-period edit (BR-14, BR-19).
    Entries are never changed or deleted. No screen shows the log in this spec.
11. **Roles.** Owner and Finance write. Viewer reads all expenses and categories, with no write action
    anywhere. Sales reads only the expenses linked to jobs it is responsible for; general expenses and
    expenses of other people's jobs do not exist for Sales: they are absent from the list, the counts,
    every total and the category totals, a request for one by id is "not found", and the job filter
    offers only its jobs without a "Genel" choice. Sales has no write action. The responsible of a job
    is as spec 0009 defines it.
12. **Tenant isolation.** Another organization's expenses, categories and jobs behave as if they do not
    exist; the organization comes only from the session.
13. **Money.** Amounts are stored and summed exactly in decimal with two decimals, never rounded by the
    system (an input with more than two decimals is refused). The list shows whole liras, and kuruş
    only when the amount has them: ₺12.500, ₺148.250,50; summaries show the same, with "KDV hariç"
    stated.
14. **Dates and time.** "Today" and the period boundaries come from the server clock in the organization's
    time zone; business dates are calendar dates without a time.
15. **Demo data.** In Development only, the seeder gives each demo organization about six months of
    expenses (up to the current month) across all categories, some Ödenecek, some overdue, some
    linked to the demo jobs when spec 0009's demo jobs exist and otherwise unlinked; running it again
    adds nothing; it needs no new secret and never runs in Production or inside the integration tests.
16. **Menu.** The "Giderler" item of the app shell becomes a live link (it carries "Yakında" today).

## User experience
- **Flow:** Giderler (menu) → list for Bu ay → change period or filters → select an expense (side panel)
  → `+ Yeni Gider` (form) → Düzenle / Ödendi işaretle / Sil from the side panel → "Kategorileri yönet"
  link in the category card → category dialog (add, rename, delete).
- **States:**
  - List: loading · filled with a selected expense · period list open · overdue filter · empty (no
    expense at all) · empty for a read-only user · no filter result · error · read-only (Viewer) ·
    Sales (own jobs only).
  - Form: new expense · validation error · edit (paid, job-linked, with Sil) · mark as paid.
  - Delete: confirmation.
  - Error: changed in the meantime.
  - Categories: list · name error · delete confirmation · delete refused (became used) · no category.
- **Design reference:** https://claude.ai/artifact/Ek2i6nfBBxjf7Gt9CN8h1w — version 1796644672-05ce (source outside the repo) — published artifact
  URL and version id to be added by the coordinator before approval (visual language 1796558008-b9cf).
  Tabs (index): Liste — 0 Yükleniyor, 1 Dolu (seçili gider), 2 Dönem seçici açık, 3 Geciken filtresi (Bu
  yıl), 4 Boş (hiç gider yok), 5 Boş (salt okunur), 6 Filtre sonucu yok, 7 Hata, 8 Görüntüleyici (salt
  okunur), 9 Satış (yalnız kendi işleri) · Form — 10 Yeni gider, 11 Doğrulama hatası, 12 Gideri düzenle
  (ödenmiş, işe bağlı), 13 Ödendi işaretle · Sil — 14 Silme onayı · Hata — 15 Başkası değiştirdi ·
  Kategoriler — 16 Liste, 17 Ad hatası, 18 Silme onayı, 19 Silinemedi (kullanımda), 20 Boş (hiç kategori
  yok). No new pattern: the paid/to-be-paid/overdue pills reuse the green/sky/red tokens (collected /
  pending / overdue), the category card uses the key/value side list with a proportion bar (the only
  addition: a thin bar under each amount), the period list is the Karne's chip list with a fourth
  value. Sample data in the mockup is invented.
- **Accessibility:** table rows focusable and selectable with Enter; the filter chips open option lists
  that arrow keys move through, Enter selects and Esc closes; dialogs keep focus inside, Esc closes,
  focus returns to the opener, and the delete confirmations start focus on Vazgeç; field errors are
  linked to their fields and focus goes to the error summary; payment status is a labelled radio
  group; the category bars are decorative (the amount is text); WCAG AA contrast including muted text
  on the selected row; 44px targets.

## Constraints & out of scope
- Sensitive area: Tenant isolation · Authorization · Audit history · Money calculations
  (`docs/domain.md`) — every fix round re-reviewed; each isolation, authorization, audit and money
  criterion proven red by one deliberate break; ship stops for the owner.
- Dependency: the job link, the job column and filter, Sales' scope and the job-linked demo data need
  spec 0009's Job (id `İŞ-NNN`, title, status, responsible). BUILD starts after spec 0009 is merged to
  main; if the owner wants expenses before that, the job-dependent parts move to a follow-up spec
  (a spec change, R-08). Back end also builds on specs 0005–0006 (tenant filter, default deny,
  ProblemDetails, event log, `xmin` concurrency); front end on spec 0007 (UI kit) and the period chip
  of spec 0008.
- Only this spec changes the database schema while it runs (parallel-run rule); the event log of spec
  0006 is extended, its append-only guarantee stays.
- Docs to update in this spec's work (they conflict with the owner's decisions today): `docs/domain.md`
  (the Expense row says "not a job" and "recurrence"; BR-12 recurrence is out of scope here; new
  rules for categories, payment status and overdue), `docs/security.md` role table (Sales reads
  expenses of its jobs), `docs/architecture.md` (API section).
- Split: proposed 0010 Expenses (list, form, payment, audit, roles) and a second spec for categories and
  demo data; kept as one — owner, 2026-12-07; reason: a category is
  required by every expense and the seeded defaults make category management small, so a split would
  repeat the UI, security and audit review.
- Out of scope (each proposed as a backlog entry for the owner, none written here): recurring expenses
  and projections (BR-12), receipt or file attachments, VAT and gross amounts, multiple currencies,
  approval workflows, negative amounts and refunds, a screen for the event log, expense import from
  Excel, bulk edit, archiving a category, expense cards on the Karne (a later spec), job profitability
  views, a custom date range, fiscal-year periods.

## Acceptance criteria
- [x] AC-1 — An Owner or Finance user creates an expense with date, amount, category, supplier and note and no job: it appears in the list as "Genel" with its category and the chosen payment status; the stored amount equals the typed one (Form — Yeni gider; Liste — Dolu).
- [x] AC-2 — Invalid input returns a 400 ProblemDetails with a message per field and the form shows the summary and the field messages: amount ≤ 0, over 999.999.999,99, more than two decimals or not a number; missing date, a future date, a date before 01.01.2020; missing or foreign category; Ödendi without a payment date or with a future one; Ödenecek without a due date or with one before the expense date; supplier over 120 or note over 500 characters; boundary values 0,01, 999.999.999,99, expense date today and 01.01.2020 are accepted (Form — Doğrulama hatası).
- [x] AC-3 — Linking an expense to a job makes it appear with that job's number and title; changing or removing the link on edit works; a job of organization B cannot be linked (refused as not found); a job of any status can be linked; a general expense may have any category (Form — Yeni gider, Gideri düzenle; Liste — Dolu).
- [x] AC-4 — "Ödendi işaretle" turns an Ödenecek or overdue expense into Ödendi with the given payment date (refused after today); editing Ödendi back to Ödenecek clears the payment date and demands a due date; edits change the same record (Form — Gideri düzenle, Ödendi işaretle).
- [x] AC-5 — With a fixed clock, an Ödenecek expense due 05.12.2026 is overdue on 07.12.2026 with 2 days past due, one due on the current day is not overdue, the flip happens at Europe/Istanbul midnight (an expense due 05.12.2026 is not overdue at 2026-12-05 20:59:59 UTC, 23:59:59 local, and is overdue at 21:00:00 UTC, 06.12.2026 00:00:00 local), a paid expense is never overdue, and the overdue amount and count of the totals match the rows (Liste — Dolu, Geciken filtresi (Bu yıl)).
- [x] AC-6 — The list filters by period (Bu ay, Bu çeyrek, Bu yıl, Tümü; boundaries at Istanbul midnight, tested with a fixed clock: an expense dated 30.09.2026 is in the 3rd quarter, 01.10.2026 in the 4th), category, payment status and job (including Genel), and searches note, supplier and category ("istanbul" finds "İSTANBUL", "ışık" finds "IŞIK"); 50 per page, newest expense date first; the heading and date range name the period (Liste — Dolu, Dönem seçici açık, Geciken filtresi (Bu yıl), Filtre sonucu yok).
- [x] AC-7 — The API returns, for the whole filtered set, count, total, paid, to-be-paid, overdue amount and count and the total by category; paid + to-be-paid = total and the category totals = total; the screen shows them exactly as sent and computes nothing; a page-2 request gives the same totals as page 1 (Liste — Dolu, Geciken filtresi (Bu yıl)).
- [x] AC-8 — Loading, empty (no expense at all, with the add action only for Owner and Finance), empty for a read-only user, no filter result with "Filtreleri temizle", and API error with a retry present as the mockup tabs show, and with no figure shown where the mockup shows none (Liste — Yükleniyor, Boş (hiç gider yok), Boş (salt okunur), Filtre sonucu yok, Hata).
- [x] AC-9 — Deleting an expense asks for confirmation, then removes it from the list and all totals; cancelling changes nothing; a deleted expense is 404 afterwards (Sil — Silme onayı).
- [x] AC-10 — Two concurrent changes to the same expense (edit, mark as paid, delete) or the same category (rename, delete): one succeeds, the other gets 409 ProblemDetails "changed in the meantime"; nothing is duplicated or lost (Hata — Başkası değiştirdi; Kategoriler — Ad hatası).
- [x] AC-11 — A new organization has the six default categories and existing ones get them; add, rename and delete work; a name is required, at most 40 characters, unique ignoring case with Turkish rules ("personel" is refused next to "Personel", "ışık" next to "IŞIK"); renaming shows the new name on old expenses; deleting a category used by an expense is refused with a message, also when the request arrives with a stale list; with no category an expense cannot be saved and the form says to add a category first (Kategoriler — Liste, Ad hatası, Silme onayı, Silinemedi (kullanımda), Boş (hiç kategori yok)).
- [x] AC-12 — Every expense create, edit, payment marking and delete, and every category add, rename and delete, writes exactly one event log entry with record, event, user, time and old/new values (a delete keeps the deleted values); a change to an expense dated in an earlier month is flagged as a past-period edit; the log offers no update or delete and an attempt to change or remove an entry fails (Audit history — proven red by one deliberate break).
- [x] AC-13 — Owner and Finance can write; Sales and Viewer get 403 on every write (expense and category); Viewer reads all expenses and categories without write actions; a request without a session gets 401 (Authorization — proven red by one deliberate break: Sales or Viewer added to the writers makes the matching test fail) (Liste — Görüntüleyici (salt okunur), Boş (salt okunur)).
- [x] AC-14 — A Sales user sees only expenses linked to jobs it is responsible for: general expenses and expenses of other people's jobs are missing from the list, the count, every total and the category totals, are 404 by id, and the job filter has no "Genel" choice; the same expense appears for a Sales user once the job's responsible is that user (Authorization — proven red by one deliberate break: scope removed makes the test fail) (Liste — Satış (yalnız kendi işleri)).
- [x] AC-15 — Expenses, categories and jobs of organization B are 404 or absent for a user of organization A, including by guessed id, in lists, totals, search and the job and category pickers; an organization id in a request body is ignored; every tenant-owned expense entity has the tenant filter (Tenant isolation — proven red by one deliberate break: the filter skipped makes a DbContext-level test and the inventory test fail).
- [x] AC-16 — Money: amounts are summed exactly in decimal (e.g. 148.250,50 + 86.500 + 12.500 = 247.250,50; 0,10 + 0,20 = 0,30), stored with two decimals, never rounded by the system, and shown as ₺12.500 or ₺148.250,50 with "KDV hariç" in the heading; the totals are computed by the server, not summed by the front end (Money calculations — proven red by one deliberate break: a sum done in floating point or in the front end makes the sum test fail).
- [x] AC-17 — The Development seeder gives each demo organization about six months of expenses across all categories with some Ödenecek and some overdue, job-linked ones when 0009's demo jobs exist; a second run adds nothing; no secret is added; the seeder does not run in Production (Liste — Dolu).
- [x] AC-18 — The app shell's Giderler item is a live link to the screen and carries no "Yakında" tag (Liste — Dolu).
- [x] AC-19 — UI states match the approved mockup tabs by the VERIFY checklist (`workflows/project-overrides.md`): all 21 tabs, including keyboard path (rows, filter lists, dialogs, focus return, delete confirmation on Vazgeç), labels on every control and WCAG AA contrast.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Self-critique
Hostile-reader pass, 2026-12-07. Gaps folded into the text above are marked (folded); the rest are
open for the owner at approval, each with my recommendation.

Folded: (1) overdue on the due date itself and the Istanbul midnight flip (Requirement 4, AC-5);
(2) what Sales sees of totals and counts (Requirement 11, AC-14); (3) a category rename versus deletion
and the stale-list race (Requirement 7, AC-11); (4) amount and date boundaries (Requirements 1 and 3,
AC-2); (5) delete versus audit — removed row, values kept in the log (Requirements 8 and 10); (6) the
"Genel gider" category is not the same thing as an unlinked expense (Requirement 2).

Open, for the owner:
- **Q1 Karne net basis.** The Karne's "Gelir − gider" must say whether an expense counts by expense date
  or by payment date (BR-19 says revenue is cash basis). Recommendation: this spec files by expense
  date and stores both dates; the Karne spec decides and, if it wants cash basis, uses the payment date
  of Ödendi expenses only — no schema change needed.
- **Q2 Job "responsible".** Sales scope depends on how spec 0009 stores the job's responsible (the
  won quote's responsible, changeable or not). Recommendation: Sales scope follows the job's current
  responsible; align the wording when 0009 is approved.
- **Q3 Past-dated payment.** A payment date before the expense date is allowed here (only "not after
  today"). Recommendation: keep it; refusing it blocks entering an old bill paid in advance.
- **Q4 Expenses of cancelled or completed jobs.** Linking is allowed for any job status.
  Recommendation: keep, because late costs arrive after completion; show the job status in the picker
  when the plan builds it.
- **Q5 Overdue outside the period.** The overdue card follows the filters, so an overdue bill from a
  past month is hidden under "Bu ay". Recommendation: keep one rule (everything follows the filters);
  the "Geciken" payment filter with "Bu yıl" or "Tümü" finds them; revisit if the pilot misses
  them.
- **Q6 Existing organizations.** Default categories are added to existing organizations when the spec
  ships (a data step). Recommendation: yes, done by the migration, idempotent.
- **Q7 Size.** 19 criteria exceed the 8–10 guideline. Recommendation: one spec (see Split in
  Constraints); the owner may split categories and demo data off.
- **Q8 Domain wording.** `docs/domain.md` calls an expense "not a job's" and recurring; the owner's
  decision changes both. Recommendation: amend the domain doc in this spec's work and keep BR-12 for
  the recurring-expense spec.

Owner decisions (2026-12-07, all as recommended): Q1 expenses are filed by expense date and both dates
are stored (the Karne spec picks the basis); Q2 Sales follows the job's current responsible, aligned
with spec 0009 (Sales reads only its own jobs); Q3 a payment date before the expense date is allowed;
Q4 expenses may be linked to jobs of any status; Q5 one rule — everything follows the filters; Q6
default categories for existing organizations by an idempotent migration step; Q7 one spec; Q8 doc
updates at BUILD, BR-12 (recurring) kept for the recurring-expense spec. Out-of-scope items (recurring
expenses, receipt attachments, VAT, multi-currency, approvals) go to specs/backlog.md at BUILD.

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | |
| Fix rounds | |
| Review findings: real / noise / deferred | |
| Regressions introduced | |
| Bugs escaped to production | |
