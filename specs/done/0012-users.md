# Spec 0012 — Kullanıcılar: add user, role change, deactivate and reactivate

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0012-plan.md`
- Self-critique: done

## Intent
Today the Owner sees who has access on Ayarlar (spec 0011) but cannot change it: a new colleague
cannot be given an account, a salesperson who moves to finance keeps the Sales role, and someone who
leaves keeps signing in. With this spec the Kurum Sahibi (Owner) adds a user with a name, an e-mail,
a role and an initial password; changes a user's role; deactivates a user and reactivates them later.
A change to a user's role or status takes effect on that user's very next request — a deactivated
user is out at once and cannot sign in again — while the organization always keeps at least one
active Owner and every change is in the audit log. Success: the Owner manages the team from Ayarlar
alone, without a developer touching the database. Not done: password reset or change, e-mail
invitations, MFA, login rate limiting, editing a user's name or e-mail, deleting a user.

This is the second half of the split decided in spec 0011 (Q1, owner, 2026-12-07): 0012 = add user,
role change, deactivate/reactivate; role and status changes enforced on the next request; a
deactivated user's sessions end; responsible links on quotes and jobs stay; the last-Owner rule; the
B-9 hashing fix first. The hashing fix is spec 0013 (Approved, in flight on its own branch); this
spec creates accounts only with 0013's password hashing.

## Requirements
1. **Kullanıcılar card with actions.** On Ayarlar the Owner sees the Kullanıcılar card of spec 0011
   with a "+ Kullanıcı ekle" action, every user of the organization — active and deactivated — and an
   actions menu on every row (the caller's own row included). The "Kullanıcı ekleme ve rol değiştirme
   YAKINDA" note is removed. Active users come first, ordered by role (Kurum Sahibi, Satış, Finans,
   Görüntüleyici) then by name (Turkish collation); deactivated users follow, ordered by name, drawn
   muted with a "PASİF" pill. Each row shows the name (with "siz" on the caller's row), the e-mail
   below it and the role. A count line reads "<n> kullanıcı · <k> etkin kurum sahibi · <p> pasif"
   (the "pasif" part only when p > 0; deactivated Owners are not counted as "etkin kurum sahibi"). The rest of Ayarlar (organization profile, categories card,
   loading and errors) is unchanged from spec 0011.
2. **Add a user.** The Owner gives a name, an e-mail, a role (one of the four; none preselected) and an
   initial password. The new user belongs to the caller's organization, is active, and can sign in at
   once with that e-mail and password, getting exactly the chosen role's rights. The initial password is
   stored only with the password hashing of spec 0013 and is never shown again, sent back or logged.
3. **Field rules.** Name: required, trimmed, inner spaces kept, at most 100 characters. E-mail: required,
   trimmed, a valid address shape (one "@", a non-empty local part, a domain with a dot, no spaces), at
   most 320 characters, stored with its letters exactly as typed (sign-in stays exact and case-sensitive,
   spec 0005). Role: required. Initial password: at least 10 and at most 128 characters, not trimmed (the
   minimum length of `docs/security.md`). A refused value names the problem beside its field and saves
   nothing; the same rules hold on the server.
4. **E-mail is unique across all organizations.** An e-mail that matches any existing account —
   in this or another organization, active or deactivated, also when only the letter case differs — is
   refused with "Bu e-posta adresi zaten kullanılıyor."; the message never says which organization holds
   it. "Only the letter case differs" means equal after culture-invariant lower-casing of the trimmed
   address (so "MERT@x.com" equals "mert@x.com"; Turkish dotted/dotless i are not folded). The rule
   governs new additions only: existing accounts are not changed or merged. Of two simultaneous
   additions with the same e-mail (or case variants of it), one succeeds and the other gets the same
   refusal (never a server error).
5. **Change a role.** The Owner picks a new role for a user from the four; the current one is marked and
   saving is possible only when a different role is chosen. The change applies to the user's next
   request (requirement 8). Only an active user's role can be changed: the menu of a deactivated user
   offers only "Yeniden etkinleştir", and a role change sent for a deactivated user is refused and
   changes nothing.
6. **Deactivate and reactivate.** After a confirmation, the Owner deactivates an active user: the user
   cannot sign in and their current session ends on its next request (requirement 8). The account, its
   role and its password are kept; it is never deleted. Quotes and jobs the user is responsible for keep
   that responsible user and show the name; a deactivated user is no longer offered as the responsible
   user when a quote is created or its responsible user is changed, but stays in the Teklif Hattı
   "Sorumlu" filter so their existing quotes can still be found. Reassigning their quotes or jobs is a
   later spec. After a confirmation, the Owner reactivates a deactivated user, who comes back with the
   same role and signs in with the same password as before (no new password is set).
7. **At least one active Owner.** A change that would leave the organization with no active Owner —
   changing the role of the only active Owner or deactivating them — is refused with "Kurumda en az bir
   etkin kurum sahibi kalmalı." and changes nothing. An Owner may change their own role or deactivate
   themselves only while another active Owner remains; the dialog warns that their session will end,
   and after the successful change the app ends the session at once and shows sign-in with "Oturumun
   sona erdi". The rule holds under concurrency: of two simultaneous changes that would each leave one
   active Owner, at most one succeeds.
8. **Next-request effect.** From the moment a user's role is changed or the user is deactivated, every
   request carrying a session issued before that change is refused as "session ended" (the user returns
   to sign-in with "Oturumun sona erdi", spec 0005); after signing in again the user has the new role.
   "Next request" means every request checked after the change is committed, on every authenticated
   endpoint, reads included. A session issued before a deactivation stays refused after a later
   reactivation: the user signs in again. A deactivated user's sign-in fails with the same generic
   message and response as a wrong password, after the same password-verification work, so neither the
   body nor the timing tells a deactivated account from a wrong password. Sessions of users who were
   not changed are unaffected.
9. **Concurrent changes.** A role change, deactivation or reactivation based on a user's state that
   another Owner changed after the list was loaded is refused as a conflict: nothing is written, the
   dialog says the user changed in the meantime and offers "Listeyi yenile", which closes it and reloads
   the list. The staleness check comes first: a stale request gets the conflict even when it would also
   be a no-op or break another rule.
10. **Saving behaviour.** In every dialog (add, role change, deactivate, reactivate): while saving, fields
    and buttons are disabled and a double click sends one request; a failed save (network or server
    error) shows a plain message without technical detail, keeps what was typed and keeps the dialog open;
    Vazgeç and Esc close without saving. A successful save closes the dialog, updates the list in place
    and shows a confirmation in the green banner of the "Eklendi" tab: "<ad> eklendi." / "<ad> artık
    <rol>." / "<ad> pasife alındı." / "<ad> yeniden etkinleştirildi.", each followed by "Değişiklik olay
    kaydına yazıldı."
11. **Audit.** Every successful change is written to the append-only event log in the same transaction
    as the change, with the affected user, the actor and the time: user added (name and role), role
    changed (old and new role), user deactivated, user reactivated. No e-mail address, password or
    credential data is written to an event; the user's id links the event to the account. A change to
    one's own account is logged the same way, with the user as both actor and subject. A refused, conflicting or failed request writes no event.
12. **Access.** Only the Owner may add users, change roles, deactivate or reactivate. Sales, Finance and
    Viewer are refused and keep seeing Ayarlar — Yetki yok (spec 0011); a caller without a session is
    refused. An Owner whose own role was changed or who was deactivated is refused by requirement 8 before
    any of these actions runs.
13. **Tenancy.** Only users of the caller's organization are listed or changed; the organization is taken
    from the session, never from the request; a new user always joins the caller's organization; a user of
    another organization is "not found".
14. **States.** Users list, loading, actions menu open, add dialog (empty, validation error, e-mail taken,
    saving), added, role change, deactivate confirmation, reactivate confirmation, last-Owner refusal,
    conflict, save error, user-list error, no permission, session ended and phone each have the
    presentation the mockup tabs show.

## User experience
- **Flow:** sign in as Owner → Ayarlar → Kullanıcılar card. *Add:* "+ Kullanıcı ekle" → dialog (Ad soyad,
  E-posta, Rol, Başlangıç şifresi with "Göster") → "Kullanıcıyı ekle" → the dialog closes, the new row is
  highlighted "yeni", a confirmation shows; the Owner passes the password to the person out of band.
  *Role:* row "⋯" → "Rolü değiştir" → pick a role → "Rolü değiştir" → the row's pill changes.
  *Deactivate:* row "⋯" → "Pasife al" → confirmation → "Pasife al" → the row turns muted with "PASİF".
  *Reactivate:* row "⋯" on a deactivated user → "Yeniden etkinleştir" → confirmation. The affected user's
  next click lands on sign-in with "Oturumun sona erdi". Other roles: Ayarlar → Yetki yok → "Karne'ye dön".
- **States:** Liste (Kurum Sahibi) · Yükleniyor · İşlem menüsü açık · Kullanıcı ekle — Boş · Doğrulama hatası ·
  E-posta kullanımda · Ekleniyor · Eklendi · Rolü değiştir · Pasife al — Onay · Yeniden etkinleştir — Onay ·
  Son kurum sahibi (reddedildi) · Başkası değiştirdi (409) · Kaydedilemedi · Kullanıcılar yüklenemedi ·
  Yetki yok (Finans; Satış and Görüntüleyici the same) · Oturum sona erdi (pasife alınan / rolü değişen) ·
  Telefon (Liste). There is no "empty" state: the caller is always an active user of the organization.
- **Design reference:** https://claude.ai/artifact/T2ESTPdF6F5y33gQnQ6oNp — version `1796776383-51ac` (visual language
  1796558008-b9cf; source outside the repo: `company-scorecard.design/0012-users.html`). Tabs (index): 0 Liste (Kurum Sahibi) ·
  1 Yükleniyor · 2 İşlem menüsü açık · 3 Kullanıcı ekle — Boş · 4 Doğrulama hatası · 5 E-posta kullanımda ·
  6 Ekleniyor · 7 Eklendi · 8 Rolü değiştir · 9 Pasife al — Onay · 10 Yeniden etkinleştir — Onay ·
  11 Son kurum sahibi (reddedildi) · 12 Başkası değiştirdi (409) · 13 Kaydedilemedi ·
  14 Kullanıcılar yüklenemedi · 15 Yetki yok (Finans) · 16 Oturum sona erdi · 17 Telefon (Liste).
  New patterns to call out at the gate: the row actions button "⋯" with its menu (`role=menu`), the
  role choice as four cards with a one-line description each (radio group, 2 × 2), the password field
  with a "Göster" toggle, the muted deactivated row with a slate "PASİF" pill, the e-mail drawn under
  the name instead of in its own column (keeps the card in the 0011 right column), and the "yeni" tag on
  a just-added row. Dialogs reuse the 0010 dialog pattern; banners reuse the 0011 green/amber/red alerts.
- **Accessibility:** every field has a visible label; the role choice is a `fieldset` with a legend and
  radio inputs; an invalid field (or the role group) is `aria-invalid` and tied to its message, and focus
  moves to the first invalid field on a refused save; dialogs are modal (`role=dialog`, `aria-modal`,
  labelled by their title), trap Tab, close on Esc and return focus to the control that opened them (after
  an addition: the new row's "⋯"); the "⋯" button is named "<ad> için işlemler", announces its menu
  (`aria-haspopup`, `aria-expanded`), the menu is operated with arrow keys, Enter and Esc; confirmation,
  conflict, refusal and error messages are announced (`role=status` / `alert`); the password field uses
  `autocomplete="new-password"` and "Göster" is a toggle button (`aria-pressed`); the table has a caption
  and column headers; 44px targets, visible focus, WCAG AA contrast (the muted row text stays ≥ 4.5:1);
  the phone layout is one column.

## Constraints & out of scope
- Sensitive area: Authentication (added by spec 0013) · Authorization · Tenant isolation · Audit history
  (`docs/domain.md`) — no one-pass review; every fix round re-reviewed; deliberate-break evidence for
  requirements 7, 8, 11, 12 and 13; ship stops for the owner.
- **Depends on spec 0013** (password hashing, Approved, not merged): 0012's PLAN may be written against
  0013's branch, but **BUILD starts only after 0013 is on main**, so no account is ever created with the
  legacy hash. Builds on 0005 (sign-in, session, Yetki yok), 0006/0009 (responsible user on quotes and
  jobs), 0007 (kit) and 0011 (Ayarlar, Kullanıcılar card). Spec 0014 (UI polish, in flight) may touch
  shared styles: if 0014 lands first, 0012 merges after it; the plan states the merge order.
- **Supersedes in part spec 0011:** requirement 8 and AC-9's "Yakında" note, "no write control" and the
  count-line wording ("2 kurum sahibi" becomes "2 etkin kurum sahibi", plus "· n pasif"), and AC-12's
  phone rule "e-mail column hidden" (the e-mail now sits under the name and stays on the phone,
  truncated). The 0011 tests that pin exactly those points are replaced because the behavior is replaced,
  not weakened; every other 0011 test (Owner-only list, ordering, Turkish collation, no secret in the response,
  tenant isolation, list error) stays and is extended with the new fields.
- Schema: users gain an active/deactivated status and a version for conflict detection, and the sessions
  must be checkable against the user's current role and status on every request — the plan owns how
  (no technical solution in this spec); the migration is sequenced against 0013 and any other open
  migration (shared file, `workflows/project-overrides.md`).
- Volume: v1 organizations have at most about 10–100 users (`docs/architecture.md`); no paging, search or
  user limit in this spec.
- Initial password: the Owner types it and passes it on out of band; the system generates none and does
  not force a change at first sign-in. Accepted risk: the Owner knows the user's password until a
  password-change screen exists (B-70).
- Backlog entries created by the decisions, added to `specs/backlog.md` at ship: **B-70** password change
  by the user and forced change at first sign-in, before pilot go-live; **B-71** editing a user's name or
  e-mail; **B-72** reassigning a deactivated user's open quotes and jobs.
- Out of scope: password reset by the Owner or by e-mail, password change by the user, forced change at
  first sign-in (B-70); e-mail invitations, SMTP, SSO, Google/Microsoft sign-in;
  MFA; login rate limiting and lockout (B-55); editing a user's name or e-mail (B-71); deleting a user
  (never: deactivation is the removal; the audit log and responsible links refer to the user);
  reassigning a deactivated user's quotes or jobs to someone else (B-72); a history screen for user changes
  (the log is written, not displayed — B-39); custom roles or per-user permissions; refresh tokens and
  "sign out everywhere" (no refresh token exists; requirement 8 is the session end).
- Size: one capability — "manage who has access and with which role" — with three actions (add, role,
  status) decided as one spec by the owner in 0011 Q1. The criteria (16) are above the ~8–10 guideline
  because four sensitive areas each need a deliberate-break criterion. Split: considered (add user /
  role and status); kept as one — owner, 2026-12-09 (Q12), because the three actions share the last-Owner
  rule, the next-request effect, audit and conflict handling.

## Acceptance criteria
- [x] AC-1 — An Owner opening Ayarlar sees the Kullanıcılar card with "+ Kullanıcı ekle", every user of the organization (active first by role Kurum Sahibi, Satış, Finans, Görüntüleyici then name in Turkish collation; deactivated after them by name, muted with "PASİF"), the e-mail under each name, "siz" on the caller's row, an actions button on every row, the count line ("7 kullanıcı · 2 etkin kurum sahibi · 1 pasif"), and no "Yakında" note; the list response carries each user's status and no password, hash, salt or other secret field (contract test lists the fields) (Kullanıcılar — Liste (Kurum Sahibi)).
- [x] AC-2 — Adding a user with a valid name, e-mail, role and password creates one active user in the caller's organization; the dialog closes, the row appears in its sorted place tagged "yeni", the count line updates, the confirmation names the user and focus goes to the new row's actions button; the new user signs in at once with that e-mail and password and gets the chosen role (e.g. a new Viewer's write gets 403, a new Sales user can create a quote); the stored credential is in spec 0013's current format (marker, PBKDF2-HMAC-SHA512, 220,000 iterations) and no legacy-format credential is written (Kullanıcı ekle — Boş, Ekleniyor, Eklendi).
- [x] AC-3 — Field rules, client and server alike (server: 400 ProblemDetails naming the field, nothing saved): name empty or whitespace-only → "Ad soyad boş olamaz.", 100 characters accepted and 101 refused, surrounding spaces trimmed and an inner double space kept; e-mail empty, without "@", without a dotted domain or with a space refused ("Geçerli bir e-posta adresi yaz."), 320 characters accepted and 321 refused, stored with its letter case as typed; no role → "Bir rol seç."; an unknown role value refused; password of 9 characters refused ("Şifre en az 10 karakter olmalı."), 10 and 128 accepted, 129 refused, leading/trailing spaces kept as part of the password; focus moves to the first invalid field (Kullanıcı ekle — Doğrulama hatası).
- [x] AC-4 — An e-mail already used by any account — same organization, another organization, a deactivated account, or the same address in different letter case after culture-invariant lower-casing ("Mert@boreas.example" next to "mert@boreas.example") — is refused with "Bu e-posta adresi zaten kullanılıyor." beside the field, the same text and status whichever organization holds it, nothing saved and no event written; two parallel additions with the same new e-mail produce exactly one user and one refusal, never a 500 (Kullanıcı ekle — E-posta kullanımda).
- [x] AC-5 — Role change: the dialog lists the four roles with the current one marked "şu anki" and "Rolü değiştir" disabled until another is chosen; saving changes the role, updates the row's pill and shows "<ad> artık <rol>."; a role change sent for a deactivated user is refused (400) and changes nothing; afterwards the user's previously issued token gets 401 on its next request and, after signing in again, the user has the new role's rights (Sales → Viewer: a quote write gets 403; Viewer → Finance: an expense write succeeds); a request setting the role the user already has changes nothing and writes no event (Rol ve durum — Rolü değiştir).
- [x] AC-6 — Deactivate and reactivate: "Pasife al" asks for confirmation (Vazgeç changes nothing); after confirming, the row is muted with "PASİF", the user's previously issued token gets 401 on every authenticated endpoint (including `me`), and signing in with the right password returns the same 401 ProblemDetails body as a wrong password with no token, after exactly one password verification (a unit test, as 0013 CB-5); their quotes and jobs keep them as responsible and still show their name; they are not offered as responsible user when creating a quote or changing its responsible user, and still appear in the Teklif Hattı "Sorumlu" filter; "Yeniden etkinleştir" (after confirmation) restores the active status with the same role, and the same password signs in again, while a token issued before the deactivation stays refused (401); deactivating an already deactivated user or reactivating an active one changes nothing and writes no event (Rol ve durum — Pasife al — Onay, Yeniden etkinleştir — Onay).
- [x] AC-7 — Last active Owner: with exactly one active Owner, changing that Owner's role (by themselves) or deactivating them is refused with "Kurumda en az bir etkin kurum sahibi kalmalı." (400 ProblemDetails), nothing changed and no event; with two active Owners, one may demote or deactivate themselves (the dialog warns that the session ends; after success the app shows sign-in with "Oturumun sona erdi" and the old token gets 401) or the other; two parallel requests in which each of the two active Owners demotes or deactivates themselves leave exactly one active Owner — one succeeds, the other is refused — repeated over many runs (Authorization — proven red by one deliberate break: the last-Owner check removed makes the parallel test fail) (Rol ve durum — Son kurum sahibi (reddedildi)).
- [x] AC-8 — Next-request effect: a token issued before a role change or deactivation of its user is refused with 401 on the next request, even though it has not expired; the SPA then shows sign-in with "Oturumun sona erdi"; tokens of unchanged users in the same organization keep working; a token issued after the change works with the new role (Authentication — proven red by one deliberate break: the per-request status/role check removed makes the test fail) (Hata ve yetki — Oturum sona erdi).
- [x] AC-9 — Concurrency: two changes (role change, deactivate, reactivate in any pair) to the same user from the same loaded state — the first succeeds, the second gets 409 ProblemDetails, writes nothing and no event — also when it would otherwise be a no-op or a last-Owner refusal (the staleness check comes first) — and the dialog shows "… bu arada değişti" with "Listeyi yenile", which closes the dialog and reloads the list; the same change after reloading succeeds (Rol ve durum — Başkası değiştirdi (409)).
- [x] AC-10 — Audit: adding a user writes one append-only event (entity user, the new user's id, actor, time, name and role); a role change writes one with the old and new role; a deactivation and a reactivation each write one; a change to one's own account records the user as actor and subject; no event contains an e-mail address, the password, a hash or a salt (a test searches the stored events); a refused (400), conflicting (409), unauthorized (403/401) or failed request and a no-op write none; event and change commit or roll back together; the event log still refuses update and delete (Audit history — proven red by one deliberate break: the event write removed from the role-change handler makes the audit test fail).
- [x] AC-11 — Tenant isolation: with organizations A and B, an Owner of A lists only A's users; changing the role of, deactivating or reactivating a user of B by id gets 404 and leaves B's user, version and events untouched; adding a user with an organization id of B in body, query or header creates the user in A; an Owner of B sees only B's users (Tenant isolation — proven red by one deliberate break: the tenant restriction on the user lookup for a change removed makes the isolation test fail).
- [x] AC-12 — Authorization: Owner succeeds on add, role change, deactivate and reactivate; Sales, Finance and Viewer get 403 on each of the four and nothing is written; a request without a session gets 401; non-Owners opening Ayarlar keep seeing "Bu sayfayı görüntüleme yetkin yok" with their role and "Karne'ye dön" (Authorization — proven red by one deliberate break: Finance added to the allowed roles of one of the four makes the matching test fail) (Hata ve yetki — Yetki yok (Finans)).
- [x] AC-13 — Credential safety: no API response (add, list, role change, status change, `me`), no ProblemDetails and no log line written while handling these requests contains the initial password, its hash or salt in raw, hex or Base64 form, or a full e-mail address in a log line (an integration test captures responses and logs and searches them); the password field is never prefilled when the dialog reopens.
- [x] AC-14 — Dialog behaviour: while saving, fields and buttons are disabled with "Ekleniyor…" and a double click sends one request; a network or 500 failure shows "Kaydedilemedi." without technical detail, keeps every typed value and leaves the dialog open with the button enabled (same for the role, deactivate and reactivate dialogs); a success shows the green banner with "<ad> eklendi." / "<ad> artık <rol>." / "<ad> pasife alındı." / "<ad> yeniden etkinleştirildi." and "Değişiklik olay kaydına yazıldı."; Vazgeç and Esc close without a request and focus returns to the opener; "Göster" toggles the password's visibility (Kullanıcı ekle — Ekleniyor, Kaydedilemedi).
- [x] AC-15 — Loading and errors: while loading, the list is a skeleton and "+ Kullanıcı ekle" is disabled, announced "Ayarlar yükleniyor"; a user-list failure shows "Kullanıcılar yüklenemedi" with "Yeniden dene" inside the card, "+ Kullanıcı ekle" disabled and the organization form still usable; the actions menu opens with arrow-key navigation, Enter and Esc, offering "Rolü değiştir" and "Pasife al" for an active user and only "Yeniden etkinleştir" for a deactivated one (Kullanıcılar — Yükleniyor, İşlem menüsü açık; Hata ve yetki — Kullanıcılar yüklenemedi).
- [x] AC-16 — UI states match the approved mockup tabs by the VERIFY checklist (`workflows/project-overrides.md`): all eighteen tabs including Telefon (one column, 44px actions); keyboard path, labels, the role fieldset, `aria-invalid` tied to messages, focus to the first invalid field, modal dialogs with focus trap and return, announced status/alert messages and WCAG AA contrast hold in each (all tabs).

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

Owner decisions (2026-12-09 12:40 +03:00, sadullahcihan: "İkisini de önerilerle onaylıyorum", all as recommended; spec and its mockup https://claude.ai/artifact/T2ESTPdF6F5y33gQnQ6oNp version 1796776383-51ac approved in one decision): Q1–Q12 decided as recorded in "Decisions" above.

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | |
| Fix rounds | 2 |
| Review findings: real / noise / deferred | 13 / 7 / 2 (review rounds 1-2, VERIFY rounds 1-2) |
| Regressions introduced | |
| Bugs escaped to production | |

## Decisions (Q1–Q12, each decided as the Analyst recommended)
- **Q1 — Is an e-mail unique per organization or across all organizations?** **Decided: across all
  organizations**, refusing also a letter-case variant of an existing address (requirement 4, AC-4).
  Sign-in asks only for e-mail and password, with no organization choice, so one address leads to exactly
  one account; the message never names the organization holding it. Not chosen: unique per organization
  (needs an organization choice at sign-in).
- **Q2 — A user's open session when their role changes.** **Decided: the session ends on the next
  request** (as for deactivation) and the user signs in again with the new role (requirement 8, AC-5,
  AC-8). Not chosen: applying the new role live inside the open session.
- **Q3 — May an Owner change their own role or deactivate themselves?** **Decided: yes, only while
  another active Owner remains**; their own session then ends (requirement 7, AC-7). Not chosen: no
  changes to one's own account.
- **Q4 — What a deactivated user sees at sign-in.** **Decided: the same "E-posta veya şifre hatalı." as a
  wrong password** (requirement 8, AC-6). Not chosen: a "Hesabın pasif" message after a correct password.
- **Q5 — Initial password.** **Decided: the Owner types it** (10–128 characters, with "Göster") and passes
  it on out of band; no generated password, no forced change at first sign-in; backlog **B-70** "password
  change by the user and forced change at first sign-in, before pilot go-live" (requirements 2–3,
  Constraints). Accepted risk: the Owner knows the password until B-70 ships.
- **Q6 — Audit content.** **Decided: user added (name, role), role old → new, deactivated, reactivated,
  with actor and time — never the e-mail or anything about the password** (requirement 11, AC-10).
- **Q7 — Deactivated users elsewhere.** **Decided: their quotes and jobs keep them as responsible and show
  their name; they are not offered for new assignments; reassigning is backlog B-72** (requirement 6,
  AC-6).
- **Q8 — Editing a user's name or e-mail, deleting a user.** **Decided: both out; editing is backlog B-71;
  delete never** — deactivation is the removal (Constraints).
- **Q9 — Replaced 0011 tests.** **Decided: approving this spec approves replacing only the 0011 tests that
  pin the "Yakında" note, the absence of write controls, the count-line wording and the hidden e-mail
  column on the phone**; every other 0011 test stays (Constraints, Supersedes).
- **Q10 — Build order.** **Decided: PLAN may start now; BUILD waits until 0013 is on main, and 0012 merges
  after 0014 if 0014 lands first** (Constraints).
- **Q11 — Reactivation and the password.** **Decided: a reactivated user signs in with their previous
  password**; no new password is set (requirement 6, AC-6).
- **Q12 — Keep as one spec?** **Decided: one spec, 16 criteria** (Constraints, Size).

## Self-critique
Hostile-reader pass, 2026-12-09, after the decisions. Each gap found was folded into the text:
1. "Different letter case" was undefined — now culture-invariant lower-casing of the trimmed address,
   Turkish dotted/dotless i not folded, and the rule applies to new additions only; existing accounts are
   not merged (requirement 4, AC-4).
2. A role change for a deactivated user had no defined outcome — it is refused; the menu of a deactivated
   user offers only "Yeniden etkinleştir" (requirement 5, AC-5).
3. A stale request that is also a no-op or a last-Owner case could get two answers — the staleness check
   comes first, so it gets 409 (requirement 9, AC-9).
4. "Next request" was vague — every request checked after the change commits, on every authenticated
   endpoint, reads included; a token issued before a deactivation stays refused after reactivation
   (requirement 8, AC-6).
5. The deactivated-account sign-in could leak by timing — it does the same verification work as a wrong
   password (requirement 8, AC-6).
6. What the Owner sees right after changing their own account was undefined — the dialog warns, and after
   success the app goes straight to sign-in with "Oturumun sona erdi" (requirement 7, AC-7).
7. Only the "eklendi" confirmation was worded — the role, deactivate and reactivate confirmations now
   have their texts, in the same green banner as mockup tab 7 (requirement 10, AC-14).
8. The Teklif Hattı "Sorumlu" filter was not covered — deactivated users stay in it so their quotes can
   be found; only the responsible picker drops them (requirement 6, AC-6).
9. Audit of a change to one's own account — the user is recorded as both actor and subject (requirement
   11, AC-10).
10. The count-line wording changes 0011's "2 kurum sahibi" — added to the Supersedes list; deactivated
    Owners are not counted as "etkin kurum sahibi" (requirement 1, Constraints).
11. Decisions that create work were not tracked — B-70, B-71, B-72 named in Constraints, added to
    `specs/backlog.md` at ship.
Checked and left as written: name limit 100 while the column allows 200 (stricter rule for new input;
existing names are not edited in this spec); no user limit or paging (v1 volume); the confirmation tabs
for role/deactivate/reactivate are not drawn separately (they reuse tab 7's banner — VERIFY compares the
banner pattern and the texts above).

Next: owner approval of the spec and the mockup (version 1796776383-51ac); then PLAN — Developer
(BUILD only after 0013 is on main).
