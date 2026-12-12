# Design — visual language

> Set by spec 0002 (2026-12-06). Every UI mockup and every built screen follows this reference.
> Designs are linked, never copied into the repo (ANEW-0006); the rules for mockups live in
> `workflows/project-overrides.md` ("Mockup-backed UI specs").

## Reference
- **Visual language artifact (private):** https://claude.ai/artifact/NQGQKf9eb4rfVjeWXZGCJe —
  version `1796558008-b9cf` (slug `ad4f82ac-d8b1-4804-9dc1-4ca19c349363`; earlier versions superseded in
  spec 0002's review).
- **Source:** the three mockups in `sirket-karnesi-domain-brief.pdf` §5 — Karne (p. 3), İşler ve
  Gelir and Teklif Hattı (p. 4). A change to the reference is a new artifact version, made through
  a new spec (CHANGE lane mini-spec, `workflows/change-request.md`). Specs whose mockups are already
  approved keep the reference version they name.

## Tokens (read from the brief)
| Token | Value | Use |
|---|---|---|
| rail | `#0f172a` | left navigation ground; selected item is a full-width `#2563eb` block |
| bg | `#f1f5f9` | page canvas |
| card / line | `#ffffff` / `#e2e8f0` | cards (12px radius, 1px line), table rules |
| ink / mute | `#0f172a` / `#64748b` | text / secondary text, card titles |
| blue | `#2563eb` | the single accent: selection, primary action, "actual" bars, highlight numbers |
| target | `#cbd5e1` | "target" bars in charts |
| red | `#991b1b` on `#fee2e2` | overdue (GECİKTİ), lost (KAYBEDİLDİ), errors — nothing else |
| blue-soft | `#eff6ff` | selected table row |
| green | `#065f46` on `#d1fae5` | collected (TAHSİL EDİLDİ), won (KAZANILDI), job completed (TAMAMLANDI) — nothing else |
| callout | `#f0fdf4` fill, `#bbf7d0` line, green text | a positive explanatory callout ("Kazanılınca ne olur?") |
| sky | `#075985` on `#e0f2fe` | pending (BEKLİYOR), sent (GÖNDERİLDİ), job active (AKTİF) |
| amber | `#92400e` on `#fef3c7` | in revision (REVİZYONDA) |
| slate | `#334155` on `#e2e8f0` | draft (TASLAK), abandoned (VAZGEÇİLDİ), job cancelled (İPTAL), neutral |

The job statuses and VAZGEÇİLDİ follow the approved spec 0007 mockup (the brief never drew them).

Type: Inter (fallback system-ui), served from the app (`@fontsource-variable/inter`; OFL 1.1 licence at
`/fonts/Inter-OFL.txt`) — no external font request. Title 32–40px / 800, hero figure 26–34px / 800 tabular, body 16px /
400; hero labels 12–13px / 400 and card titles and table headers 12–13px / 700, all uppercase,
letter-spaced, muted.
Money: `₺`, thousands separator, whole units by default, K / M abbreviations in summaries (`₺220K`, `₺1,10M`), "KDV hariç" stated in the page subtitle.

## Patterns
- **Shell:** dark left rail (brand "ŞİRKET KARNESİ", menu: Karne, Teklif Hattı, İşler ve Gelir, Giderler,
  Hedefler, Ayarlar), white top bar (screen name left; the user's name, role and avatar right, as one **"Hesabım" link** — accessible name "Hesabım — <ad> (<rol>)", tinted with `aria-current="page"` on Hesabım, the rail marking nothing there; spec 0017). At 760 px and
  narrower (spec 0018) there is no rail: the top bar shows a "☰" button (44×44, name "Menü",
  `aria-expanded`; "✕" while open), the screen name, the avatar (alone the Hesabım link) and Çıkış; the menu opens as a dark panel
  that pushes the page down — the six links, the current one blue, then the user's name, role and
  organization. Esc or a chosen link closes it; one `nav "Ana menü"` exists at a time (the shell decides
  with `matchMedia`, not CSS alone). Focus rings: `#1d4ed8` on the bar, `#93c5fd` on the dark panel.
- **Hesabım (spec 0017):** a read-only "Hesap bilgileri" card (key/value, the role as a pill) beside a "Şifre değiştir"
  form card (two columns, one on a phone). Password fields have a "Göster" toggle (`aria-pressed`) each; banners
  inside the card (green done, red lock and failure).
- **Sign-in layout (spec 0017):** "Şifreni belirle" (the forced change) uses the sign-in layout with an identity chip
  (avatar, name · e-mail) and a "Çıkış yap" text button. The sign-in alerts: red for wrong data and the lock, **amber**
  (`alert warn`, wait — not an error) for the rate limit. On a phone the dark side panel is hidden and the brand sits
  above the form (one column).
- **Hero figures:** four cards in a row; overdue is red. The target → actual figure is the **target band** (spec 0016): a
  full-width dark band at the top of the Karne under the Dönem chip — "<dönem> hedefi → tahsil edilen", the two amounts with an
  arrow, a progress bar filled to the percentage and capped at full (`progressbar`, "yüzde n"), "Kalan ₺… · d gün kaldı (bugün
  dahil)" or "Hedef ₺… aşıldı", the basis line and the large percentage on the right; dashed light info tag "hedef dönem içinde
  değişti"; one column on a phone. The colour never changes with the state (no green or red).
- **Tables:** uppercase, letter-spaced, small muted headers; amounts bold and tabular, **left-aligned
  in table columns** (as in the brief), status as pills, a tinted total row, the selected row tinted
  light blue with its detail in the side panel.
- **Key/value side lists** (İş bilgisi, Gider dağılımı, Geciken tahsilatlar, Bu işten hedefe akan):
  label left, amount bold and **right-aligned**.
- **Filter bar:** dropdown chips left (Durum, Dönem, Sorumlu), the primary action right (`+ Yeni Teklif`).
  An open chip shows its option list below it (✓ on the chosen value; arrow keys move, Enter selects, Esc
  closes).
- **Note cards:** a neutral white card for rules and explanations ("Hedef beslemesi", "Revizyon kuralı");
  a green-tinted callout for a positive explanation ("Kazanılınca ne olur?").
- **Bar chart:** target (grey) and actual (blue) bars in pairs per month, legend bottom-left, footnote
  bottom-right; a text description and a "Tablo olarak göster" table alternative under the chart.
- **Info tag:** a small neutral tag with a dashed border beside a value ("süresi geçti"); never a status.
- **Side panels:** detail of the selected row (revision chain, job info, "flows to target").
- **States** not drawn in the brief follow the reference artifact: empty (message + primary action),
  loading (skeleton rows), error (plain message, no technical detail), no permission (message + role).
- **Buttons:** primary (blue `--blue`, white text; a primary or danger button disabled **because a request is
  in flight** is marked `aria-busy="true"` and shows `#93c5fd` with a progress cursor; disabled **with nothing in
  progress** it is grey — fill `#e2e8f0`, text `#475569` (6.15:1), `not-allowed` cursor, no hover change; every
  busy button sets the marker, `busyMarker.test.ts` scans for it; a button that is disabled only while its page
  loads stays grey), ghost (white fill, `--ink` text, border `#8492a6`, hover `#f8fafc`), danger (`--red`). A disabled
  ghost is grey for every page and dialog: fill `#f1f5f9`, text `#475569` (6.9:1), border `#cbd5e1`,
  `not-allowed` cursor, no hover change — one rule in `kit.css`, shown in the gallery under "Düğmeler".
- **Dialog on a phone (spec 0019):** a dialog may take `className="dlg-top"`: at 640 px and below it becomes a full-width card from the top edge (no overlay padding, square top corners); the password reset dialog uses it. Elsewhere dialogs stay centred.
- **Empty and no-result cards:** follow each screen's mockup. The list screens (Teklif Hattı, İşler ve
  Gelir no-result, Giderler) and İş detayı "Plan yok" use the wide card (`wide`, no icon, full content
  width, the action primary — "Filtreleri temizle" ghost). İşler "Henüz iş yok" is wide without an icon with
  the ghost "Teklif Hattı'na git" (spec 0018); İş detayı "İş bulunamadı" is a centred card with a slate "?"
  icon and the ghost "İşler ve Gelir'e dön", under an "İş" heading like the error card. Karne empty and the
  gallery "Boş" keep the centred card with the "+" icon; error, no-permission and coming-soon cards stay
  centred with their icon.
- **Accessibility:** WCAG AA text contrast, 44px targets, visible focus ring, a label on every control.
- **Responsive:** only the Karne screen must read well on a phone (brief §7); entry screens are desktop and
  keep their layout under the phone header (spec 0018).
- **UI kit:** the patterns above exist once in `frontend/src/ui/` (spec 0007); the development-only
  gallery `/_ui` shows every component in every state with sample data.
