# Spec 0007 — Front-end UI kit and formatting

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0007-plan.md`
- Self-critique: done

## Intent
The next screens (Quote pipeline, Jobs & Revenue, Scorecard) all use the same visual language:
tables, status pills, filter bars, hero cards, a target-vs-actual chart, note cards and the
empty / loading / error / no-permission states. Without a shared kit every screen rebuilds them
and drifts from `docs/design.md`. Success: the patterns of the visual language exist once as
tested, accessible building blocks, visible together on a development-only gallery page, and the
front-end code is formatted automatically. Not done: any back-end change, any business screen, a
chart library, Storybook.

Clarify decisions (2026-12-06, owner): (1) the kit covers table, status pill, filter bar, hero card
with progress bar, target-vs-actual bar chart, note card and callout, empty / loading / error /
no-permission states, dialog, and display formatters for money and dates (tr-TR); (2) own small SVG
chart, no library, with a table alternative for screen readers; (3) a development-only gallery page
`/_ui` instead of Storybook — also the target of VERIFY screenshots; (4) a small mockup with a tab
per component and state, approved with the spec; (5) Prettier wired into check in this spec, and
the Inter font served from the app with its OFL licence.

Self-critique decisions (2026-12-06, owner): the short money format chooses its unit on the rounded
value (999.600 → `₺1,00M`, not `₺1.000K`), halves rounded away from zero; `/_ui` is removed from the
production build at build time and a test proves the bundle holds none of its code; existing
front-end files are formatted by Prettier in one formatting commit.

## Requirements
1. Table: column headers, rows, an optional total row, a selected row; rows reachable by keyboard
   and selectable with Enter, the selection announced; loading (skeleton rows) and empty (message
   and optional action) states.
2. Status pill: one pill per status of the domain (quote, revenue line, job) in the colour the
   token table assigns; the text is always written; plus the neutral dashed info tag.
3. Filter bar: selection chips that open a list (arrow keys move, Enter selects, Esc closes), a
   search field and a primary action on the right.
4. Hero card: label, figure, sub line; the first card dark with a progress bar announced with its
   value; an alarm figure in red; loading and empty ("—", "henüz veri yok") states.
5. Bar chart: target and actual bar per month, legend bottom-left and footnote bottom-right; a text
   description and a "show as table" alternative; an empty state; no third-party chart library.
6. Note card (neutral) and callout (positive, green).
7. State panels: error (plain message, retry), no permission (message and the user's role), empty
   (message and action).
8. Dialog: form dialog and confirmation dialog; focus moves into the dialog, stays inside, Esc
   closes, focus returns to the opener; a dangerous action in red.
9. Formatters (display only): money full (`₺395.000`), short (`₺395K`, `₺2,14M`), negative
   (`−₺226.000`), missing value `—`; the short unit is chosen on the rounded value (999.600 →
   `₺1,00M`), halves rounded away from zero; date `28.11.2026`, date-time in Europe/Istanbul. They format
   values given by the API and never compute business values.
10. A gallery page `/_ui` shows every component in every state with sample data; it exists only in
    development builds and is absent from the production build.
11. Front-end code is formatted by Prettier; `scripts/check` fails on unformatted code. The Inter
    font is served by the app with its licence file; no external font request.

## User experience
- **Flow:** developer opens `/_ui` (development only) → picks a component in the side list → sees
  each state.
- **States:** Tablo — Dolu, Yükleniyor, Boş · Durum etiketi — Tümü · Filtre çubuğu — Varsayılan,
  Açık seçim · Kahraman kart — Dolu, Yükleniyor, Boş · Bar grafik — Dolu, Boş · Not kartları ·
  Durum ekranları — Hata, Yetki yok, Boş · Diyalog — Form, Onay · Biçimleyiciler.
- **Design reference:** https://claude.ai/artifact/Hk54nJMzkuBRARNBaeWt8P — version 1796564346-b2bb
  (visual language 1796558008-b9cf). New patterns (called out at the gate): the open filter list,
  the "show as table" chart alternative, the dashed info tag.
- **Accessibility:** WCAG AA contrast for every pill and text (including the sub line on the dark
  card), visible focus ring, 44px targets, labelled controls, chart with title, description and
  table alternative, reduced-motion respected for skeletons.

## Constraints & out of scope
- No sensitive area: front end only, no data access, no money calculation (formatters display only).
- Touches only `frontend/**`, `scripts/check.conf` (Prettier step) and docs; no back-end file and no
  database schema (parallel-run rule, owner 2026-12-06). Starts its BUILD after spec 0005 is merged
  to main; spec 0006's front end waits for this spec.
- Node stays 22.12 (B-10); a new package must support it.
- Existing 0005 screens may adopt kit components only where no visible change results.
- Out of scope: business screens, Storybook, a chart library, dark mode, phone layouts beyond the
  existing shell, icon set.

## Acceptance criteria
- [x] AC-1 — Table renders headers, rows, total row and selection; a row is reached with Tab and selected with Enter (announced as selected); loading and empty states render (Tablo — Dolu, Yükleniyor, Boş).
- [x] AC-2 — Each domain status renders its token colour and text; every pill colour pair has contrast ≥ 4.5:1, checked by a test over all pairs (Durum etiketi — Tümü).
- [x] AC-3 — Filter chip opens its list; arrow keys, Enter and Esc behave as specified; the chosen value shows on the chip (Filtre çubuğu — Varsayılan, Açık seçim).
- [x] AC-4 — Hero cards render filled, loading and empty; the progress bar exposes its value to assistive technology (Kahraman kart — Dolu, Yükleniyor, Boş).
- [x] AC-5 — The bar chart draws target and actual per month from given values, a missing actual draws no bar, the description and table alternative list the same values; the empty state renders (Bar grafik — Dolu, Boş).
- [x] AC-6 — Note card, callout and the three state panels render as specified (Not kartları; Durum ekranları — Hata, Yetki yok, Boş).
- [x] AC-7 — Dialog: focus moves in, Tab stays inside, Esc closes and focus returns to the opener; the confirmation dialog uses `alertdialog` (Diyalog — Form, Onay).
- [x] AC-8 — Formatters give exactly the outputs of the Biçimleyiciler tab for each input, including 999, 1.000, 1.499, 1.500, 999.499, 999.600, 1.000.000, 1.005.000, negatives, zero, null, and a UTC time crossing midnight in Europe/Istanbul.
- [x] AC-9 — `/_ui` is reachable in development and absent from the production build (no route, no gallery code in the bundle).
- [x] AC-10 — `scripts/check` fails on an unformatted front-end file (proven once on purpose) and passes after formatting; the font loads from the app (no external request) and its licence file is present.
- [x] AC-11 — Gallery states match the approved mockup tabs by the VERIFY checklist (`workflows/project-overrides.md`).

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Evidence (VERIFY, independent QA subagent: verify round 1 after review round 1 and fix round 1; fix round 2 checked by the coordinator)
CHECK GREEN (full, 11 steps, 226 s) @7ad4c85 · later commits touch specs/ only (rule 6) · RESIDUE CLEAN (full + fast) at BUILD; check.conf gained `frontend-format` (one-shot, inventory line present).
| Criterion | Evidence | Status |
|---|---|---|
| AC-1 | DataTable.test AC1_renders_headers_rows_and_total_row, AC1_tab_reaches_a_row_and_enter_selects_and_announces_it, AC1_loading_renders_skeleton_rows, AC1_empty_renders_message_and_action; S-1, S-2, S-3 | PASS |
| AC-2 | StatusPill.test AC2_each_domain_status_renders_its_text_and_tone, AC2_info_tag_renders_dashed_neutral_text; contrast.test AC2_every_pill_colour_pair_has_contrast_at_least_4_5; S-4 | PASS |
| AC-3 | FilterBar.test AC3_chip_opens_list_and_arrow_keys_move, AC3_enter_selects_closes_and_shows_value_on_chip, AC3_escape_closes_without_change_and_returns_focus, AC3_search_and_primary_action_are_labelled; S-5, S-6 | PASS |
| AC-4 | HeroCard.test AC4_filled_cards_render_and_alarm_is_red, AC4_progress_bar_exposes_its_value, AC4_loading_and_empty_states; S-7, S-8, S-9 | PASS |
| AC-5 | BarChart.test AC5_draws_target_and_actual_per_month, AC5_missing_actual_draws_no_bar, AC5_description_and_table_list_the_same_values, AC5_empty_state_renders; S-10, S-11 | PASS |
| AC-6 | Notes.test AC6_note_card_and_callout_render; StatePanels.test AC6_error_panel_is_an_alert_with_retry, AC6_no_permission_panel_shows_role, AC6_empty_panel_shows_message_and_action; S-12…S-15 | PASS |
| AC-7 | Dialog.test AC7_focus_moves_into_the_dialog, AC7_tab_stays_inside, AC7_escape_closes_and_focus_returns_to_opener, AC7_escape_and_tab_work_when_focus_left_the_dialog, AC7_confirm_dialog_is_alertdialog_with_danger_action; S-16, S-17 | PASS |
| AC-8 | format.test AC8_money_full, AC8_money_short_boundaries, AC8_negative_zero_and_null, AC8_date_and_datetime_cross_midnight_in_istanbul; S-18 | PASS |
| AC-9 | UiGallery.test AC9_gallery_renders_in_development_without_sign_in, AC9_gallery_route_is_not_matched_outside_development, AC9_every_mockup_state_is_reachable; assert-prod-bundle.mjs green in the full run @7ad4c85; deliberate break (guard → true) turned the build red | PASS |
| AC-10 | tooling.test AC10_prettier_config_rejects_unformatted_source, AC10_font_is_bundled_with_no_external_url, AC10_font_licence_file_is_present; deliberate break (mis-indented line) turned frontend-format red; network log localhost only | PASS |
| AC-11 | S-1…S-18 vs mockup tabs M-0…M-17 by the 5-item checklist (verify round 1; S-6 re-captured after V-3). Gallery https://claude.ai/artifact/5QTF4P6jgwj4Qenm3YsFha version 1796620364-e2b7. S-1…S-18 agent-captured, judged by sadullahcihan at SHIP, 2026-12-07 | PASS |

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 |
| Fix rounds | 2 |
| Review findings: real / noise / deferred | 4 / 5 / 0 |
| Regressions introduced | 0 |
| Bugs escaped to production | n/a (not deployed) |
