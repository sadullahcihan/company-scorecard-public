# Spec 0008 — Karne v1: the scorecard filled from quote data

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0008-plan.md`
- Self-critique: done

## Intent
When an Owner signs in today the Karne is empty: four cards say "henüz veri yok". The quote data of
spec 0006 already answers the first management questions — how much is waiting in the pipeline and
how old it is, what was won and lost this period, and how often we win. With this spec the Karne
shows exactly that, for the selected period (this month, this quarter — the default — or this
year), plus a monthly chart of won amounts, and the demo data is rich enough that every view shows
numbers. Success: an Owner opens the Karne and reads the state of sales in a few seconds; every
figure comes from the server and matches the Teklif Hattı. Not done: targets, revenue, expenses,
collections, links from a card into the quote list, export — the cards that need them stay visible
as "Yakında" placeholders.

Clarify decisions (2026-12-07, owner): (1) cards come from quotes only: open pipeline, won, lost /
abandoned, win rate, and a monthly chart of won amounts; (2) the period selector offers Bu ay / Bu
çeyrek / Bu yıl, default Bu çeyrek, boundaries in the organization's time zone (Europe/Istanbul),
the heading names the period; (3) Hedefe göre durum, Gelir − gider and Geciken tahsilat stay
visible as "Yakında" cards saying which release brings them; (4) all four roles read the Karne;
(5) the figures come from one server-side computation, the front end sums nothing; (6) the
Development demo data is extended so month, quarter and year views are all filled, including on the
existing development database.

Analyst's definitions (written here so the plan and the tests share them; the owner confirms at the
gate): the open pipeline counts quotes in status SENT and REVISED_SENT only — drafts and closed
quotes are excluded — at their current revision's amount, and shows today's state whatever period is
selected; age is whole days in the organization's time zone since the first sending, in the buckets
0–30, 31–60 and 61 and more days; "expired" is a passed validity date among the open quotes
(same rule as spec 0006); won amount is the contract amount, lost and abandoned amounts are the
quote's current amount at closing; a quote belongs to a period by its closing date; the win rate is
won / (won + lost) by count and abandoned quotes are not in it; "Bu yıl" is the calendar year.

## Requirements
1. **Open pipeline card.** Shows the total amount and the count of open quotes, where open means
   SENT or REVISED_SENT; drafts are not counted and the card says so ("taslaklar hariç"). The card
   does not depend on the selected period.
2. **Aging.** The open quotes are split by age into 0–30, 31–60 and 61 and more days (age = whole
   days since the first sending, in the organization's time zone), each bucket with its count and
   amount; the three buckets add up to the card's count and amount. Beside the split the Karne shows
   how many open quotes have a passed validity date.
3. **Won card.** The count and total contract amount of quotes closed as won within the selected
   period, by closing date.
4. **Lost / abandoned card.** The total amount and count of quotes closed as lost within the
   period, and the count and amount of those closed as abandoned, both by closing date.
5. **Win rate card.** Won count divided by (won count + lost count) in the period, shown as a whole
   percent (halves away from zero). Abandoned quotes are not in it. When no quote was won or lost in
   the period the card shows "—" and says no quote was concluded.
6. **Monthly chart.** A bar chart of the won amount per month over the calendar year of the selected
   period (January to December), by closing month. Months without a win show ₺0; months that have
   not come yet show no bar. The chart has no target series: its legend, text description and table
   alternative name only "Kazanılan". With no won quote in the year the chart shows its empty message.
7. **Period.** The user picks Bu ay, Bu çeyrek or Bu yıl; the default on every visit is Bu çeyrek.
   Months, quarters and years are calendar periods bounded by midnight in the organization's time
   zone (Europe/Istanbul), the end of a period being inclusive of its last day. The page heading names
   the period ("Aralık 2026", "2026 4. çeyrek", "2026 yılı") and the date range is stated under it.
   Changing the period refreshes the period-based cards and the chart; the open pipeline and aging
   keep today's state.
8. **Placeholder cards.** Hedefe göre durum, Gelir − gider and Geciken tahsilat stay on the Karne as
   cards marked "Yakında", each with one line naming the release that brings it (Hedefler and İşler
   ve Gelir; İşler ve Gelir and Giderler; İşler ve Gelir). They show no figure and no "—" as if data
   were missing.
9. **Figures come from the server.** One request returns every figure of the selected period
   (cards, aging, expired count, the 12 monthly amounts); the front end only formats and never adds,
   divides or counts. Amounts are in the organization's currency (TRY), excluding VAT, formatted as in
   the existing money formatters (`₺395.000`, short `₺2,14M`, halves away from zero, missing `—`).
10. **Access and tenancy.** Owner, Sales, Finance and Viewer all read the Karne; the Karne has no
    write action. Only the caller's organization is counted: another organization's quotes never
    enter any figure, whatever the request carries. A caller without a valid session is refused.
11. **Demo data.** In Development, every demo organization gets closed quotes (won, lost and
    abandoned) with closing dates spread over the last 12 months, and a few open quotes of varied age
    (some in each aging bucket, at least one expired), so the month, quarter and year views all show
    figures on the day the seed runs, including the first day of a period. The extension also works
    on the existing development database, which already holds the spec 0006 demo quotes: it adds
    only the missing demo set, never changes or removes an existing quote, and running it again adds
    nothing. It runs in Development only and adds no secret.
12. **States.** The Karne has loading, empty (the organization has no quote at all), "no result in
    this period", error and read-only-user presentations as the mockup tabs show; a Viewer sees the
    same figures as an Owner.

## User experience
- **Flow:** sign in → Karne opens on Bu çeyrek → read the four cards, the monthly chart and the aging
  split → change the period with the Dönem chip (Bu ay / Bu çeyrek / Bu yıl) → cards and chart
  refresh. The Karne is read-only; "Teklif Hattı'na git" appears only in the empty state, for Owner
  and Sales.
- **States:** Karne — Dolu (Bu çeyrek), Bu ay, Bu yıl, Dönem seçici açık, Yükleniyor, Boş (hiç teklif
  yok), Dönemde sonuç yok, Hata, Görüntüleyici, Telefon (Bu çeyrek). There is no "no permission"
  state: all four roles may read the Karne.
- **Design reference:** https://claude.ai/artifact/5PvR8dCW2xEMGFeffUZ57N — version 1796644191-13f4
  (visual language 1796558008-b9cf; source outside the repo). Tabs (index): 0 Dolu (Bu çeyrek) · 1 Bu ay · 2 Bu yıl ·
  3 Dönem seçici açık · 4 Yükleniyor · 5 Boş (hiç teklif yok) · 6 Dönemde sonuç yok · 7 Hata ·
  8 Görüntüleyici · 9 Telefon (Bu çeyrek). New patterns called out at the gate: the "Yakında" card
  (dashed border, neutral, with a tag); the aging split card (label, bar, amount and count per
  bucket); the first hero card is light because the dark target card does not exist until targets do;
  a single-series bar chart.
- **Accessibility:** the period chip opens a list that arrow keys move through, Enter selects and Esc
  closes, with a label on the chip; the chart has a title, a text description and the "Tablo olarak
  göster" table; loading is announced; every card reads as label then figure then line; WCAG AA
  contrast, 44px targets, visible focus; the Karne reads on a phone in one column (390 px).

## Constraints & out of scope
- Sensitive area: Tenant isolation · Money calculations (`docs/domain.md`) — every fix round
  re-reviewed; the isolation criterion and each money criterion proven red by one deliberate break;
  ship stops for the owner.
- Builds on specs 0005, 0006 and 0007 (shipped). Scorecard totals are derived at read time and never
  stored (BR-15); no schema change is expected.
- Kit: the shipped bar chart always draws a target legend, table column and description; showing a
  single series is a backward-compatible change to it inside this spec (0007 tests stay green).
- The aggregate must stay within the scorecard response budget (`docs/architecture.md`, under 2 s at
  2,000 quotes per organization per year).
- Out of scope: targets, revenue, expenses, collections and everything computed from them, drill-down
  links from a card or a bar to the quote list, export, fiscal-year periods, a custom date range,
  remembering the selected period, comparison with a previous period, quote creation from the Karne.
- Size: one user capability (read the Karne), 12 criteria; no split proposed.
- Self-critique decisions (2026-12-07, owner, all as recommended): single-series bar chart by a
  backward-compatible kit change in this spec; aging buckets 0–30, 31–60, 61+ days; "Bu yıl" is the
  calendar year (fiscal year with Targets); the open card and aging show today's state whatever the
  period; won uses the contract amount, lost and abandoned the quote's current amount; the period is
  not remembered (Bu çeyrek on every visit); the first hero card is light (a new pattern until
  targets bring the dark card); a phone tab is kept (docs/design.md); "Yakında" lines name the menu,
  not a version; the seeder marker mechanism is the plan's choice.

## Acceptance criteria
- [x] AC-1 — The open card counts quotes in SENT and REVISED_SENT only, at their current amount (total and count); a draft, a won, a lost and an abandoned quote are not in it; the figure does not change when the period changes (Karne — Dolu (Bu çeyrek), Bu ay, Bu yıl).
- [x] AC-2 — The aging split puts a quote of age 30 days in 0–30, 31 in 31–60, 60 in 31–60 and 61 in 61+, age counted in whole Europe/Istanbul days since first sending (tested with a fixed clock across local midnight); the three buckets sum to the open card's count and amount; the expired count equals the open quotes whose validity date is before today, and a quote valid through today is not expired (Karne — Dolu (Bu çeyrek)).
- [x] AC-3 — Won count and amount, and lost and abandoned counts and amounts, include exactly the quotes whose closing date falls in the period and use the contract amount for won and the current amount for lost and abandoned; a quote closed one instant before the period start is outside it (Karne — Dolu (Bu çeyrek), Bu ay, Bu yıl).
- [x] AC-4 — The win rate is won / (won + lost) by count rounded to a whole percent with halves away from zero (4 of 7 → %57, 1 of 2 → %50, 11 of 19 → %58), abandoned quotes are excluded (adding an abandoned quote changes nothing), and with no won or lost quote in the period the figure is "—" with no division error (Karne — Dolu (Bu çeyrek), Dönemde sonuç yok).
- [x] AC-5 — Period boundaries are computed in Europe/Istanbul: with a fixed clock, a quote closed at 2026-09-30 23:59:59 local belongs to the 3rd quarter and one closed at 2026-10-01 00:00:00 local to the 4th (the same instants in UTC are 20:59:59 and 21:00:00 on 30.09); the same holds at month and year boundaries; the default period is Bu çeyrek and the heading and date range name the period ("2026 4. çeyrek · 01.10.2026 – 31.12.2026", "Aralık 2026", "2026 yılı") (Karne — Dolu (Bu çeyrek), Bu ay, Bu yıl, Dönem seçici açık).
- [x] AC-6 — The chart has twelve months of the period's year, each month's bar equals the won amount closed in that month (Europe/Istanbul), months without a win show ₺0, months in the future have no bar, the three months of a quarter add up to the won card of that quarter, no target is drawn, and the legend, description and table name only "Kazanılan"; with no won quote in the year the empty message shows (Karne — Dolu (Bu çeyrek), Bu yıl).
- [x] AC-7 — The three "Yakında" cards are on the Karne in every filled state with their release line and no figure or "—"; the front end renders every figure exactly as the API sends it (an API response whose parts do not add up is shown as given, nothing is summed or recomputed), and one request serves all figures of a period (Karne — Dolu (Bu çeyrek)).
- [x] AC-8 — Tenant isolation: with quotes in two organizations, the Karne of organization A counts only A's quotes in every card, bucket and month, whatever the request carries (an organization id in a query or header is ignored); a user of organization B sees B's figures only (Tenant isolation — proven red by one deliberate break: the tenant filter skipped on the quote query makes the isolation test fail).
- [x] AC-9 — Authorization and input: Owner, Sales, Finance and Viewer each get the figures with 200 and no write action is offered; a request without a session gets 401; an unknown period value gets a 400 ProblemDetails (no default is guessed) (Authorization — proven red by one deliberate break: a role removed from the readers makes the matching test fail) (Karne — Görüntüleyici).
- [x] AC-10 — Money: amounts are summed exactly in decimal (e.g. 395.000,10 + 128.500,20 = 523.500,30 before display), shown by the money formatters (`₺523.500`, `₺2,14M`, halves away from zero, a missing value `—`); the won sum of a period is not changed by lost or abandoned quotes (Money calculations — proven red by one deliberate break: lost amounts added into the won sum make the sum test fail).
- [x] AC-11 — Demo data: after the Development seed, each demo organization has won, lost and abandoned quotes closed in the last 12 months and open quotes in each aging bucket with at least one expired, so month, quarter and year views all show a won count above zero and a lost count above zero on the seed day; on a database that already has the spec 0006 demo quotes the seed adds only the missing set and leaves every existing quote and revision unchanged; a second run adds nothing; quote numbers stay unique and sequential; outside Development the seed does not run.
- [x] AC-12 — UI states match the approved mockup tabs by the VERIFY checklist (`workflows/project-overrides.md`): Dolu, Bu ay, Bu yıl, Dönem seçici açık (arrow keys, Enter, Esc), Yükleniyor (also while the period changes), Boş (no quote at all; the action only for Owner and Sales), Dönemde sonuç yok, Hata (plain message, retry), Görüntüleyici (same figures as the Owner) and Telefon (one column); keyboard path, labels and WCAG AA contrast hold in each.

## Evidence (VERIFY, independent QA subagent: verify round 1 after review rounds 1–2; verify round 2 after fix round 2 and review round 3)
CHECK GREEN (full, 11 steps, 259 s) @434443f · later commits touch specs/ only (rule 6) · check.conf unchanged (no residue run). Sensitive area: Tenant isolation · Money calculations; every fix round re-reviewed (review rounds 2 and 3 clean of Medium+). Gallery (app vs mockup, 10 states + full page and table): https://claude.ai/artifact/NAyfmJ1ivaUkwyEvHm9CV1 — version 1796648615-c229; axe colour contrast 0 violations, no page errors, only localhost.
| Criterion | Evidence | Status |
|---|---|---|
| AC-1 | `AC1_OpenCard_CountsSentAndRevisedSentOnly_AtCurrentAmount`, `AC1_OpenCard_IsTheSameForMonthQuarterYear`; Karne.test `AC1_open_card_shows_api_figures_and_taslaklar_hariç`; S-0/S-1/S-2 | PASS |
| AC-2 | `AC2_AgeBuckets_30Is0to30_31And60Are31to60_61Is61Plus`, `AC2_ExpiredCount_ValidThroughTodayIsNotExpired`, `AC2_AgingBuckets_CutOffsFollowLocalMidnight`, `AC2_Buckets_AgreeWithQuoteAging`; AgingCard.test `AC2_three_buckets_and_expired_line`; S-0 | PASS |
| AC-3 | `AC3_ClosedInPeriod_UsesContractForWonAndCurrentAmountForLostAbandoned`, `AC3_QuoteClosedOneInstantBeforePeriodStart_IsOutside`; Karne.test `AC3_cards_per_period`; S-0/S-1/S-2 | PASS |
| AC-4 | `AC4_WinRate_Rounds_4of7_1of2_11of19_HalvesAwayFromZero`, `AC4_NoWonOrLost_IsNullWithoutDivisionError`, `AC4_AbandonedQuotesDoNotChangeWinRate`, `AC4_NoWonOrLost_WinRateIsNull`; Karne.test `AC4_win_rate_dash_when_no_quote_concluded`; S-0, S-6 | PASS |
| AC-5 | `AC5_Q3_Q4_Boundary_AtIstanbulMidnight` (fixed clock, UTC 20:59:59 / 21:00:00), `AC5_Period_LabelsAndRanges`, `AC5_StartOfDay_IsLocalMidnightInUtc`, `AC5_StartOfDay_OneInstantBeforeIsTheOtherDay`; Karne.test `AC5_default_is_quarter_heading_and_range`; S-0…S-3 | PASS |
| AC-6 | `AC6_Months_AreWonAmountsByIstanbulMonth_FutureMonthsAreNull`, `AC6_QuarterMonthsAddUpToWonCard`; BarChart.test `AC6_single_series_names_only_Kazanilan`, `AC6_default_props_keep_target_series`; Karne.test `AC6_chart_shows_twelve_months_of_won_amounts_with_no_target`, `AC6_chart_empty_message_when_no_won_in_year`; S-0 full page with the table open | PASS |
| AC-7 | `AC7_OneRequest_ReturnsEveryFigure`; Karne.test `AC7_soon_cards_without_figures`, `AC7_renders_inconsistent_response_as_given`, `AC7_one_request_per_period`; S-0 full page, S-4, S-5, S-7, S-9 | PASS |
| AC-8 | `KarneTenantIsolationTests` (3); deliberate break: `IgnoreQueryFilters()` on the Karne queries → 3 red | PASS (broken: tenant filter) |
| AC-9 | `AC9_EachRole_Gets200` (4 roles), `AC9_NoSession_Gets401`, `AC9_UnknownOrMissingPeriod_Gets400ProblemDetails`, `KarneRoles_AreReadersOnly`; S-8; deliberate break: Viewer removed → red | PASS (broken: role removed) |
| AC-10 | `AC10_Decimal_Sum_395000_10_Plus_128500_20_Is_523500_30`, `AC10_WonSum_IsNotChangedByLostOrAbandoned`; Karne.test `AC10_money_formats_523500_and_2_14M_and_missing_dash`; deliberate break: lost into the won sum → red | PASS (broken: lost into won sum) |
| AC-11 | `KarneDemoTopUpTests` (4 seed instants, existing database, second run, outside Development) and `AC11_DevelopmentInitializer_SeedsAndTopsUp_AndASecondStartAddsNothing`; fix-1 break: initializer in Production → red | PASS |
| AC-12 | Karne.test `AC12_*` (loading, empty per role, no result, error, chip keyboard path, phone one column); S-0…S-9 against tabs 0–9 by the checklist; deviations accepted in A-1; phone header strip vs mockup hamburger deferred (B-21, owner at ship) | PASS |
| Budget | `Budget_TwoThousandQuotesPerOrganization_AnswersUnderTwoSeconds` | PASS |

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 |
| Fix rounds | 2 |
| Review findings: real / noise / deferred | 6 / 6 / 3 (B-20…B-22) |
| Regressions introduced | 0 |
| Bugs escaped to production | n/a (not deployed) |
