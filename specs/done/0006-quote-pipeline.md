# Spec 0006 — Quote pipeline: customers, versioned quotes, closing

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0006-plan.md`
- Self-critique: done

## Intent
Sales people today track quotes in e-mail and Excel; revisions get lost and nobody sees how old an
open quote is. With this spec a Sales user (or the Owner) opens a quote for a customer, marks it
sent, adds revisions when the customer answers, and closes it as won, lost (with a reason) or
abandoned. Success: the open pipeline with each quote's status and age is on one screen, the
revision chain R0, R1, … of the selected quote is never lost, and every status change and revision
is recorded. Not done: turning a won quote into a job and revenue plan (Jobs & Revenue spec), the
win-rate report (Scorecard spec), Excel import, quote PDF, a separate customer screen.

Clarify decisions (2026-12-06, owner): (1) won only closes the quote — the conversion wizard comes
with the Jobs & Revenue spec; (2) Owner and Sales write, Finance and Viewer read; Sales sees all
quotes of the organization with a "Responsible" filter; (3) quote number `TKF-YYYY-NNN` per
organization and year, sequential, never reused, year from the creation date in Europe/Istanbul;
(4) edits of a draft overwrite R0, every change after sending is a new revision, closed quotes are
immutable, amount in TRY and greater than zero; (5) age counts days since first sending (a draft
since creation); a passed validity date shows an "expired" tag and does not change the status;
(6) lost reason from a fixed list (price / competitor / timing / other) with an optional note, no
reason for abandoned, every status change and revision appended to an event log; (7) a light
customer card (name, contact, tags) added from the quote form; a customer with quotes cannot be
deleted.

Self-critique decisions (2026-12-06, owner): the responsible is the creator and cannot be changed in
this spec; the validity date is required and not before today (also on a revision); amounts go up
to 999.999.999,99 with two decimals; the list shows 50 quotes per page sorted by last change, newest
first, and the heading count and total cover all quotes matching the filter (not only the page);
search ignores letter case the Turkish way (İ/i, I/ı).

## Requirements
1. Customer: a name (required, unique within the organization ignoring letter case), contact and
   tags. Owner and Sales add and edit customers from the quote form; a customer that has quotes
   cannot be deleted.
2. A Sales user or the Owner opens a quote with customer, title, amount (TRY, greater than zero),
   validity date and scope note. It starts as TASLAK (draft) with revision R0, the creator as
   responsible, and gets the next number `TKF-<year>-<NNN>` of its organization for the creation
   year (Europe/Istanbul); numbers are never reused and two quotes never share one. The amount is at
   most 999.999.999,99 with two decimals; the validity date is required and not before today; the
   responsible cannot be changed in this spec.
3. While TASLAK, edits overwrite R0. "Mark as sent" sets GÖNDERİLDİ and records the sending date
   (the system sends no e-mail).
4. On a sent quote (GÖNDERİLDİ or REVİZYONDA) a change of amount, validity or scope is a new
   revision R(n+1) with a required change note; the status becomes REVİZYONDA; earlier revisions are
   kept unchanged; the latest revision is the current one.
5. Closing: KAZANILDI (won; contract amount is the current revision's amount), KAYBEDİLDİ (lost;
   reason required: price / competitor / timing / other, optional note) or VAZGEÇİLDİ (abandoned; no
   reason). Only a sent quote can be won or lost; a draft or sent quote can be abandoned. A closed
   quote cannot change.
6. Two users changing the same quote at once: the second change is refused with a "changed in the
   meantime" message and nothing is lost or duplicated (no two revisions with the same number).
7. The pipeline lists quotes with title, number, current revision, responsible, customer, current
   amount, status, age in days and an "expired" tag when the validity date has passed; filters:
   status (open = TASLAK, GÖNDERİLDİ, REVİZYONDA — default; closed; all), responsible, and a text
   search over title, number and customer (case-insensitive, Turkish rules for İ/i and I/ı). 50
   quotes per page, last changed first. The heading shows the count and the total current
   amount of the quotes matching the filter (all pages), both from the API; the front end computes nothing.
8. Selecting a quote shows its customer, responsible, validity, status and the full revision chain
   (number, amount, scope or change note, date), current revision highlighted; a closed quote also
   shows the closing date, the user, and the lost reason.
9. Every status change and every revision is appended to the organization's event log (what, which
   quote, who, when); entries are never changed or deleted.
10. Finance and Viewer see the same pipeline and details without any write action; the API refuses
    their writes. All of this is tenant data: another organization's customers and quotes behave as
    if they do not exist.
11. Age and expiry use the organization's time zone (Europe/Istanbul) and the current date from
    the server clock.

## User experience
- **Flow:** Teklif Hattı → list (open) → select a quote → side panel (revision chain) → New quote
  (form, optionally New customer) → Mark as sent → Add revision → Close (won / lost with reason /
  abandoned) → Closed filter shows it.
- **States:**
  - List: loading · filled with selection · closed filter · empty · no filter results · error ·
    read-only (Finance/Viewer).
  - Form: new quote · validation error · new customer.
  - Send: draft with "Mark as sent".
  - Revision: add revision.
  - Close: won confirmation · lost with reason · abandoned confirmation.
  - Error: changed in the meantime.
- **Design reference:** https://claude.ai/artifact/9qLZXLbRKte51VybYu1SV5 — version 1796564251-0584
  (visual language 1796558008-b9cf). Tabs: Liste — Yükleniyor, Dolu (seçili teklif), Kapananlar
  filtresi, Boş, Filtre sonucu yok, Hata, Görüntüleyici (salt okunur) · Form — Yeni teklif,
  Doğrulama hatası, Yeni müşteri · Gönder — Taslağı gönder · Revizyon — Revizyon ekle · Sonuçlandır —
  Kazanıldı, Kaybedildi (neden), Vazgeçildi · Hata — Başkası değiştirdi. New pattern (called out at
  the gate): the dashed "süresi geçti" info tag.
- **Accessibility:** table rows focusable and selectable with Enter; dialogs keep focus inside,
  Esc closes, focus returns to the opener; field errors linked to their fields and focus on the
  error summary; lost reason as a labelled radio group; WCAG AA contrast; 44px targets.

## Constraints & out of scope
- Sensitive area: Tenant isolation · Authorization · Audit history (`docs/domain.md`) — every fix
  round re-reviewed; each isolation, authorization and append-only criterion proven red by one
  deliberate break; ship stops for the owner.
- Builds on spec 0005 (tenant filter, default deny, ProblemDetails, app shell); its back end starts
  after 0005 is merged to main, its front end after spec 0007 (UI kit) is merged to main.
- Only this spec changes the database schema while it runs (parallel-run rule, owner 2026-12-06).
- Money: amounts are stored and shown as entered (decimal, TRY, whole kuruş allowed); the only sum is
  the listed total, computed by the API.
- Out of scope: job conversion and revenue plan, win-rate report, Excel import, quote PDF, e-mail
  sending, customer screen and deletion UI, archiving, attachments, multiple currencies, editing or
  reopening a closed quote.

## Acceptance criteria
- [x] AC-1 — A Sales user creates a quote for an existing customer: it appears as TASLAK, R0, with the next number of the year (`TKF-2026-047` after `TKF-2026-046`), the user as responsible; numbers stay unique when two quotes are created at the same moment, and the first quote of a new year (Europe/Istanbul) gets `-001` (Form — Yeni teklif).
- [x] AC-2 — Invalid input (missing customer or title, amount ≤ 0, over 999.999.999,99, more than two decimals or not a number, validity missing or before today) returns a 400 ProblemDetails with a message per field; the form shows the summary and the field messages (Form — Doğrulama hatası).
- [x] AC-3 — A new customer added from the form is selected in it; a second customer with the same name in another letter case is refused; deleting a customer that has quotes is refused (Form — Yeni müşteri).
- [x] AC-4 — A draft's edit overwrites R0 (still one revision); "Mark as sent" sets GÖNDERİLDİ, records the date and starts the age (Gönder — Taslağı gönder).
- [x] AC-5 — On a sent quote a change creates R(n+1) with its note, the status becomes REVİZYONDA, the earlier revisions are unchanged and listed in order; a change without a note is refused (Revizyon — Revizyon ekle; Liste — Dolu).
- [x] AC-6 — Won keeps the current revision's amount as contract amount; lost requires one of the four reasons; abandoned needs none; a draft cannot be won or lost; any change to a closed quote is refused (Sonuçlandır — Kazanıldı, Kaybedildi, Vazgeçildi; Liste — Kapananlar filtresi).
- [x] AC-7 — Two concurrent changes to the same quote: one succeeds, the other gets 409 ProblemDetails "changed in the meantime"; no duplicate revision number exists (Hata — Başkası değiştirdi).
- [x] AC-8 — The list filters by status (open default, closed, all), responsible and search text ("istanbul" finds "İSTANBUL", "ışık" finds "IŞIK"); 50 per page, last changed first, count and total over all matching quotes; age in days and the "expired" tag are correct at the day boundary in Europe/Istanbul (tested with a fixed clock); count and total come from the API (Liste — Dolu, Boş, Filtre sonucu yok, Yükleniyor, Hata).
- [x] AC-9 — Every status change and revision writes one event log entry (quote, event, user, time); the log offers no update or delete, and an attempt to change an entry fails (Audit history — proven red by one deliberate break).
- [x] AC-10 — Finance and Viewer see list and details without write actions; their write requests get 403; customers and quotes of organization B are 404 for a user of A, including by guessed id and number (Tenant isolation, Authorization — each proven red by one deliberate break) (Liste — Görüntüleyici).
- [x] AC-11 — UI states match the approved mockup tabs by the VERIFY checklist (`workflows/project-overrides.md`), including keyboard path, focus handling in dialogs, labels and WCAG AA contrast.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Evidence (VERIFY, independent QA subagent: verify round 1 after review rounds 1–2, verify round 2 after fix round 2 and review round 3)
CHECK GREEN (full, 11 steps, 274 s) @6557663 · later commits touch specs/ only (rule 6) · check.conf unchanged (no residue run). Sensitive area: every fix round re-reviewed (review rounds 2 and 3 clean).
| Criterion | Evidence | Status |
|---|---|---|
| AC-1 | `AC1_SalesCreatesQuote_IsDraftR0WithNextNumberAndCreatorResponsible`, `AC1_ConcurrentCreates_GetDistinctConsecutiveNumbers`, `AC1_FirstQuoteOfNewIstanbulYear_Gets001`, `AC1_NumbersArePerOrganization`, `AC1_RefusedCreate_ReturnsItsNumber_NoGap`; QuoteForm.test `AC1_new_quote_form_creates_a_draft_and_selects_it`; S-8 | PASS |
| AC-2 | `AC2_InvalidQuote_Returns400WithMessagePerField`, `AC2_ValidityToday_IsAccepted`, `AC2_BoundaryAmounts_AreAccepted`, unit validator/rules tests; QuoteForm.test AC2_* (summary, field messages, focus; non-number refused); S-9 | PASS |
| AC-3 | `AC3_NewCustomerWithTags_IsReturnedAndSelectableForAQuote`, `AC3_DuplicateCustomerTitleInOtherCase_IsRefused`, `AC3_DeleteCustomerWithQuotes_IsRefused`; CustomerDialog.test AC3_*; S-10 | PASS |
| AC-4 | `AC4_DraftEdit_OverwritesR0_SendSetsSentAndStartsAge`; QuoteActions.test AC4_* (incl. draft R0 "düzenlenebilir"); S-11 | PASS |
| AC-5 | `AC5_RevisionOnSentQuote_AppendsNextAndKeepsEarlier`, `AC5_RevisionWithoutNote_IsRefused`, `AC5_RevisionOnDraft_IsRefused_AndRevisionValidityIsNotBeforeToday`; QuoteActions.test AC5_*; S-2, S-12 | PASS |
| AC-6 | `AC6_Won_KeepsCurrentAmountAsContract`, `AC6_LostNeedsReason_AbandonedNeedsNone`, `AC6_DraftCannotBeWonOrLost`, `AC6_ClosedQuote_RefusesEveryChange`; QuoteActions.test AC6_* (won, lost radio group, abandoned, `AC6_a_draft_can_be_abandoned`); S-3, S-11, S-13, S-14, S-15 | PASS |
| AC-7 | `AC7_ParallelRevisions_OneSucceedsOther409_NoDuplicateNumber`, `AC7_StaleVersion_Gets409ChangedInTheMeantime`, `AC7_StaleEditWithIdenticalValues_IsStillRefused`; QuoteActions.test AC7_*; S-16 | PASS |
| AC-8 | `AC8_FiltersStatusResponsibleAndTurkishSearch`, `AC8_PagingCountAndTotal_CoverAllMatches`, `AC8_AgeAndExpiry_AtIstanbulMidnight`, unit aging tests; QuotePipelinePage.test AC8_* (`AC8_heading_shows_api_count_and_total`, states, pager); S-1…S-6, S-17 | PASS |
| AC-9 | `AC9_EachStatusChangeAndRevision_WritesOneEvent`, `AC9_Database_RefusesUpdateDeleteTruncate`, `AC9_Context_RefusesChangedAppendOnlyEntries`, `AC9_Context_RefusesDeletedAppendOnlyEntries`; deliberate breaks: triggers removed → red; DbContext guard off → 4 red | PASS |
| AC-10 | `AC10_FinanceAndViewer_ReadButWritesGet403`, `AC10_CrossTenant_QuotesAndCustomers_Are404ByIdAndNumber`, `AC10_OrganizationIdInBody_IsIgnoredForQuotes`, `AC10_DbContextAsOrganizationA_SeesNoRowOfOrganizationB`, `AC4_EveryTenantOwnedEntity_HasTheTenantQueryFilter`; QuotePermissions.test AC10_*; deliberate breaks: Finance/Viewer in writers → red; Quote filter skipped → DbContext-level test and inventory test red; S-7 | PASS |
| AC-11 | S-1…S-17 vs mockup tabs by the 5-item checklist (verify rounds 1–2; S-17 pager has no tab, spec Requirement 7); axe colour-contrast 0 violations in all 17 states; `AC11_muted_lines_on_the_selected_row_and_current_revision_meet_WCAG_AA`; keyboard/focus tests `AC11_*`. Gallery https://claude.ai/artifact/LTwZDMApxFRTFoHuHqhWDL version 1796638641-e0e5. S-1…S-17 agent-captured, judged by sadullahcihan at SHIP, 2026-12-07 (also checked live with every seeded role) | PASS |

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 |
| Fix rounds | 2 |
| Review findings: real / noise / deferred | 8 / 6 / 4 (B-15…B-18) |
| Regressions introduced | 0 |
| Bugs escaped to production | n/a (not deployed) |
