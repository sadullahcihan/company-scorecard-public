# Spec 0011 — Ayarlar: organization profile, user list, expense-category link

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0011-plan.md`
- Self-critique: done

## Intent
Today the Owner opens Ayarlar and finds "Ayarlar yakında": the organization's name cannot be
corrected, nobody can see who has access, and it is unclear where expense categories live. With this
spec the Kurum Sahibi (Owner) opens Ayarlar and (1) reads and corrects the organization's profile —
its name and the month its fiscal year starts — with the time zone and currency shown as fixed facts,
(2) sees the list of the organization's users with their roles, and (3) finds a pointer to where the
expense categories are managed (Giderler, spec 0010). Success: the Owner fixes the company name once,
sees it everywhere without reloading, and every change is in the audit log. Not done: adding users,
changing roles, deactivating users, passwords, a different time zone or currency, using the fiscal
year in any figure.

Scope decision (Analyst's recommendation, owner decides at the gate — Q1): the capability "manage the
organization profile and see who has access" is this spec. Everything that creates or changes a user
account (add, role change, deactivate, initial password) is a second spec, 0012, because it enters the
Authentication sensitive area and must first fix password hashing (B-9) and make a role change or a
deactivation take effect on the very next request (today the role travels in a 15-minute token).

## Requirements
1. **Ayarlar for the Owner.** The Owner sees three parts on Ayarlar: Kurum bilgileri (a form), Kullanıcılar
   (a read-only list) and Gider kategorileri (a link card). The "Yakında" screen of spec 0005 is replaced.
2. **Organization name.** The Owner can change the name. It is required, whitespace around it is
   trimmed, inner spaces are kept, at most 100 characters. A refused value names the problem next to
   the field and saves nothing. After a save the new name shows at once in the menu footer and
   wherever the shell shows the organization, without reloading the page.
3. **Fiscal-year start.** The Owner chooses the month the fiscal year starts (Ocak … Aralık). Every
   organization starts on Ocak (existing organizations included). The value is only stored in this
   spec: the Karne's "Bu yıl" and every other figure stay calendar-year based; the form says that
   Karne and Hedefler will use it with the Hedefler release (Q2).
4. **Time zone and currency are facts, not settings.** The form shows the time zone (Europe/Istanbul,
   UTC+03:00) and the currency (Türk lirası, TRY) as read-only values with a "değiştirilemez" tag; no save
   can change them.
5. **Saving.** Kaydet and Vazgeç are enabled only while the form differs from the saved values;
   Vazgeç restores the saved values; while a save runs the fields and buttons are disabled and a double
   click sends one request; a failed save keeps what the user typed and the form's Kaydet enabled; a
   successful save shows a confirmation. There is no confirmation dialog and no "unsaved changes"
   prompt when leaving: both fields are reversible and every change is logged (Q5).
6. **Concurrent changes.** If another Owner saved the organization profile after this form was loaded,
   the save is refused as a conflict: nothing is written, the form says the profile changed in the
   meantime, keeps what the user typed, and offers "Güncel değerleri yükle", which replaces the form
   with the current saved values.
7. **Audit.** Every change to the name or the fiscal-year start is recorded in the append-only event
   log in the same transaction as the change: what changed, the old and new value, who, when. A save
   that changes nothing writes no entry; a refused or failed save writes none.
8. **Kullanıcılar list.** Read-only: name, e-mail and role of every user of the organization, ordered by
   role (Kurum Sahibi, Satış, Finans, Görüntüleyici) then name (Turkish collation), the caller's own
   row tagged "siz", a count line, and a "Yakında" note that adding users and changing roles come
   later (0012). No password data or any secret is ever sent to the browser. If only this list fails
   to load, the rest of the page works and the list shows its own error with "Yeniden dene".
9. **Gider kategorileri.** A card says that categories are managed in Giderler and links there. Ayarlar
   has no category editor, so nothing is duplicated (spec 0010 owns it).
10. **Access.** Only the Owner uses Ayarlar. Sales, Finance and Viewer see Ayarlar — Yetki yok (the
    state spec 0005 defined: message, their role, "Karne'ye dön"); there is no read-only view, because the
    list holds users' e-mail addresses (personal data) and the profile has nothing a non-Owner needs
    (Q3). The menu item stays visible to everyone. A caller without a session is refused.
11. **Tenancy.** Only the caller's own organization is read or changed; the organization is never taken
    from the request. The user list holds only that organization's users.
12. **States.** Loading, load error (page level), user-list error (section level), validation error,
    saving, saved, conflict, save error and no permission each have a presentation as the mockup tabs
    show. A phone shows the page in one column.

## User experience
- **Flow:** sign in as Owner → Ayarlar in the menu → the form shows the saved profile → edit the name
  and/or pick the fiscal-year month (a listbox) → Kaydet → confirmation; the menu footer shows the new
  name. Vazgeç throws the edit away. "Giderler'e git" opens Giderler, where "Kategorileri yönet" is
  (spec 0010). Other roles: Ayarlar → Yetki yok → "Karne'ye dön".
- **States (Ayarlar):** Dolu (Kurum Sahibi) · Yükleniyor · Mali yıl seçici açık · Değişiklik var ·
  Doğrulama hatası · Kaydediliyor · Kaydedildi · Başkası değiştirdi (409) · Kaydedilemedi · Kullanıcılar
  yüklenemedi · Yükleme hatası · Yetki yok (Finans; Satış and Görüntüleyici the same) · Telefon (Dolu).
  There is no "empty" state: the caller is always a user of the organization.
- **Design reference:** https://claude.ai/artifact/GsvHEvJ5JQL2MygVZRsahC — version 1796660229-cb28 (visual language 1796558008-b9cf; source outside the repo) — the
  coordinator adds the published artifact URL, its version id and the visual-language version
  (1796558008-b9cf) before the approval gate. Tabs (index): 0 Dolu (Kurum Sahibi) · 1 Yükleniyor ·
  2 Mali yıl seçici açık · 3 Değişiklik var · 4 Doğrulama hatası · 5 Kaydediliyor · 6 Kaydedildi ·
  7 Başkası değiştirdi (409) · 8 Kaydedilemedi · 9 Kullanıcılar yüklenemedi · 10 Yükleme hatası ·
  11 Yetki yok (Finans) · 12 Telefon (Dolu). New patterns to call out at the gate: the form card with
  a footer bar (status text, Vazgeç, Kaydet), read-only fields with a dashed "değiştirilemez" tag, an
  in-card "Yakında" note, the amber conflict banner and the green saved banner (kit `Callout` /
  `Alert` variants — the plan decides whether the kit grows).
- **Accessibility:** every field has a visible label; an invalid field is `aria-invalid` and tied to its
  message, and focus moves to the first invalid field on a refused save; the fiscal-year listbox is
  reached and operated by keyboard (arrows, Enter, Esc); the saved / conflict / error messages are
  announced (`role=status` / `alert`); loading is announced; the user table has a caption and column
  headers; read-only fields are focusable and read out as read-only; 44px targets, visible focus,
  WCAG AA contrast; the phone layout is one column with the e-mail column hidden.

## Constraints & out of scope
- Sensitive area: Tenant isolation · Authorization · Audit history (`docs/domain.md`) — every fix round
  re-reviewed; each of the three proven red by one deliberate break; ship stops for the owner.
  Authentication is not entered by this spec: no password, session, token or account is created or
  changed (that is 0012).
- Builds on specs 0005 (shell, `/api/me`, Yetki yok), 0007 (kit) and 0008 (Karne unchanged). The link
  card points to the Giderler screen of spec 0010; the plan states the build order (Q8).
- Schema: the fiscal-year start is one new organization column (default Ocak) and the profile needs a
  version for conflict detection — a migration; the plan sequences it against the migrations of specs
  0009 and 0010 (shared file, `workflows/project-overrides.md`).
- The existing Settings tests of spec 0005 that assert the "Ayarlar yakında" screen are replaced
  because the behavior they pinned is superseded by this spec (Q9); the "Yetki yok" tests stay.
- Out of scope: adding, editing, deactivating or reactivating users, role changes, passwords (all 0012,
  with B-9 first); e-mail invitations, SMTP, SSO; other time zones or currencies, multi-currency;
  using the fiscal year in the Karne or targets; a history view of settings changes (the log is written,
  not displayed); expense-category editing (0010); billing; organization logo; a read-only Ayarlar for
  non-Owners; remembering form drafts.
- Split: proposed 0011 Ayarlar (organization profile, user list, categories link) and 0012 Kullanıcılar
  (add user, role change, deactivate/reactivate, with the B-9 hashing fix and next-request effect of role
  and status changes), in that order; split accepted by the owner (2026-12-07): 0011 now, 0012 Kullanıcılar later. The criteria
  below (12) are slightly above the guideline because tenant, authorization and audit each need a
  deliberate-break criterion.
- Size: one user capability (maintain the organization profile and see who has access).
- Self-critique decisions (2026-12-07, owner, all as recommended): split 0011 + 0012 (user management with
  B-9 first); fiscal-year start stored only, Karne stays calendar-year until Hedefler; Sales, Finance and
  Viewer see "Yetki yok"; read-only user list kept; no confirmation dialog or leave-page prompt; name
  required, trimmed, at most 100 characters; events log old/new name and month, never e-mail; BUILD after
  0010 ships; only the 0005 "Ayarlar yakında" test is replaced; the plan orders the migration after 0009
  and 0010; one phone tab. The user table keeps every role pill inside the card (mockup version
  1796660229-cb28: fixed role column, e-mail truncated with an ellipsis).

## Acceptance criteria
- [x] AC-1 — An Owner opening Ayarlar sees the saved name, the fiscal-year month (Ocak on a fresh or existing organization), the time zone "Europe/Istanbul (UTC+03:00)" and the currency "Türk lirası (TRY)" as read-only fields tagged "değiştirilemez", the Kullanıcılar card and the Gider kategorileri card; Kaydet and Vazgeç are disabled; the "Ayarlar yakında" screen no longer exists (Ayarlar — Dolu (Kurum Sahibi)).
- [x] AC-2 — The name is trimmed and saved; 100 characters is accepted, 101 is refused, empty and whitespace-only are refused with "Kurum adı boş olamaz." / a length message beside the field and nothing is saved, the same rules hold on the server (400 ProblemDetails with the field named); an inner double space is kept; after a save the menu footer and `/api/me` show the new name without a reload (Ayarlar — Doğrulama hatası, Kaydedildi).
- [x] AC-3 — The fiscal-year start accepts months 1–12 only (0, 13 and a non-number get a 400 ProblemDetails) and is stored; after changing it the Karne's "Bu yıl" heading, date range and every figure are unchanged (calendar year), and the time zone and currency stay Europe/Istanbul and TRY whatever the request carries (Ayarlar — Mali yıl seçici açık (arrow keys, Enter, Esc), Kaydedildi).
- [x] AC-4 — Kaydet and Vazgeç are enabled exactly while the form differs from the saved values; Vazgeç restores the saved values; during a save the controls are disabled and a double click sends one request; a failed save (network or 500) shows a plain message without technical detail, keeps the typed values and leaves Kaydet enabled; a successful save shows the confirmation and disables Kaydet again (Ayarlar — Değişiklik var, Kaydediliyor, Kaydedildi, Kaydedilemedi).
- [x] AC-5 — Concurrency: two saves from the same loaded version — the first succeeds, the second gets 409 ProblemDetails, writes nothing and no event, and the form shows the conflict message, keeps the typed values and "Güncel değerleri yükle" replaces them with the saved ones; a save after reloading succeeds (Ayarlar — Başkası değiştirdi (409)).
- [x] AC-6 — Audit: a save that changes the name writes one append-only event (entity Organization, the organization's id, event name, old → new value, actor, time) and one that changes the fiscal-year month writes one more; a save changing both writes two; a save that changes nothing writes none and does not change the version; a refused (400), conflicting (409) or failed save writes none; the event and the change commit or roll back together; the event log refuses update and delete (Audit history — proven red by one deliberate break: the event write removed from the handler makes the audit test fail).
- [x] AC-7 — Tenant isolation: with two organizations, an Owner of A saving or reading changes and shows only A's profile and A's users, whatever an organization id in the body, query or header says; B's profile, users and version are untouched; an Owner of B sees only B's (Tenant isolation — proven red by one deliberate break: the tenant restriction on the user query removed makes the isolation test fail).
- [x] AC-8 — Authorization: Owner gets 200 on reading and saving the profile and reading the user list; Sales, Finance and Viewer get 403 on each of the three; a request without a session gets 401; each non-Owner role opening Ayarlar sees "Bu sayfayı görüntüleme yetkin yok" with their role pill and "Karne'ye dön" (which opens the Karne), and an API 403 shows the same; the menu item stays visible to every role (Authorization — proven red by one deliberate break: Finance added to the allowed roles makes the matching test fail) (Ayarlar — Yetki yok (Finans)).
- [x] AC-9 — The user list shows name, e-mail and role of every user of the organization, ordered Kurum Sahibi, Satış, Finans, Görüntüleyici then by name with Turkish collation ("Çelik" after "Aydın", "Işık" before "İpek"), the caller's row tagged "siz", a count line ("6 kullanıcı · 2 kurum sahibi"), the "Yakında" note, and no write control; the response carries no password hash, salt or other secret field (a contract test lists the fields); no e-mail address is written to a log by the request (Ayarlar — Dolu (Kurum Sahibi)).
- [x] AC-10 — The Gider kategorileri card links to the Giderler screen and Ayarlar offers no category create, rename or delete control (Ayarlar — Dolu (Kurum Sahibi)).
- [x] AC-11 — Loading and errors: while loading, the shell, heading and category card are drawn and the form and list are skeletons, announced "Ayarlar yükleniyor"; a profile load failure shows the page-level "Ayarlar şu an yüklenemedi" with "Yeniden dene" and no technical detail; a user-list failure alone shows "Kullanıcılar yüklenemedi" inside its card with its own "Yeniden dene" while the form stays usable (Ayarlar — Yükleniyor, Yükleme hatası, Kullanıcılar yüklenemedi).
- [x] AC-12 — UI states match the approved mockup tabs by the VERIFY checklist (`workflows/project-overrides.md`): all thirteen tabs including Telefon (one column, e-mail column hidden); keyboard path, labels, `aria-invalid` with the message tied to the field, focus to the first invalid field, announced status/alert messages and WCAG AA contrast hold in each (Ayarlar — all tabs).

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Self-critique (owner decisions 2026-12-07: Q1–Q11 all as recommended)
- **Q1 — Scope and split.** Recommend 0011 = this spec; 0012 Kullanıcılar = add user, role change, deactivate/reactivate, with B-9 (PBKDF2/Argon2id, constant-time compare, rehash-on-login) done first inside 0012, and with role/status changes enforced on the next request (a deactivated user's sessions end; responsible links on quotes and jobs stay). Rationale: adding accounts on top of the current single-pass HMAC hashing multiplies the weak hashes before pilot; user management is a second capability and the Authentication area. Alternative: fold a role-change/deactivate subset into 0011 (no passwords) — rejected because it still needs the per-request status check and the last-Owner rule, which makes 0011 about 20 criteria.
- **Q2 — Fiscal-year start.** Recommend: stored now, shown with the note, Karne "Bu yıl" stays calendar until Hedefler (0008 already decided this). Using it now would change money-sensitive Karne periods outside this spec's sensitive areas. The cost is a setting that does nothing yet; the hint line states it.
- **Q3 — Non-Owners.** Recommend Yetki yok for all three (as 0005): no read-only view, because the list is personal data and the profile is already visible as the menu-footer name. Alternative: Finance/Viewer read-only profile — more surface, no stated need.
- **Q4 — Read-only user list in 0011.** Recommend keeping it: it answers "who has access" at zero hashing risk and gives 0012 its screen. Alternative: drop it and ship the profile only (smaller, less value).
- **Q5 — No confirmation dialog, no leave-page prompt.** Recommend none: name and month are reversible and logged. Confirmation dialogs belong to 0012 (deactivate, role change).
- **Q6 — Name rules.** Recommend: required, trimmed, ≤ 100, not unique across organizations (two companies may share a name; the organization is identified by id).
- **Q7 — Old/new values in the event detail.** Recommend writing the old and new name (a company name is not personal data) and the month number; never e-mail addresses (docs/security.md).
- **Q8 — Build order and the Giderler link.** Recommend building 0011 after 0010 ships (the link target and "Kategorileri yönet" exist); if 0011 is built earlier, the card still links to the Giderler route and the plan records the dependency. 0010 mockup, tab "Kategoriler — Liste", is where categories are managed.
- **Q9 — Superseded tests.** Recommend the owner's approval of this spec also approves replacing only the 0005 test that asserts "Ayarlar yakında" (not weakening: the behavior is replaced); the "Yetki yok" and nav tests stay unchanged.
- **Q10 — Migrations in parallel.** Recommend the plan owns the migration file for this spec's column and orders it after whichever of 0009/0010 merges first, to avoid a model-snapshot conflict.
- **Q11 — Phone tab.** Recommend keeping one phone tab although only the Karne must read on a phone (docs/design.md); it costs one tab and one criterion line.

Next: owner approval of the spec and the mockup (and answers to Q1–Q11), then PLAN — Developer.
