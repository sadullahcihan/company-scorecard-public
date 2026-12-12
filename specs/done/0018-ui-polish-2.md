# Spec 0018 — UI polish 2: phone menu, disabled buttons, İşler states and small mockup gaps (mini)

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0018-plan.md`
- Self-critique: done
- Source: B-21 (headline; also 0016 VERIFY V1-5), B-17, B-22, B-27, B-28, B-29, B-49, B-56, B-57, B-59,
  B-62, B-63, B-69, B-74 and the locked-input contrast part of B-32 (`specs/backlog.md`) — owner request
  to start, 2026-12-11
- Design: new mockup for the states no approved mockup draws — https://claude.ai/artifact/BWY2u4a2uQXkJisobxYc6D
  — version `1796989444-d9ac` (visual language 1796558008-b9cf) — source
  `company-scorecard.design/0018-ui-polish-2.html` (outside the repo). Tabs: 0 Telefon menüsü — Önce
  (bugünkü uygulama, for comparison only) · 1 Kapalı (Karne) · 2 Açık (Karne) · 3 Açık (Teklif Hattı,
  Satış) · 4 Klavye · 5 Düğmeler — Pasif birincil ve meşgul birincil · 6 Kullanıcılar — Pasife al, son kurum
  sahibi (reddedildi). Every other target state is already drawn in an approved mockup version; the
  reference per item is the table "Mockup references" below. Tabs are addressed as `#<index>` (the
  mockup's own tab order, from 0). Sample data is invented and marked as such.
- Supersedes: 0014/PB-3 in part (İşler ve Gelir "Henüz iş yok" and İş detayı "İş bulunamadı" no longer keep
  the centred card with "+"; that clause said "left to B-29") and 0014/PB-1 in part (a disabled primary or
  danger button that is *not busy* no longer keeps the busy look; 0014 Q5 sent it to B-56). No other shipped
  criterion's text changes: every other item brings a screen to the mockup tab that its shipped criterion
  already names (0006 AC-11, 0008 phone criterion, 0009 AC-9/AC-11/AC-12, 0010 form tabs, 0011 AC-12,
  0012 AC-16, 0015 AC-13, 0016 Requirement 14 Telefon).

## Triage verdict
**CHANGE lane** (`workflows/change-request.md`). (a) Not a bug lane: each item is a deviation that was
triaged *defer* and accepted at ship (0005–0016), so it is recorded, agreed behavior today. (b) The look of
shared pieces changes (the shell on every page at phone width, the primary and danger button rules), so the
screenshots that prove shipped UI criteria change. (c) Blast radius: the shell, `styles.css`/`kit.css` button
rules and pages Teklif Hattı, İşler ve Gelir, İş detayı, Giderler, Karne and Ayarlar. User experience is not
none, so the "Mockup-backed UI specs" override applies: new drawings only where no approved tab exists
(the open phone menu, the disabled-not-busy button side by side with the busy one, the refused
deactivation), existing tabs for everything else.

## Intent
On a phone every screen today shows the desktop menu squeezed into a clipped horizontal strip, while all
approved phone mockups (0008, 0011, 0012, 0015, 0016) draw a "☰ Menü" button; and a handful of states on the
desktop still differ from their approved mockups — a disabled "Planı kaydet" or "Kaydet" looks busy, the
İşler figures are not compact, the İş detayı loading and error states lack parts, a refused "Pasife al"
stays clickable. This change closes these recorded gaps so that what the owner approved is what users see,
without new features, roles or business rules. Not done: anything on the sign-in page (spec 0017), UI kit
promotions, and product decisions beyond the decisions below.

## Mockup references
| Item | Page / state | Approved mockup — tab |
|---|---|---|
| B-21 | Phone header, menu closed — every page | 0008 https://claude.ai/artifact/5PvR8dCW2xEMGFeffUZ57N v1796644191-13f4 — Telefon (Bu çeyrek) (#9); also 0011 https://claude.ai/artifact/GsvHEvJ5JQL2MygVZRsahC v1796660229-cb28 — Telefon (Dolu) (#12), 0012 https://claude.ai/artifact/T2ESTPdF6F5y33gQnQ6oNp v1796776383-51ac — Telefon (Liste) (#17), 0015 https://claude.ai/artifact/2Nn7JCXHEgmEP19GG9tCNZ v1796777121-b0bd — Telefon (Bu çeyrek) (#11), 0016 https://claude.ai/artifact/HwvR2LMjZgFByfgf7C16TF v1796928726-833a — Telefon (#21); 0018 v1796989444-d9ac — Kapalı (Karne) (#1) |
| B-21 | Phone menu open, keyboard | 0018 — Açık (Karne) (#2), Açık (Teklif Hattı, Satış) (#3), Klavye (#4) — **new drawing** |
| B-56 | Disabled, not busy primary / danger button | 0009 https://claude.ai/artifact/QUevXTCQ8dE9vBCqNT3Z6X v1796644594-ba1c — Plan — Fark var (kaydedilemez) (#17); 0011 — Dolu (Kurum Sahibi) (#0, Kaydet with no change); 0018 — Düğmeler (#5) |
| B-63 | Ayarlar — saving | 0011 — Kaydediliyor (#5) |
| B-74 | Pasife al refused (last active Owner) | 0018 — Pasife al — son kurum sahibi (reddedildi) (#6), modelled on 0012 — Son kurum sahibi (reddedildi) (#11) |
| B-62 | Ayarlar users list e-mail line | 0012 — Liste (Kurum Sahibi) (#0) |
| B-27 | İşler ve Gelir list — figures, heading total, Geciken subtitle | 0009 — Liste — Dolu (açık işler) (#1), Kapalı filtresi (#2), Geciken filtresi (#3), Satış — kendi işleri (#7) |
| B-57 | İşler ve Gelir — no filter result | 0009 — Liste — Filtre sonucu yok (#5) |
| B-29 | İşler ve Gelir — empty | 0009 — Liste — Boş (#4) |
| B-28, B-29 | İş detayı — loading / error / not found | 0009 — İş detayı — Yükleniyor (#12), Hata (#13), İş bulunamadı (#14) |
| B-59 | İş detayı with a plan — gap above GEÇMİŞ | 0009 — İş detayı — Dolu (Finans) (#9), Geciken fatura (#10) |
| B-57, B-32 | Plan editor — locked (invoiced) amount field | 0009 — Plan — Düzenle (#16) |
| B-17 | Teklif Hattı — closed quotes, lost row | 0006 https://claude.ai/artifact/9qLZXLbRKte51VybYu1SV5 v1796564251-0584 — Liste — Kapananlar filtresi (#2) |
| B-49 | Giderler — expense form job picker | 0010 https://claude.ai/artifact/Ek2i6nfBBxjf7Gt9CN8h1w v1796644672-05ce — Form — Yeni gider (#10), Gideri düzenle (#12) |
| B-69 | Karne — chart card height; phone aging rows; first-load error heading | 0015 — Dolu (Bu çeyrek) (#0), Telefon (Bu çeyrek) (#11), Hata (#7) |
| — | Unchanged, for PB: desktop shell | visual language https://claude.ai/artifact/NQGQKf9eb4rfVjeWXZGCJe v1796558008-b9cf (rail, top bar); 0005 https://claude.ai/artifact/Hkj3KKo1PXyz8oEhWVJZCw v1796563817-cbaf (sign-in) |
| — | Unchanged, for PB: disabled ghost, busy primary, kit states | 0010 — Kategoriler — Liste (#16); 0007 https://claude.ai/artifact/Hk54nJMzkuBRARNBaeWt8P v1796564346-b2bb — Durum ekranları (#12–#14) |

## Changed behavior
<!-- Moved out at ship: same line format as TEMPLATE.md (→ moved to B-<n> | spec <NNNN>). -->
**Shell on a phone (B-21)**
- [x] CB-1 — At a viewport width of 760 px or less, on every signed-in page (Karne, Teklif Hattı, İşler ve
  Gelir and İş detayı, Giderler, Hedefler, Ayarlar), the dark rail and the horizontal link strip are not
  shown. The white top bar shows, left to right: a "☰" button (at least 44×44 px, accessible name "Menü",
  `aria-expanded="false"`), the page title, then the avatar and "Çıkış"; the user's name and role are not
  shown in the bar. Nothing scrolls sideways at 390 px. (0008 #9, 0011 #12, 0012 #17, 0015 #11, 0016 #21,
  0018 #1; jsdom test of the button's name and state + screenshots at 390 px of every page.)
- [x] CB-2 — Pressing "☰" opens the menu panel directly under the top bar, pushing the page down (no overlay,
  no dimming; Q2): the six links of the desktop rail in the same order and wording, the current page marked
  (blue, `aria-current="page"`), and under them the user's name and role and the organization name. The
  button then shows "✕" with `aria-expanded="true"`, its accessible name stays "Menü". The menu closes on
  the button again, on Esc (focus returns to the button), and when a link is chosen (the page opens with the
  menu closed). The same six links show for every role (a Sales user opening Hedefler still gets spec 0016's
  Yetki yok). After a resize past 760 px the rail is back and no panel shows; coming back to 760 px or less
  the menu is closed. (0018 #2, #3; jsdom tests: open, Esc with focus return, link closes, current link +
  screenshots.)
- [x] CB-3 — Keyboard and assistive technology: Tab order is "☰" → (when open) the six links → "Çıkış" →
  page content; Enter and Space toggle the button; the panel is a `nav` named "Ana menü" (one such landmark
  in the accessibility tree at a time); focus rings are visible on the white bar (`#1d4ed8`) and on the dark
  panel (`#93c5fd`); no focus trap. axe reports no violation on the phone header, open and closed.
  (0018 #4; jsdom test of order and landmarks + axe run in VERIFY.)

**Buttons and dialogs (B-56, B-63, B-74)**
- [x] CB-4 — A primary or danger button that is disabled while nothing is in progress looks unavailable:
  fill `#e2e8f0`, text `#475569` (6.15:1, pinned in the contrast test), a "not allowed" pointer, no hover
  change. Checked on: "Planı kaydet" while the plan differs from the contract or has no rows; Ayarlar
  "Kaydet" with no change; "Gideri kaydet" / "Değişiklikleri kaydet" while no category exists; the role dialog's save for the current
  role, after a refusal or a conflict; "Pasife al" / "Yeniden etkinleştir" after a conflict or a refusal
  (CB-6). A button that is disabled *because a request is in flight* keeps today's busy look (light blue
  `#93c5fd`, progress pointer) and is exposed as busy to assistive technology. (0009 #17, 0011 #0, 0018 #5;
  style/jsdom test + screenshots.)
- [x] CB-5 — Ayarlar: while the organization form saves, its submit button reads "Kaydediliyor…" with no
  spinner, then "Kaydet" again; the status text and the disabled fields are unchanged (0011 #5; jsdom test).
- [x] CB-6 — In the "Pasife al" confirmation, after the server refuses because the user is the last active
  Owner, the red refusal message shows as today and "Pasife al" becomes disabled (CB-4 look) — only
  "Vazgeç" remains; closing and reopening the dialog enables it again. The server's refusal itself is
  unchanged. (0018 #6, as 0012 #11; jsdom test.)
- [x] CB-7 — Ayarlar users list: the e-mail under each name is not a Tab stop; it is cut with "…" when long,
  the full address stays in its title (hover) and in the accessible text. The Tab path through the list is the
  actions button of each row only (0012 #0; jsdom test: no `tabindex` on the e-mail).

**İşler ve Gelir and İş detayı (B-27, B-28, B-29, B-57, B-59, B-32 part)**
- [x] CB-8 — Jobs list figures use the compact money format of the Karne (`₺2,03M`, `₺608K`, `₺0`): the four
  hero figures and a heading total — "Açık işler — ₺2,03M", "Kapalı işler — ₺440K", "Tüm işler — …", the
  total being the Sözleşme sum of every matching job (the figure the Sözleşme card shows). The Geciken
  tahsilat card's subtitle is "<n> iş" (number of matching jobs with an overdue invoice; Q1) and "geciken
  yok" at ₺0. Table rows keep full amounts (`₺285.000`). For Sales every figure and count covers only the
  Sales user's jobs, as today. Loading, error and the empty state show the heading without a total.
  (0009 #1, #2, #3, #7; format/jsdom tests + screenshots.)
- [x] CB-9 — Jobs list, no filter result: the heading reads "<title> — ₺0", the line "0 iş · Tüm tutarlar KDV
  hariç" stays, and the four hero cards are not shown (0009 #5; jsdom test + screenshot).
- [x] CB-10 — Jobs list, empty (no job at all): a full-width card without an icon, "Henüz iş yok", the
  message "Bir teklif kazanıldı olarak kapatıldığında iş otomatik açılır. Önce Teklif Hattı'ndan bir teklifi
  sonuçlandır." (Q4) and a secondary (ghost) button "Teklif Hattı'na git" that opens Teklif Hattı, shown to
  every role (Q3) (0009 #4; jsdom test + screenshot).
- [x] CB-11 — İş detayı: while loading, under the heading and hero skeletons a card with three skeleton
  rows stands for the plan table; the error and not-found states show the heading "İş" above their card; the
  not-found card has a slate "?" icon (not "+"), the message "Bu iş yok ya da bu işi görme yetkin yok." and a
  ghost button "İşler ve Gelir'e dön" (texts per Q4) that opens the list. The screen-reader loading announcement is unchanged. (0009 #12,
  #13, #14; jsdom tests + screenshots.)
- [x] CB-12 — İş detayı with a plan: 12 px between the plan card and the GEÇMİŞ card (0009 #9, #10); in the
  plan editor a locked (invoiced) amount field has fill `#f1f5f9` and text `#334155` (9.45:1; axe
  color-contrast clean) (0009 #16; style test + screenshots).

**Teklif Hattı, Giderler, Karne (B-17, B-49, B-69)**
- [x] CB-13 — Teklif Hattı, a lost quote's row shows "neden: <reason>" in small muted text under its
  KAYBEDİLDİ pill (Fiyat, Rakip, Zamanlama, Diğer — the side panel's labels), on every list and filter where
  the row appears; other rows are unchanged. The reason comes with the list (Q1) for exactly the rows the
  caller already sees. (0006 #2; integration test of the list field incl. Sales scope + jsdom test.)
- [x] CB-14 — Giderler, Yeni gider / Gideri düzenle: the "İş" picker shows the selected job as "<no> · <title>"
  in full for titles up to 40 characters at the dialog's desktop width (the B-49 case "İŞ-004 · Eğitim ve
  devreye alma"); longer titles are cut with "…" inside the field, never mid-glyph under the arrow, and the
  open list shows every title in full (0010 #10, #12; screenshot with a 40-character title).
- [x] CB-15 — Karne: at 1280×760 the v1 chart card is no taller than the 0015 #0 frame draws it (within
  4 px), so the third row starts where the mockup puts it; on a phone (390 px) each aging row keeps label, bar
  and "₺… · n teklif" on one line as 0015 #11 draws (no wrap of the amount onto its own line, no sideways
  scroll). (Screenshots against 0015 #0 and #11; karneStyle test pins the phone rule.) The first-load error
  heading stays "Bu çeyrek" without the range (Q5; not a VERIFY finding).

## Preserved behavior
- [x] PB-1 — Above 760 px the shell is unchanged: dark rail with the "ŞİRKET KARNESİ" wordmark, the six links
  and the footer; the top bar with title, name and role, avatar and Çıkış; no "☰" button. (Nav tests
  unchanged + screenshots at 1280 px.)
- [x] PB-2 — The sign-in page is unchanged in every state and width, including its busy "Giriş yapılıyor…"
  button and the tint of its disabled fields (B-13 stays for spec 0017). (Login tests unchanged + screenshot.)
- [x] PB-3 — Enabled primary, ghost and danger buttons, the disabled ghost of spec 0014 (CB-1 there) and every
  busy primary or danger button (saving in any dialog, Hedefler "Kaydediliyor…") look and behave as today.
  (Existing button tests + screenshots of an enabled ghost and a busy primary.)
- [x] PB-4 — Empty, no-result, error and no-permission cards outside CB-9–CB-11 are unchanged: Karne, Teklif
  Hattı, Giderler, Hedefler, Ayarlar, the jobs list error, İş detayı "Plan yok", the `/_ui` gallery.
  (StatePanels and page tests unchanged.)
- [x] PB-5 — No new data is exposed: the only API changes are two read-only fields (Q1) computed by the same
  tenant- and role-scoped queries as today — a Sales user's overdue job count and lost reasons cover only
  rows that user already sees; no write, route, permission or other response changes. (Integration tests
  for both fields with a Sales caller and a second organization.)
- [x] PB-6 — No text, label, accessible name, heading level, route or keyboard path changes beyond those
  listed in CB-1–CB-15; every action in a changed card does what it did; no test assertion is weakened or
  removed (tests pinning a replaced look are replaced, as named in the plan). (`scripts/check` green; diff
  review.)
- [x] PB-7 — B-22: the "TEMPORARY (plan 0007, Amendment A-1)" block leaves `frontend/.prettierignore` and its
  seven files are formatted by Prettier in one commit that changes whitespace and line breaks only (the
  frontend-format step covers them; `git diff -w` of that commit is empty).

## Out of scope
- **Spec 0017's area:** the sign-in page and anything about passwords, including **B-13** (the global
  `input:disabled` tint seen on Giriş — Yükleniyor). Note for whoever takes it: the rule is global, so the
  0011 #5 and 0016 #6 "saving" tabs must be checked too.
- **Kit promotions:** B-19, B-25, B-46, B-60, B-61, B-67 — no component moves to `frontend/src/ui/` unless
  the plan shows it is the smallest way to meet a criterion (then named in the plan).
- **B-32** except its locked-input contrast part (CB-12): the plan editor summary count, the global `.mm.bad`
  rule and the lock note's `aria-describedby` stay in the backlog entry, which is edited at ship.
- Seen while reading the 0009 mockup but never triaged (no backlog entry): the Sales heading "Açık işlerim",
  the "Geciken işler" heading for the overdue filter, and the extra subtitle "Her kazanılan teklif otomatik iş
  olur". Not included; the owner may raise them later.
- Product decisions: B-1–B-7, B-23, B-24, B-33–B-45, B-64–B-66, B-71–B-73, B-76–B-80; tests and tooling:
  B-8, B-10–B-12, B-16, B-20, B-30 (a separate trivial change is in flight), B-53, B-58, B-68; B-15, B-26,
  B-47, B-48, B-54, B-55, B-70.
- A phone layout for the entry screens (they keep their desktop layout under the new header;
  `docs/design.md`, Responsive), a menu that slides from the side, a dark mode, any change to the
  visual-language reference.

## Decisions (spec gate, 2026-12-11, all as recommended)
Q1–Q7 were open with the Analyst's recommendation each; the owner accepted every recommendation. Folded into
the criteria named:
- **Q1 Two read-only API fields — included.** The quote list item carries the lost reason (CB-13) and the jobs
  list totals carry the number of matching jobs with an overdue invoice (CB-8), each from the query that is
  already tenant- and role-scoped (PB-5). The front-end-only alternative was not taken.
- **Q2 Push-down panel.** The phone menu is a plain disclosure under the top bar: no overlay, no dimming, no
  focus trap, the rail's dark look and link rows; the name, role and organization move into it (CB-2, CB-3).
  The side drawer was not taken.
- **Q3 Every role** sees "Teklif Hattı'na git" on the empty jobs list (navigation only) (CB-10).
- **Q4 Mockup texts** for the jobs empty card and the job-not-found card only, as quoted in CB-10 and CB-11
  (0009 #4, #14); every other text is unchanged (PB-6).
- **Q5 Karne first-load error heading — kept and closed.** "Bu çeyrek" without the range stays; no period
  calculator in the browser. This part of B-69 is closed as decided (CB-15).
- **Q6 Native date fields — kept and closed.** The browser-locale display stays; this part of B-49 is closed
  as decided (no criterion; a masked date field would be its own spec).
- **Q7 One spec**, 15 changed and 7 preserved criteria; the plan runs three tracks (shell + buttons, İşler,
  the rest).

Owner decisions (2026-12-11, sadullahcihan: "Hepsini kabul, onaylıyorum", all as recommended; spec and its mockup https://claude.ai/artifact/BWY2u4a2uQXkJisobxYc6D version 1796989444-d9ac approved in one decision): Q1–Q7 decided as recorded above. Approved — sadullahcihan, 2026-12-11.

## Risks
- **Shell regression on every page** (CB-1–CB-3): the header is shared, so a mistake shows everywhere. The
  plan should keep one `nav` element per width (or hide the other from the accessibility tree), add jsdom
  tests for the toggle, and VERIFY captures every page at 390 px and 1280 px.
- **Telling busy from merely disabled** (CB-4): the busy look today comes from the bare `[disabled]` rule.
  Every button that is disabled during a request must be marked busy, or it would turn grey mid-save; the
  plan lists each such button (about twenty primary and danger buttons use `disabled={busy…}` today, in
  every dialog of Teklif Hattı, İşler, Giderler, Hedefler and Ayarlar). The sign-in button already marks itself busy and must stay as it is (PB-2).
- **Merge with spec 0017**: B-22 reformats `src/auth/roles.ts` and test helpers; 0017 may touch the same
  files. Run PB-7's formatting commit first and merge `origin/main` before review; whitespace-only conflicts.
- **API fields** (Q1): small, but they make CB-13 and CB-8 depend on the integration suite; Sales scope and
  tenant isolation are asserted (PB-5). Not a sensitive area under `docs/domain.md` (no write, no money
  calculation change, no new permission), so one-pass review stays possible.
- **Docs**: `docs/design.md` Shell (phone header and menu) and Buttons (disabled-not-busy rule) change at
  BUILD's docs step; the gallery `/_ui` gains the disabled-not-busy primary next to the busy one.

## Self-critique (hostile reader)
- "Not busy" is defined by behavior (no request in flight), not by a class, so the plan picks the marker;
  CB-4 names every known instance so the reviewer can check each.
- CB-1's 760 px is today's breakpoint (`styles.css`); the mockups draw only 390 px. Widths 761–1023 keep the
  rail (PB-1).
- CB-2 does not close the menu on a click outside it: with a push-down panel there is no "outside" to
  dismiss; Q2 chose the push-down panel, so neither outside-click nor a focus trap is added.
- CB-8's "<n> iş" drops the mockup's "₺252K ve ₺90K" list of amounts (unbounded with many jobs; the Sales tab
  #7 already draws only "2 iş").
- CB-14 uses 40 characters because job titles have no shorter limit; the plan may widen the field or shorten
  the option text, the screenshot is the proof.
- CB-15's 4 px tolerance is for font rendering; the 53 px found in 0015 VERIFY is far outside it.
- Texts change only where Q4 says so; everything else is look and layout.
- Local mockup sources were read; VERIFY compares with the published versions named above.
- CB-8's overdue job count uses the same "has an overdue invoice" predicate as the Geciken filter and the
  Geciken tahsilat amount, over the same matching rows, so "<n> iş" equals the row count of the overdue
  filter for the same status and search.
- CB-13: a lost quote with no stored reason (none is possible through the close dialog, which requires one)
  shows no "neden" line rather than an empty one.
- Spec 0017 (sign-in security, Draft) turns the top-bar name and avatar into a "Hesabım" link; CB-1 hides
  the name on a phone and CB-2 moves it into the panel. Whichever spec lands second merges `origin/main` and
  reconciles the shell (the plan records the order risk); neither spec's criteria change.
- Q6 and Q5 close parts of B-49 and B-69 by decision, so the Definition of Done deletes both entries whole.

## Definition of Done
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Criterion ↔ evidence table complete for CB-* **and** PB-* (UI: before/after screenshots, agent-captured, judged at SHIP)
- [x] Closed backlog entries deleted (B-17, B-21, B-22, B-27, B-28, B-29, B-49, B-56, B-57, B-59, B-62, B-63, B-69, B-74 — B-49's date-format part and B-69's error-heading part closed as decided by Q6 and Q5; B-32 edited) in the closing commit
- [x] Spec moved to `specs/done/` (immutable there)
