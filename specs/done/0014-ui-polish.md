# Spec 0014 — UI polish: disabled ghost buttons, empty and no-result cards, Giderler loading (mini)

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0014-plan.md`
- Self-critique: done
- Source: B-18, B-31, B-50, B-51, B-52 (`specs/backlog.md`) — owner request to start, 2026-12-08
- Design: no new mockup. Every target state is already drawn in an approved mockup version (visual
  language 1796558008-b9cf); the reference per state is the table "Mockup references" below. Tabs are
  addressed as `#<index>` (the mockup's own tab order, from 0).
- Supersedes: none — no shipped criterion's text changes. The changed states are brought to the
  mockup tabs that 0006 AC-11, 0009 AC-12/AC-18 and 0010 AC-8/AC-19 already name; the kit's own
  states (0007 AC-1, AC-6) stay as they are.

## Triage verdict
**CHANGE lane** (`workflows/change-request.md`). (a) Not a bug lane: each item is a deviation that was
triaged *defer* and accepted at ship (0006, 0009, 0010), so it is recorded, agreed behavior today.
(b) The look of shared states changes on several screens, so the screenshots that prove the shipped
UI criteria change. (c) Blast radius: the button styles, the empty-state panel and the shell are
shared components used on Teklif Hattı, İşler ve Gelir, Giderler, Karne, Ayarlar and the `/_ui`
gallery — CHANGE lane even if (b) were read as trivial. User experience is not none, so the
"Mockup-backed UI specs" override applies; it is met by the existing approved tabs (no new mockup).

## Intent
Users see a few states that do not look like the approved designs: a disabled secondary button looks
like a pale active primary button with a "busy" cursor, "Filtreleri temizle" looks like the main
action, and the empty and no-result cards of the list screens are small centred boxes with a "+" icon
where the designs draw a full-width card without an icon. This change fixes these once, in the shared
pieces, so every screen that uses them matches its approved mockup — with no change to texts,
behavior or the API.

## Mockup references
| Page / state | Approved mockup — tab |
|---|---|
| Disabled ghost button (any page, e.g. used category "Sil") | 0010 https://claude.ai/artifact/Ek2i6nfBBxjf7Gt9CN8h1w v1796644672-05ce — Kategoriler — Liste (#16) |
| Teklif Hattı — empty (no quote) | 0006 https://claude.ai/artifact/9qLZXLbRKte51VybYu1SV5 v1796564251-0584 — Liste — Boş (#3) |
| Teklif Hattı — empty, read-only user (no action) | no tab of its own: 0006 Liste — Boş (#3) for the card, 0010 Liste — Boş (salt okunur) (#5) for the card without action |
| Teklif Hattı — no filter result | 0006 — Liste — Filtre sonucu yok (#4) |
| İşler ve Gelir — no filter result | 0009 https://claude.ai/artifact/QUevXTCQ8dE9vBCqNT3Z6X v1796644594-ba1c — Liste — Filtre sonucu yok (#5) |
| İş detayı — no plan (with and without the action) | 0009 — İş detayı — Plan yok (#11) |
| Giderler — empty / empty read-only / no filter result | 0010 — Liste — Boş (hiç gider yok) (#4), Boş (salt okunur) (#5), Filtre sonucu yok (#6) |
| Giderler — loading | 0010 — Liste — Yükleniyor (#0) |
| Unchanged, for PB: Karne empty | 0008 https://claude.ai/artifact/5PvR8dCW2xEMGFeffUZ57N v1796644191-13f4 — Boş (hiç teklif yok) (#5) |
| Unchanged, for PB: kit states and table loading | 0007 https://claude.ai/artifact/Hk54nJMzkuBRARNBaeWt8P v1796564346-b2bb — Tablo — Yükleniyor (#1), Durum ekranları — Hata (#12), Yetki yok (#13), Boş (#14) |
| Unchanged, for PB: error cards | 0006 Liste — Hata (#5), 0009 Liste — Hata (#6), 0010 Liste — Hata (#7) |
| Unchanged, for PB: shell wordmark | visual language https://claude.ai/artifact/NQGQKf9eb4rfVjeWXZGCJe v1796558008-b9cf (rail) and 0005 https://claude.ai/artifact/Hkj3KKo1PXyz8oEhWVJZCw v1796563817-cbaf (rail, Giriş) — see Q1 |

## Changed behavior
<!-- Moved out at ship: same line format as TEMPLATE.md (→ moved to B-<n> | spec <NNNN>). -->
- [x] CB-1 — A disabled secondary (ghost) button looks disabled on every page and in every dialog:
  grey fill `#f1f5f9`, text `#475569`, border `#cbd5e1`, a "not allowed" pointer, no hover change —
  never the light-blue primary fill or the "busy" (progress) pointer. Checked on: Önceki / Sonraki at
  the list ends on Teklif Hattı, İşler ve Gelir and Giderler; "Sil" of a used category (Giderler →
  Kategorileri yönet); "Sil" of an invoiced row in the plan editor; Düzenle / Revizyon ekle while a
  quote action is in progress. Its text keeps at least 4.5:1 contrast against its fill (computed and
  pinned in the contrast test; 6.9:1 expected); its accessible name, its disabled state for assistive
  technology and its place in the keyboard order are unchanged (0010 Kategoriler — Liste #16;
  style/jsdom test + screenshots).
- [x] CB-2 — The disabled-ghost look is one shared rule: it is the same whether or not the Giderler
  screen has been opened in the session (e.g. Teklif Hattı's Önceki at the first page right after
  sign-in), and the Giderler-only dialog rule is gone (B-51). The `/_ui` gallery shows a ghost button
  enabled and disabled side by side (B-31) (test that renders a disabled ghost button with only the
  shared styles + gallery screenshot).
- [x] CB-3 — The "no filter result" cards on Teklif Hattı, İşler ve Gelir and Giderler have no round
  icon, span the content width under the filter bar, and show "Filtreleri temizle" as a secondary
  (ghost) button; title, message and the button's effect (all filters and the search reset) are
  unchanged (0006 #4, 0009 #5, 0010 #6; jsdom test on the button class and no icon + screenshots).
- [x] CB-4 — The empty cards on Teklif Hattı (no quote; with "+ Yeni Teklif" for Owner and Sales,
  without an action for a read-only user), Giderler (no expense; read-only) and İş detayı (no plan;
  with "Plan oluştur" for Owner and Finance, without for others) have no round icon and span the
  content width; where an action is shown it stays the primary button; texts unchanged (0006 #3,
  0010 #4 and #5, 0009 #11; jsdom test + screenshots).
- [x] CB-5 — Giderler while loading: the summary strip skeleton is one bar across its card (not four
  blocks), and the table area shows skeleton bars with no column header row above them; the filter
  bar is drawn at once as today and the screen-reader loading announcement is unchanged (0010
  Liste — Yükleniyor #0; jsdom test: no column header while loading, headers back once loaded +
  screenshot).

## Preserved behavior
- [x] PB-1 — Enabled buttons look and behave as today (primary, ghost with its hover, danger), and a
  disabled *primary* or danger button — busy while saving or signing in, or "Planı kaydet" while the
  plan differs from the contract — keeps today's look and cursor (Q5) (existing tests + screenshots
  of an enabled ghost and a busy primary).
- [x] PB-2 — Error, no-permission and "coming soon" cards stay centred with their round icon and
  primary action on every page that uses them: list errors on Teklif Hattı, İşler ve Gelir and
  Giderler, the quote side-panel error, İş detayı error, the Karne error, Ayarlar (no permission,
  error, Yakında) and the gallery (0006 #5, 0009 #6, 0010 #7, 0007 #12 and #13; existing
  StatePanels and Settings tests unchanged).
- [x] PB-3 — These empty states keep today's centred card with the "+" icon: Karne "Karne henüz boş"
  (drawn that way in 0008 #5), the gallery's "Durum ekranları — Boş" (0007 #14), and on İşler ve
  Gelir "Henüz iş yok" and "İş bulunamadı" (left to B-29) (screenshots).
- [x] PB-4 — Loading on every screen other than Giderler is unchanged: the Teklif Hattı and İşler ve
  Gelir lists, İş detayı, Karne and the gallery's "Tablo — Yükleniyor" keep their column headers and
  skeleton rows (0007 #1: "başlıklar hemen çizilir") (existing DataTable test unchanged + screenshot).
- [x] PB-5 — The shell is unchanged: the rail wordmark "ŞİRKET KARNESİ" keeps "KARNESİ" in `#60a5fa`
  and its weight (Q1), the sign-in page brand is unchanged, and the list search fields keep their
  labels, placeholders and the browser's own clear control (Q2) (Nav test + screenshots).
- [x] PB-6 — No text, label, accessible name, role, heading level, focus order, keyboard path,
  route or API request changes anywhere; every action in a changed card does what it did; no
  existing test assertion is weakened or removed (`scripts/check` green; diff review).

## Out of scope
- B-27 (compact money on İşler), B-28 (İş detayı loading/error), B-29 (jobs empty-state role rule
  and the jobs "+" / "?" icons) — not included by the owner.
- Disabled primary and danger buttons (Q5), the kit's generic table empty row (`DataTable` empty
  state), the side-panel skeletons on Giderler, the number of skeleton rows.
- Any text change, including the 0009 "Plan yok" wording the mockup words differently.
- A new mockup, a change to the visual-language reference, new components, any behavior or API
  change, the phone layout (B-21).

## Open questions (owner decides; each with the Analyst's recommendation)
- **Q1 — Rail wordmark colour.** The 0006–0011 page mockups draw "KARNESİ" in the rail's light text
  colour (bold, "ŞİRKET" regular) — that is what B-50 compared against. But the visual-language
  reference (which `docs/design.md` says every mockup and screen follows) and the shipped 0005 mockup
  draw it blue `#60a5fa`, weight 800 — exactly what the app shows. **Recommendation: keep it as it is
  (PB-5)** and close that part of B-50 as mockup drift: the reference outranks the page mockups, and
  changing it would make the app disagree with the reference and the sign-in page. If you prefer the
  light wordmark, PB-5's first clause becomes a changed criterion ("rail wordmark: 'ŞİRKET' regular,
  'KARNESİ' bold, both in the rail text colour `#e2e8f0`; sign-in page unchanged"), and the
  reference should get a new version in a later spec so the two agree.
- **Q2 — Search clear button.** The "×" is the browser's own clear control of a search field; the
  mockups use the same kind of field and simply do not show it in a still frame. **Recommendation:
  keep it** (no code, keyboard-usable, Esc also clears) and close that part of B-50 as decided.
  Removing it would hide a useful control to match a static drawing.
- **Q3 — Which empty cards go full width without an icon.** The mockups do not draw one rule for all:
  the list screens (0006, 0009, 0010) and İş detayı "Plan yok" draw a full-width card without an
  icon, while Karne (0008) and the kit gallery (0007) draw the centred card with "+".
  **Recommendation: follow each screen's mockup** — CB-3/CB-4 as written, PB-3 for Karne and the
  gallery — and include İşler ve Gelir's no-result card and "Plan yok" (not in B-29), while
  "Henüz iş yok" and "İş bulunamadı" wait for B-29. Alternative: limit the change to Teklif Hattı and
  Giderler only.
- **Q4 — Header row while loading.** The 0006 and 0009 list loading tabs draw the same header-less
  skeleton as 0010, but the kit tab (0007 #1) says headers are drawn at once, and those screens'
  verifications accepted it. **Recommendation: change Giderler only (CB-5, the B-52 finding)** and
  keep the kit behavior elsewhere (PB-4); a real header during loading also avoids a layout jump.
  Alternative: apply the header-less skeleton to Teklif Hattı and İşler ve Gelir too.
- **Q5 — Disabled primary buttons.** "Planı kaydet" while the plan differs is drawn grey with a
  not-allowed pointer in 0009 (Plan — Fark var kaydedilemez, #17), but the app shows it light blue
  with the busy pointer, as for every busy primary. **Recommendation: leave it out of this change**
  (you did not list it, and a busy primary rightly shows the busy pointer) and add a backlog entry for
  "disabled (not busy) primary buttons" at ship.

## Self-critique (hostile reader)
- "Content width" is checked by screenshot against the tab (the card fills the column under the
  filter bar, as the 0010 #6 frame), not by a pixel value — folded into CB-3/CB-4.
- CB-1 names the colours so the style test has fixed values; they are the 0010 mockup's values and
  the ones the Giderler dialog already uses, so nothing new is invented.
- Read-only Teklif Hattı empty has no tab of its own; its reference is stated in the table (Q3 covers
  it if the owner wants it left alone).
- Size: 5 changed + 6 preserved criteria, one capability (visual alignment of shared states);
  keeping it as one spec — a split would repeat the same review and screenshots three times.
- The local mockup sources were read; VERIFY compares with the published versions named above.

## Definition of Done
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Criterion ↔ evidence table complete for CB-* **and** PB-* (UI: before/after screenshots, agent-captured, judged at SHIP)
- [x] Spec moved to `specs/done/` (immutable there)

Owner decisions (2026-12-08 20:53 +03:00, sadullahcihan: "13/14 onaylıyorum", all as recommended; spec and its mockup references approved in one decision): Q1 the wordmark stays blue as the visual-language reference, that part of B-50 is closed as a mockup drawing slip; Q2 the search clear control stays; Q3 each screen follows its own mockup (Teklif Hattı, Giderler, İşler no-result and Plan yok change; Karne and the kit gallery keep the centred card); Q4 the header row is dropped while loading on Giderler only; Q5 the disabled primary "Planı kaydet" stays out, a backlog entry is added at ship.
