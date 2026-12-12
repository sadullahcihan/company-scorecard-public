# Spec 0015 — Karne v2: Gelir − gider and Geciken tahsilat cards

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0015-plan.md`
- Self-critique: done

## Intent
Since spec 0008 the Karne answers the sales questions, but two of its three "Yakında" cards wait for
data that now exists: jobs, invoices and collections (spec 0009) and expenses (spec 0010). With this
spec the Karne replaces the "Gelir − gider" and "Geciken tahsilat" placeholders with real cards. An
Owner opening the Karne reads, for the selected period, how much money came in and how much went
out and the difference, and, as of today, how much invoiced money is late and how late. Success: the
two figures appear in the same load as the rest of the Karne, match what İşler ve Gelir and Giderler
show for the same facts, and never show anything a role may not see on those screens. Not done:
"Hedefe göre durum" (it stays "Yakında" until the Hedefler spec), targets, projections, drill-down
screens, export, fiscal-year periods.

Decided definitions (Q1–Q9, recorded in the Self-critique):
- Karne v1 has no revenue figure. Its nearest figure, "Kazanılan", is a sales figure (contract
  amounts of quotes won in the period), not money in. Revenue is counted on a **cash basis**, as
  the domain already decides for actuals (BR-9, BR-19): the non-cancelled collections dated in the
  period (Q1).
- Expenses are counted on the same cash basis: expenses marked **Ödendi**, by their **payment date**
  (this settles B-43 / spec 0010 Q1). Unpaid (Ödenecek) expenses are not in the result (Q2).
- "Geciken tahsilat" is today's state, like the open pipeline: it does not change with the period
  (Q4).
- Sales sees "Geciken tahsilat" for its own jobs only and does not see "Gelir − gider" at all; Owner,
  Finance and Viewer see both cards for the whole organization (Q3).
- A negative result is a minus sign in ink, never red (Q6); there are no links from the cards (Q5);
  the overdue card shows one figure with the oldest age, no age split (Q8); the speed promise covers
  the volumes of Requirement 13 (Q7); the BR-19 past-period flag is not on the Karne yet (Q9).

## Requirements
1. **Gelir − gider card.** For the selected period the card shows three amounts: **Tahsil edilen**
   (revenue), **Ödenen gider** (expenses) and the **result** = Tahsil edilen − Ödenen gider, the result
   being the card's main figure.
   - Tahsil edilen = the sum of the amounts of the organization's collections that are not cancelled
     and whose collection date falls in the period. A cancelled collection is never counted, whatever
     its date.
   - Ödenen gider = the sum of the amounts of the organization's expenses whose payment status is
     Ödendi and whose payment date falls in the period, whether linked to a job or general. An
     Ödenecek expense is not counted, whatever its expense date or due date. A deleted expense is not
     counted.
   - A period contains a date when the date is on or after the period's first day and on or before its
     last day (collection and payment dates are calendar dates, spec 0009 / 0010).
   - The card states its basis in one line: "Nakit esası: tahsilat ve ödeme tarihine göre · KDV hariç".
2. **Negative and zero result.** When Ödenen gider exceeds Tahsil edilen the result is negative and is
   shown with a minus sign before the currency (`−₺120K`) and the line "Gider, tahsilatı aştı". It is
   not coloured red (red is reserved for overdue, lost and errors, `docs/design.md`; Q6). A result of
   exactly zero shows `₺0`. When the period has neither a collection nor a paid expense, all three
   amounts are `₺0` and the card says "Bu dönemde tahsilat ve ödeme yok".
3. **No expense recorded yet.** When the organization has no expense at all (any date, any status),
   the card still shows Tahsil edilen and the result, Ödenen gider shows `₺0`, and the card says
   "Henüz gider girilmedi — sonuç yalnız tahsilattır" so a high result is not mistaken for profit.
   When the organization has expenses but none paid in the period, Ödenen gider is `₺0` without that
   line.
4. **Geciken tahsilat card.** As of today in the organization's time zone, the card shows the
   **overdue amount** as its main figure (in the overdue red), the number of overdue invoices, the
   number of distinct jobs they belong to, and the age of the oldest overdue invoice in days.
   - An invoice counts when it is not cancelled, its remaining amount (invoice amount − sum of its
     non-cancelled collections) is above zero, and today is after its due date (invoice date + the
     payment term copied onto it), exactly as spec 0009 Requirement 8 defines overdue. On the due date
     itself it does not count.
   - Overdue amount = the sum of the remaining amounts of the counted invoices (not their full
     amounts).
   - Days overdue = today − due date in whole days; the card shows the largest.
   - The card does not change when the period changes (Q4).
   - The card says where the detail lives: "Ayrıntı: İşler ve Gelir → Tahsilat: Geciken" (text, not a
     link; Q5).
5. **Nothing overdue.** When no invoice counts, the card shows `₺0` (not red) and "Geciken fatura yok";
   when the organization has no invoice at all it shows `₺0` and "Henüz fatura kesilmedi".
6. **Agreement with the other screens.** For the same user and the same day, the Karne's overdue
   amount equals the Geciken figure of İşler ve Gelir filtered to Durum: Tümü and Tahsilat: Geciken,
   and the overdue invoice count matches the overdue invoices of those jobs. The Ödenen gider of a
   period equals the sum of the Ödendi expenses whose payment date is in that period as recorded on
   Giderler (Giderler itself filters by expense date, so its period total is not expected to match;
   the card's basis line says so).
7. **Roles.** Owner, Finance and Viewer see both cards for the whole organization. Sales sees the
   Geciken tahsilat card computed only from the jobs it is responsible for (the job's current
   responsible, as spec 0009 and 0010 define Sales scope), labelled "Senin işlerin", and does not see
   the Gelir − gider card: the card is absent from the page and its figures are never sent to a Sales
   user (Q3). The Karne stays read-only for every role; a caller without a session is refused.
8. **Tenancy.** Every amount and count comes only from the caller's organization; another
   organization's collections, invoices, jobs and expenses never enter any figure, whatever the
   request carries.
9. **Period.** The Dönem chip, its values (Bu ay, Bu çeyrek — default, Bu yıl), the calendar periods
   bounded in Europe/Istanbul, the heading and the date range are exactly those of spec 0008. The
   fiscal-year start stored by spec 0011 is not used ("Bu yıl" stays the calendar year until the
   Hedefler spec). Changing the period refreshes Gelir − gider; Geciken tahsilat keeps today's state.
10. **Figures come from the server.** The two cards arrive in the same single load as every other
    Karne figure of the period; the result, the overdue amount, the counts and the oldest age are
    computed by the server, and the front end only formats them (it never subtracts, adds or counts).
    Money is TRY excluding VAT, summed exactly in decimal, and shown with the existing short money
    format (`₺1,05M`, `₺342K`, `₺0`, `−₺120K`, halves away from zero).
11. **Hedefe göre durum stays a placeholder.** It remains a "Yakında" card with no figure; its line
    becomes "Hedefler menüsüyle gelir." (İşler ve Gelir has shipped). The three cards sit in one row
    in the order Gelir − gider, Geciken tahsilat, Hedefe göre durum.
12. **States.** Loading (both cards as skeletons, also while the period changes), error (the Karne's
    existing error panel; neither card shows a figure; Hedefe göre durum stays), Karne empty (no quote
    at all: the v1 empty state, and the two cards still show their own figures because expenses can
    exist without quotes), and the per-card states of Requirements 2, 3 and 5, each as the mockup tabs
    show. A phone shows the cards in one column.
13. **Performance.** The Karne, including both cards, keeps the scorecard response budget (under 2 s)
    for an organization with 2,000 quotes per year and three years of history: 1,000 jobs, 6,000
    invoices, 10,000 collections and 12,000 expenses (Q7).
14. **Demo data.** On the day the Development seed runs, Bu çeyrek and Bu yıl show a non-zero Tahsil
    edilen, a non-zero Ödenen gider and a non-zero overdue amount from the existing demo sets of specs
    0009 and 0010; if they do not, the demo data is topped up (Development only, idempotent, adding
    nothing on a second run, no secret, no change to existing demo records).

## User experience
- **Flow:** sign in → Karne opens on Bu çeyrek → read the four v1 cards, the chart and the aging split
  → read the row below: Gelir − gider (period), Geciken tahsilat (today), Hedefe göre durum (Yakında)
  → change the period with the Dönem chip → Gelir − gider refreshes, Geciken tahsilat stays. There is
  no new action and no link (Q5; drill-down links are backlog B-64).
- **States:** Karne — Dolu (Bu çeyrek) · Bu ay (negatif sonuç) · Bu yıl · Geciken yok · Henüz gider
  yok · Dönemde hareket yok · Yükleniyor · Hata · Boş (hiç teklif yok) · Görüntüleyici · Satış (yalnız
  kendi işleri) · Telefon (Bu çeyrek). Finance sees what the Owner sees (no separate tab). There is no
  "no permission" page state: Sales simply does not get the Gelir − gider card.
- **Design reference:** https://claude.ai/artifact/2Nn7JCXHEgmEP19GG9tCNZ — version `1796777121-b0bd` — source `company-scorecard.design/0015-karne-v2.html`
  (outside the repo; visual language 1796558008-b9cf). The mockup's header line still reads "Taslak:
  Q1–Q9 sahibin onayını bekler"; it was drawn with the recommendations the owner then accepted, so
  every tab shows the decided behavior and the header line carries no meaning for VERIFY. Tabs (index): 0 Dolu (Bu çeyrek) · 1 Bu ay (negatif sonuç) ·
  2 Bu yıl · 3 Geciken yok · 4 Henüz gider yok · 5 Dönemde hareket yok · 6 Yükleniyor · 7 Hata ·
  8 Boş (hiç teklif yok) · 9 Görüntüleyici · 10 Satış (yalnız kendi işleri) · 11 Telefon (Bu çeyrek).
  Sample data is invented and marked as such. New patterns (accepted at the gate): a hero card with a
  two-line key/value breakdown under the figure (Gelir − gider); a signed negative figure in ink, not
  red (Q6); the overdue figure in red on a light card; a row that mixes real cards with one "Yakında"
  card; the "Senin işlerin" scope tag on a card.
- **Accessibility:** each card reads as label, figure, breakdown lines, then the note; a negative
  result is read as "eksi" (the minus sign carries an accessible name); the overdue figure is not
  conveyed by colour alone (its label says "Geciken"); loading is announced as in v1; the scope tag is
  text; WCAG AA contrast for red-on-white figures and muted lines; the phone layout is one column at
  390 px.

## Constraints & out of scope
- Sensitive area: Tenant isolation · Money calculations · Authorization (`docs/domain.md`) — every fix
  round re-reviewed; the isolation, money and Sales-scope criteria are each proven red by one
  deliberate break; ship stops for the owner (UI spec).
- Builds on specs 0008 (Karne, period, single load, formatters), 0009 (invoices, collections, due date,
  overdue, Sales scope), 0010 (expenses, payment status and date, Sales scope) and 0011 (fiscal year
  stored only). Scorecard figures are derived at read time and never stored (BR-15); no schema change
  is expected.
- Runs beside spec 0014 (UI polish), which touches shared UI components the Karne uses (error and
  empty cards) but not the Karne's figures; the plan sequences the shared files.
- Docs to update at BUILD's docs step once approved: `docs/domain.md` (Karne v2 definitions: the cash
  basis of Gelir − gider, the Karne overdue figure, Sales scope on the Karne), `docs/architecture.md`
  (the Karne API section), `docs/security.md` (Sales reads the Karne without Gelir − gider).
- Out of scope: Hedefe göre durum and targets; the 3-month projection; drill-down links from a card
  (Q5, B-64); a period or custom range other than v1's; fiscal-year periods; comparison with a previous
  period; an overdue age split (0–30 / 31–60 / 61+) or a list of the largest overdue invoices (Q8, B-66); overdue
  payables (Ödenecek expenses past due) on the Karne; job profitability (B-44); flagging past-period
  edits on the Karne (BR-19; Q9, B-65); export; any write action.
- Size: one user capability (read two more Karne cards), 13 criteria — above the 8–10 guideline
  because isolation, authorization and money each carry their own deliberate-break criterion; no
  split proposed (splitting the two cards would repeat the same Karne, role and isolation review).

## Acceptance criteria
- [x] AC-1 — Tahsil edilen sums exactly the non-cancelled collections dated in the period. Worked example (Bu çeyrek = 01.10.2026–31.12.2026, today 09.12.2026): collections of ₺250.000 on 15.10, ₺400.000,50 on 05.11 and ₺30.000 on 02.12 count; ₺75.000 on 30.09 (previous quarter) and a cancelled ₺100.000 on 20.11 do not → Tahsil edilen = ₺680.000,50; a collection dated 01.10.2026 is in the 4th quarter and one dated 30.09.2026 in the 3rd (Karne — Dolu (Bu çeyrek)).
- [x] AC-2 — Ödenen gider sums exactly the Ödendi expenses whose payment date is in the period, job-linked and general alike. Same example: paid 03.10 ₺200.000 (expense date 25.09), paid 10.11 ₺148.250,50 (expense date 01.11), paid 01.10 ₺12.500 (expense date 30.09) count; an Ödenecek ₺90.000 dated 20.11 (due 20.12) and a deleted expense do not → Ödenen gider = ₺360.750,50; marking the Ödenecek one paid on 09.12.2026 raises it to ₺450.750,50 (Karne — Dolu (Bu çeyrek)).
- [x] AC-3 — Result = Tahsil edilen − Ödenen gider, computed by the server in decimal: ₺680.000,50 − ₺360.750,50 = ₺319.250,00, shown `₺319K` with the lines "Tahsil edilen ₺680K" and "Ödenen gider ₺361K" and the basis line; for Bu ay (December) with ₺30.000 collected and ₺150.000 paid the result is −₺120.000,00, shown `−₺120K` in ink (not red) with "Gider, tahsilatı aştı"; equal amounts give `₺0` (Karne — Dolu (Bu çeyrek), Bu ay (negatif sonuç)).
- [x] AC-4 — With no collection and no paid expense in the period all three amounts are `₺0` and the card says "Bu dönemde tahsilat ve ödeme yok"; with no expense at all in the organization Ödenen gider is `₺0` and the card says "Henüz gider girilmedi — sonuç yalnız tahsilattır", a line that disappears as soon as one expense of any status exists (Karne — Dönemde hareket yok, Henüz gider yok).
- [x] AC-5 — Overdue follows spec 0009 Requirement 8 with a fixed clock in Europe/Istanbul. Worked example (today 09.12.2026): FT-101 (İŞ-003) ₺180.000, invoiced 20.10 with 30 days (due 19.11), nothing collected → 20 days, counts ₺180.000; FT-102 (İŞ-004) ₺120.000, invoiced 15.10 with 15 days (due 30.10), ₺30.000 collected → 40 days, counts ₺90.000; FT-106 (İŞ-002) ₺72.000, invoiced 01.11 with 30 days (due 01.12) → 8 days, counts ₺72.000; FT-103 (İŞ-004) ₺72.000 due 09.12.2026 (today) does not count; FT-104 fully collected and FT-105 cancelled do not count → overdue ₺342.000, 3 fatura, 3 iş, en eski 40 gün; FT-103 counts from 10.12.2026 00:00 local (09.12.2026 21:00 UTC) with 1 day (Karne — Dolu (Bu çeyrek)).
- [x] AC-6 — A partial collection lowers the overdue amount by its amount and the invoice keeps counting while anything remains; cancelling that collection raises the amount back; collecting the remainder removes the invoice from the count; the overdue figure, counts and oldest age are identical for Bu ay, Bu çeyrek and Bu yıl (Karne — Dolu (Bu çeyrek), Bu ay (negatif sonuç), Bu yıl).
- [x] AC-7 — With no overdue invoice the card shows `₺0` (not red) and "Geciken fatura yok"; with no invoice at all it shows `₺0` and "Henüz fatura kesilmedi" (Karne — Geciken yok).
- [x] AC-8 — For the same user and day the Karne's overdue amount equals the Geciken figure of İşler ve Gelir with Durum: Tümü and Tahsilat: Geciken, for an Owner and for a Sales user, on the seeded demo data and on the AC-5 data.
- [x] AC-9 — Authorization: Owner, Finance and Viewer receive both cards with whole-organization figures; a Sales user responsible for İŞ-003 only receives the overdue card with ₺180.000, 1 fatura, 1 iş, labelled "Senin işlerin", and the response to Sales contains no Tahsil edilen, Ödenen gider or result values, and the page shows no Gelir − gider card; a request without a session gets 401 (Authorization — proven red by two deliberate breaks: the Sales job scope removed from the overdue figure, and the Gelir − gider values sent to Sales, each make a test fail) (Karne — Görüntüleyici, Satış (yalnız kendi işleri)).
- [x] AC-10 — Tenant isolation: with collections, invoices, jobs and expenses in organizations A and B, every figure of both cards for a user of A counts only A's records, whatever the request carries (an organization id in a query or header is ignored) (Tenant isolation — proven red by one deliberate break: the tenant filter skipped on one of the new queries makes the isolation test fail).
- [x] AC-11 — Money: the result and the overdue amount are exact decimal sums (e.g. 0,10 + 0,20 collected − 0,30 paid = 0,00; 999.999.999,99 collected − 0,01 paid = 999.999.999,98), the front end renders exactly what the API sends (an API response whose result does not equal its two parts is shown as given) and every Karne figure of a period arrives in one request (Money calculations — proven red by one deliberate break: Ödenecek expenses added into Ödenen gider, or a cancelled collection counted, makes the sum test fail).
- [x] AC-12 — Period and layout: the Dönem chip and heading behave as spec 0008 AC-5; changing the period refreshes Gelir − gider and leaves Geciken tahsilat unchanged; after changing the fiscal-year start in Ayarlar every figure is unchanged (calendar periods); the row shows Gelir − gider, Geciken tahsilat and the "Yakında" Hedefe göre durum card with the line "Hedefler menüsüyle gelir." and no figure; the Budget test answers under 2 s with the volumes of Requirement 13; after the Development seed Bu çeyrek and Bu yıl show non-zero Tahsil edilen, Ödenen gider and overdue, and a second seed run adds nothing (Karne — Dolu (Bu çeyrek), Bu yıl).
- [x] AC-13 — UI states match the approved mockup tabs by the VERIFY checklist (`workflows/project-overrides.md`): Dolu (Bu çeyrek), Bu ay (negatif sonuç), Bu yıl, Geciken yok, Henüz gider yok, Dönemde hareket yok, Yükleniyor (skeleton cards, also on period change), Hata (no figure in either card, retry), Boş (hiç teklif yok; both cards with their figures), Görüntüleyici (same figures as the Owner), Satış (overdue scoped, no Gelir − gider card) and Telefon (one column); keyboard path, the negative sign read as "eksi", labels and WCAG AA contrast hold in each.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed (`docs/domain.md`, `docs/architecture.md`, `docs/security.md` as listed above)
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Self-critique
Hostile-reader pass, 2026-12-09. Folded into the text: (1) the due date itself is not overdue and the
flip is at Istanbul midnight (AC-5); (2) the overdue amount is the remaining amount, not the invoice
amount (Requirement 4); (3) cancelled collections and deleted or unpaid expenses are excluded
(Requirement 1, AC-1, AC-2); (4) Karne empty (no quote) still shows the two cards because expenses
exist without quotes (Requirement 12); (5) "no expense ever" is told apart from "no payment in this
period" (Requirement 3); (6) Giderler's period total is by expense date and is not expected to match
(Requirement 6); (7) the Hedefe göre durum line no longer names İşler ve Gelir (Requirement 11); (8)
card order puts the "Yakında" card last (Requirement 11).

Decisions on Q1–Q9 (spec gate, 2026-12-09, all as recommended), folded into the Intent, Requirements and
criteria:
- **Q1 Revenue.** Money collected in the period, by collection date (cash basis, BR-9 / BR-19) — not
  invoices issued, not contracts won (Requirement 1, AC-1).
- **Q2 Expenses.** Expenses marked Ödendi, by payment date; Ödenecek expenses are not counted. This
  settles B-43 / spec 0010 Q1 (Requirement 1, AC-2, AC-3).
- **Q3 Roles.** Owner, Finance and Viewer see both cards for the whole organization; Sales sees
  Geciken tahsilat for its own jobs only ("Senin işlerin") and never receives Gelir − gider
  (Requirement 7, AC-9).
- **Q4 Overdue and the period.** Geciken tahsilat is today's state and does not follow the period
  (Requirements 4 and 9, AC-6).
- **Q5 Links.** No link from the cards; a text pointer to İşler ve Gelir → Tahsilat: Geciken. Karne
  drill-down links are backlog B-64 (Requirement 4, User experience).
- **Q6 Negative result.** A minus sign in ink with "Gider, tahsilatı aştı"; no red, the visual language
  is unchanged (Requirement 2, AC-3).
- **Q7 Volume.** Under 2 s with 2,000 quotes a year and three years of history: 1,000 jobs, 6,000
  invoices, 10,000 collections and 12,000 expenses (Requirement 13, AC-12).
- **Q8 Overdue detail.** One figure with counts and the oldest age; an age split or a list of the
  largest late invoices is backlog B-66.
- **Q9 Past-period flag.** The BR-19 flag is not on the Karne in this spec; backlog B-65.

Owner decisions (2026-12-09 12:40 +03:00, sadullahcihan: "İkisini de önerilerle onaylıyorum", all as recommended; spec and its mockup https://claude.ai/artifact/2Nn7JCXHEgmEP19GG9tCNZ version 1796777121-b0bd approved in one decision): Q1 revenue = collections by collection date (cash basis); Q2 paid expenses by payment date (settles B-43); Q3 Owner/Finance/Viewer see both cards company-wide, Sales sees only its own jobs' overdue and no Gelir − gider; Q4 overdue is today's state; Q5 no links now (B-64); Q6 negative result in ink, not red; Q7 the stated volume; Q8 no age split (B-66); Q9 no past-period flag yet (B-65).

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | |
| Fix rounds | |
| Review findings: real / noise / deferred | |
| Regressions introduced | |
| Bugs escaped to production | |
