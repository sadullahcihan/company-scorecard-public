# Spec 0019 — Şifre sıfırlama: the Owner sets a temporary password for another user

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0019-plan.md`
- Self-critique: done

## Intent
Since spec 0017 nobody but the user knows a user's password, and repeated wrong guesses lock the address
for 15 minutes. A user who forgets the password has no way back except a developer (backlog B-81,
Medium, before pilot go-live). With this spec the Kurum Sahibi (Owner) gives an active colleague a new
temporary password from the Kullanıcılar row menu on Ayarlar; the colleague's open sessions end at once,
the old password stops working, a sign-in lock on that address is lifted, and the next sign-in with the
temporary password lands on spec 0017's "Şifreni belirle", where the colleague replaces it with their
own. Success: a forgetful user is back at work within minutes through the Owner, the Owner never ends
up knowing the user's working password, and every reset is in the event log without any secret. Not
done: self-service or e-mail reset, recovery when the only Owner forgets their own password, resetting
one's own password from Kullanıcılar (Hesabım does that), resetting a deactivated user.

Owner decisions already made (2026-12-12, sadullahcihan, before the draft; the mockup is drawn with them):
- **D1 — Another Owner can be reset.** The action is offered on every active user's row except the
  caller's own, Owners included.
- **D2 — A reset lifts the sign-in lock.** The failed-attempt count and any active lock for the user's
  address key (spec 0017) are cleared by a successful reset.
- **D3 — No reset for a deactivated user.** The action is not offered on a deactivated row and the
  server refuses it; reactivation (spec 0012) is unchanged and keeps the old password.

## Requirements
1. **Row menu item.** On Ayarlar › Kullanıcılar (spec 0012) the actions menu of an active user other than
   the caller offers "Rolü değiştir", "Şifreyi sıfırla", "Pasife al" in that order (D1). The caller's own
   row offers no "Şifreyi sıfırla" (Q1); a deactivated row still offers only "Yeniden etkinleştir" (D3).
   Menu keyboard behavior is unchanged from spec 0012.
2. **Reset dialog.** "Şifreyi sıfırla — <ad>" with the subtitle "Kullanıcıya yeni bir geçici şifre verirsin;
   ilk girişinde onu kendi şifresiyle değiştirmesi istenir.", three lines ("Eski şifresi artık giriş
   yapmaz; açık oturumları hemen kapanır." · "Çok fazla hatalı deneme yüzünden giriş kilitliyse kilit
   kalkar." · "Rolü, durumu, teklif ve işleri değişmez."), one field "Geçici şifre" typed by the Owner
   (Q2) with "Göster" and the hint "En az 10, en çok 128 karakter. Şifreyi kullanıcıya güvenli bir yoldan ilet;
   ilk girişte değiştirecek.", and the buttons "Vazgeç" and "Şifreyi sıfırla". The Owner's own password
   is not asked (Q4).
3. **Rules.** Client and server alike: 10 to 128 characters, not trimmed ("Şifre en az 10 karakter
   olmalı." for empty or short, "Şifre en çok 128 karakter olabilir."), no other rule. A refused request
   changes nothing and writes no event; the message is under the field and focus moves to it.
4. **Effect of a reset.** In one transaction: the user's credential becomes the temporary password (spec
   0013 hashing), the user is marked as required to change the password (spec 0017 Requirement 6), and
   the user's access version moves on, so every session of that user — full or restricted — is refused
   on its next request as "session ended" (spec 0012 Requirement 8). The old password no longer signs in.
   The user's role, status, name, e-mail, quotes and jobs are untouched. After the commit, the
   failed-attempt count and any lock for the user's address key are cleared (D2).
5. **The user's next sign-in.** With the temporary password the user gets spec 0017's restricted session
   and "Şifreni belirle" with every rule, message, lock and outcome of spec 0017 Requirements 3, 4, 6, 7
   unchanged. Only its intro line changes, for first sign-ins too: "Kurum sahibinin verdiği şifreyle
   giriş yaptın. Devam etmek için onu kendi şifrenle değiştir." (Q3).
6. **Who and whom.** Only an Owner may reset (Sales, Finance, Viewer: 403; no session: 401). The target
   must be an active user of the caller's organization other than the caller: the caller's own account
   and a deactivated user are refused (400 ProblemDetails, "Bu kullanıcının şifresi sıfırlanamaz.")
   and nothing changes; a user of another organization is "not found". The organization comes from the
   session, never from the request. The last-Owner rule (spec 0012 Requirement 7) is not involved: a
   reset changes no role or status.
7. **Staleness.** A reset based on a user state that changed after the list was loaded (role change,
   deactivation, reactivation, another reset, or the user's own password change) is refused as a
   conflict (409) exactly as spec 0012 Requirement 9: nothing written, no event, the dialog shows
   "<ad> bu arada değişti. … Hiçbir şey kaydedilmedi." with "Listeyi yenile". The staleness check comes
   first. Of two simultaneous resets of one user, exactly one succeeds.
8. **Saving behaviour.** As spec 0012 Requirement 10: while saving the field and buttons are disabled,
   the button reads "Sıfırlanıyor…", a double click sends one request; a network or server failure shows
   "Kaydedilemedi. Bir sorun oluştu, şifre değişmedi. Yazdığın şifre burada duruyor; yeniden dene."
   without technical detail and keeps the dialog open; Vazgeç and Esc close without saving.
9. **Success.** The dialog closes, the row is briefly highlighted (role and status unchanged), focus
   returns to the row's "⋯" button and the green banner reads "<ad> için geçici şifre belirlendi. Açık
   oturumları kapandı; ilk girişinde kendi şifresini belirleyecek. Değişiklik olay kaydına yazıldı." The
   temporary password is never shown again anywhere.
10. **Audit.** A successful reset writes one append-only event in the same transaction: kind "password
    reset", subject = the user, actor = the Owner, time — and nothing about the password, hash, salt or
    e-mail. A refused, conflicting, unauthorized or failed reset writes none. The user's later forced
    change writes spec 0017's "initial password set" event unchanged.
11. **Credential safety.** No response, ProblemDetails or log line contains the temporary password, a hash
    or a salt in any encoding, or a full e-mail address in a log line; the field is never prefilled and
    uses `autocomplete="new-password"`.
12. **States.** Kullanıcılar: İşlem menüsü (etkin kullanıcı), İşlem menüsü (kendi satırın), İşlem menüsü
    (pasif kullanıcı). Şifreyi sıfırla: Boş, Doğrulama hatası, Sıfırlanıyor, Başkası değiştirdi (409),
    Reddedildi (pasif / kendi hesabın), Kaydedilemedi, Sıfırlandı. Kullanıcı: Oturum sona erdi, Şifreni
    belirle. Telefon: Şifreyi sıfırla, Sıfırlandı.

## User experience
- **Flow (Owner):** Ayarlar › Kullanıcılar → "⋯" on Mert's row → "Şifreyi sıfırla" → types a temporary
  password → "Şifreyi sıfırla" → green banner → passes the password to Mert by a safe channel.
- **Flow (user):** Mert's open tab shows "Oturumun sona erdi" on its next request → signs in with the
  temporary password (a lock on his address is already lifted) → "Şifreni belirle" → types it and his
  own twice → Karne with "Şifren belirlendi. Hoş geldin, Mert." (spec 0017).
- **States:** as Requirement 12. The reject state is reachable only by a direct request (the UI never
  offers the action there); it is drawn so the dialog's handling of a 400 is defined.
- **Design reference:** https://claude.ai/artifact/KYiWV59VvxqRw75Z3sfhnm — version `1797047972-c200` —
  source `company-scorecard.design/0019-password-reset.html` (outside the repo; visual language
  1796558008-b9cf, CSS reused verbatim from the 0017 mockup). Drawn with D1–D3 and the decided answers
  to Q1–Q5; the approved version is `1797047972-c200` (spec gate, 2026-12-12). Tabs (index): Kullanıcılar — 0 İşlem menüsü (etkin kullanıcı) · 1 İşlem menüsü
  (kendi satırın) · 2 İşlem menüsü (pasif kullanıcı); Şifreyi sıfırla — 3 Boş · 4 Doğrulama hatası · 5
  Sıfırlanıyor · 6 Başkası değiştirdi (409) · 7 Reddedildi (pasif / kendi hesabın) · 8 Kaydedilemedi · 9
  Sıfırlandı; Kullanıcı — 10 Oturum sona erdi · 11 Şifreni belirle; Telefon — 12 Şifreyi sıfırla · 13
  Sıfırlandı. Sample data is invented and marked. New pattern (accepted at the spec gate with the mockup): the
  dialog on a phone (full-width card from the top); everything else reuses 0012/0017 patterns.
- **Accessibility:** the dialog is modal with `aria-labelledby`/`aria-describedby`, focus on the field at
  open, Tab trapped, Esc closes and returns focus to "⋯"; the field has a visible label, `aria-invalid`
  tied to its message; "Göster" is a toggle (`aria-pressed`); banners announced (`role=status` /
  `alert`); 44 px targets, visible focus, WCAG AA contrast; one column at 390 px.

## Constraints & out of scope
- Sensitive area: Authentication · Authorization · Audit history · Tenant isolation (`docs/domain.md`) —
  D1–D3 decided before the draft, Q1–Q5 decided by the owner at the spec gate (2026-12-12); no one-pass review;
  every fix round re-reviewed; each of the four criteria marked below is proven red by a deliberate
  break; ship stops for the owner (UI spec).
- Builds on specs 0012 (row menu, dialogs, 409 staleness, access version, `email_key`, audit), 0013
  (hashing) and 0017 (password rules, restricted session and "Şifreni belirle", sign-in lock per address
  key, credential safety).
- **Supersedes in part:**
  - spec 0017 Requirement 9 "The lock ends only by time (no Owner unlock, Q4)" — a successful reset also
    clears the lock and count for the reset user's address key (D2); no general "Kilidi aç" action;
  - spec 0017 Requirement 6 intro line "İlk kez giriş yaptın. …" — replaced by the neutral line of
    Requirement 5 (Q3); the tests asserting the old text are updated because the text is replaced;
  - spec 0012 Requirement 1 / AC-15 menu contents for an active non-self row (one item added).
  Every other 0012/0017 test stays.
- Docs to update at BUILD's docs step once approved: `docs/security.md` (Owner reset, lock cleared by a
  reset), `docs/architecture.md` (users endpoint), `docs/design.md` (dialog on a phone).
  B-81 closes at ship.
- Out of scope: self-service or e-mail reset and any e-mail notification; recovery when the only active
  Owner forgets the password (a developer action until a later spec); a system-generated temporary
  password (Q2); re-entering the Owner's password before a reset (Q4); an "ilk giriş bekliyor / şifre
  sıfırlandı" marker in the list (Q5); expiry of the temporary password beyond spec 0017's 15-minute
  session; a separate "Kilidi aç" action; resetting deactivated users (D3) or oneself (Q1).
- Risk: an Owner can take over another Owner's account by resetting it (D1). Bounded: both already hold
  every right, the target's sessions end (they notice), and the event names the actor.
- Risk: clearing the lock (D2) gives a guesser a fresh 5 tries per reset; resets are Owner-only, audited
  and the old password is gone, so the guesser's target changed anyway.
- Risk: the temporary password travels outside the app (phone, chat); it is useful only until the user
  replaces it, and the restricted session reaches no data.
- Size: one capability, 10 criteria.

## Acceptance criteria
- [x] AC-1 — Reset, worked example: Selim (Owner) resets Mert (Sales) with a 12-character temporary password; the banner of Requirement 9 shows; Mert's token issued before the reset gets 401 on its next request (`me` included) and his SPA shows "Oturumun sona erdi"; Mert's old password gets the generic 401; the temporary password signs in to the restricted session and "Şifreni belirle"; after the change the Karne opens; other users' tokens keep working; Mert's role, status, name, e-mail, quotes and jobs are byte-identical (Authentication — proven red by one deliberate break: the access-version bump removed from the reset makes the old-session test fail) (Şifreyi sıfırla — Boş, Sıfırlandı; Kullanıcı — Oturum sona erdi, Şifreni belirle).
- [x] AC-2 — Another Owner (D1): Selim resets Derya (Owner) and the same outcomes as AC-1 hold; the active-Owner count is unchanged; a restricted session of a user who never changed the initial password is also ended by a reset (Kullanıcılar — İşlem menüsü (etkin kullanıcı)).
- [x] AC-3 — Lock lifted (D2, fake clock): five wrong passwords lock mert@boreas.example at 10:05; at 10:07 Selim resets Mert; at 10:08 the temporary password signs in (no lock response); the count starts at zero afterwards; a refused or conflicting reset leaves the lock in place; another address's lock is untouched.
- [x] AC-4 — Rules: empty and 9 characters refused with "Şifre en az 10 karakter olmalı.", 10 and 128 accepted, 129 refused with "Şifre en çok 128 karakter olabilir.", leading and trailing spaces kept (sign in only with them); a refusal is 400 naming the field, stored credential byte-identical, no event, focus on the field (Şifreyi sıfırla — Doğrulama hatası).
- [x] AC-5 — Access: Sales, Finance and Viewer get 403 and nothing changes; without a session 401; the menu shows "Şifreyi sıfırla" on active non-self rows only — not on the caller's row (Q1) nor on a deactivated row (D3); a direct request for the caller's own id or a deactivated user gets 400 "Bu kullanıcının şifresi sıfırlanamaz.", nothing changes, no event (Authorization — proven red by one deliberate break: the Owner check removed makes the Sales 403 test fail) (Kullanıcılar — İşlem menüsü (kendi satırın), İşlem menüsü (pasif kullanıcı); Şifreyi sıfırla — Reddedildi).
- [x] AC-6 — Tenancy: a reset naming a user of another organization gets "not found" and that user's credential, access version and lock are byte-identical; an organization id in the body, query or header is ignored (Tenant isolation — proven red by one deliberate break: the tenant filter bypassed for the target lookup makes the cross-organization test fail).
- [x] AC-7 — Staleness and concurrency: a reset sent with a state loaded before a role change, deactivation, another reset or the user's own password change gets 409, writes nothing and no event, and the dialog shows "… bu arada değişti" with "Listeyi yenile"; of two simultaneous resets of one user exactly one succeeds and one event is written (Şifreyi sıfırla — Başkası değiştirdi (409)).
- [x] AC-8 — Audit: a reset writes exactly one event (kind "password reset", subject Mert, actor Selim, time) with no password, hash, salt or e-mail (a test searches the stored events); refused, conflicting, unauthorized and failed resets write none; event and reset commit or roll back together (a forced failure after the write rolls back both); the event log still refuses update and delete (Audit history — proven red by one deliberate break: the event write removed from the reset makes the audit test fail).
- [x] AC-9 — Credential safety and saving: no response, ProblemDetails or log line of the reset contains the temporary password, a hash or salt in raw, hex or Base64 form, or a full e-mail in a log line (integration test captures them); the field is not prefilled and uses `new-password`; while saving the button reads "Sıfırlanıyor…", controls are disabled and a double click sends one request; a network or 500 failure shows the Requirement 8 text, keeps the dialog and the typed value, and the password is unchanged (Şifreyi sıfırla — Sıfırlanıyor, Kaydedilemedi).
- [x] AC-10 — UI states match the approved mockup tabs by the VERIFY checklist (`workflows/project-overrides.md`): all 14 tabs including the two phone tabs; the "Şifreni belirle" intro line reads as Requirement 5 for a reset user and a newly added user alike; keyboard path, focus return to "⋯", labels, `aria-invalid`, "Göster" `aria-pressed`, announced banners and WCAG AA contrast hold (all tabs).

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed (`docs/security.md`, `docs/architecture.md`, `docs/design.md` as listed above)
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Self-critique
Hostile-reader pass, 2026-12-12. Folded into the text: (1) a reset that only swapped the credential would
leave a thief's open session alive — the access version moves on, every session ends (Requirement 4,
AC-1); (2) a user already in a restricted session (never changed the initial password) — also ended,
then the new temporary password applies (AC-2); (3) clearing the lock before the commit would lift it
even when the reset is refused or rolled back — cleared only after a successful commit (Requirement 4,
AC-3); (4) "İlk kez giriş yaptın" would be false after a reset — one neutral line for both cases, no
stored reason (Q3); (5) a reset racing the user's own password change could overwrite the user's choice
silently — the user's change bumps the access version, so the stale reset gets 409 (Requirement 7,
AC-7); (6) the server must refuse own and deactivated targets even though the UI hides them (Requirement
6, AC-5); (7) the forced-change event of spec 0017 is unchanged, so a reset followed by the change
leaves two events — "password reset" (Owner) then "initial password set" (user); (8) a reset bumps the access version, so the Owner's
own open dialogs for other users are untouched, but a reset of a user whose row the Owner's list holds at
an older version is the 0012 conflict (Requirement 7) — the success answer carries the refreshed list (spec
0012), so a second action on the same row uses the new version; (9) the lock is cleared
for the target's stored address key, never for an address in the request, so a reset cannot be used to
lift another address's lock (AC-3, AC-6). Checked and left as
written: the temporary password is not compared with the user's current password (the Owner cannot know
it, and the change is forced anyway); a reset bumps the access version, so another Owner's open dialog
for that user gets the 0012 conflict — intended; the only-Owner-forgot case stays a developer action
(Out of scope).

Decisions on Q1–Q5 (spec gate, 2026-12-12, sadullahcihan, answered explicitly: "Hepsini kabul,
onaylıyorum" — every recommended answer accepted; spec and its mockup
https://claude.ai/artifact/KYiWV59VvxqRw75Z3sfhnm version 1797047972-c200 approved in the same decision),
folded into the Requirements, criteria and Out of scope; the options considered stay below for the record.
Approved — sadullahcihan, 2026-12-12.

- **Q1 — The Owner's own row.** Options: (a) no "Şifreyi sıfırla" on the caller's row, the server refuses
  the caller's own id — own password via Hesabım; (b) offer it on the own row too. **Recommendation and decision: (a).**
  A self-reset would let a stolen Owner session set a new password without knowing the current one,
  bypassing spec 0017's current-password check and its lock; Hesabım already covers the honest case.
- **Q2 — Who chooses the temporary password?** Options: (a) the Owner types it (one field, "Göster", 10–128,
  like "Başlangıç şifresi" in Kullanıcı ekle); (b) the system generates one and shows it once with a Copy
  button. **Recommendation and decision: (a).** Same pattern and rules as adding a user, no new "shown once" screen,
  no secret in a response body; the forced change makes its strength short-lived. (b) is a later
  improvement if Owners pick weak temporary passwords.
- **Q3 — "Şifreni belirle" intro line.** Options: (a) one neutral line for both first sign-in and reset:
  "Kurum sahibinin verdiği şifreyle giriş yaptın. Devam etmek için onu kendi şifrenle değiştir."; (b) keep
  the 0017 line for new users and add a second line for reset users (needs a stored reason).
  **Recommendation and decision: (a).** True in both cases, no new stored state; costs one text change in 0017's
  screen and its tests.
- **Q4 — Ask the Owner's own password in the dialog (step-up)?** Options: (a) no; (b) yes, "Şifren" field
  verified (and counted toward the Owner's lock). **Recommendation and decision: (a)** for now. Sessions last 15
  minutes and the action is audited and visible to the target; step-up would protect against a borrowed
  unlocked screen, which applies equally to role change and deactivation — better decided once for all
  user actions (a backlog entry at ship if wanted).
- **Q5 — Mark reset users in the list?** Options: (a) no marker; (b) a "şifre bekliyor" tag until the
  user sets their own. **Recommendation and decision: (a).** Spec 0017 left the same marker out of scope for new users;
  if wanted, one later backlog item covers both.

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | |
| Fix rounds | |
| Review findings: real / noise / deferred | |
| Regressions introduced | |
| Bugs escaped to production | |
