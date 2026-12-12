# Spec 0017 — Giriş güvenliği: password change, forced change at first sign-in, sign-in lockout, legacy check removed

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0017-plan.md`
- Self-critique: done

## Intent
Three gaps stand between the sign-in and the pilot go-live (backlog B-73, B-55, B-54). Since spec 0012
the Kurum Sahibi (Owner) types every new user's initial password and keeps knowing it, because no user
can change their own password (B-73). `docs/security.md` promises login rate limiting and lockout, yet a
script can try passwords against any address without limit (B-55). And the single-pass HMAC-SHA512
check that spec 0013 kept "until no legacy credential remains" is still in the sign-in path, with its
faster failure for legacy users (B-54). With this spec every user changes their own password on a new
Hesabım page; a user added by the Owner must replace the initial password at the first sign-in before
doing anything else; repeated wrong passwords lock sign-in for that address for a while, and one network
address cannot flood the sign-in; and the legacy check is deleted, with every stored credential that
could still be legacy handled safely. Success: no Owner knows a user's working password; guessing a
password online is capped at a handful of tries per address per quarter hour without revealing which
addresses exist; a password change ends the user's other sessions; and only the current password format
signs in. Not done: password reset (by the Owner or by e-mail), MFA, breached-password lists, refresh
tokens, Owner unlock, CAPTCHA.

Decided definitions (Q1–Q13, recorded in the Self-critique; the mockup is drawn with these answers):
- *Failed attempt* = a sign-in, or a password change, whose password does not verify — for an unknown
  address, a deactivated account, a wrong password or a wrong current password alike.
- *Address key* = the e-mail trimmed and lower-cased as in spec 0012 (`email_key`); attempts are counted
  per address key, so letter-case variants share one counter. Sign-in itself still matches the e-mail
  exactly (spec 0005).
- *Lock* = after 5 failed attempts for one address key within 15 minutes, sign-in and password change for
  that address key are refused for 15 minutes from the fifth failure (Q1).

## Requirements
1. **Hesabım page.** In the top bar the user's name and avatar become one link "Hesabım" (every role);
   "Çıkış" stays. The page shows a read-only "Hesap bilgileri" card (Ad soyad, E-posta, Rol, Kurum, and
   "Ad, e-posta ve rolü kurum sahibi değiştirir.") and a "Şifre değiştir" form. The rail marks no item on
   this page. The page loads nothing of its own beyond the signed-in user's identity (Q9).
2. **Change password.** The form has "Mevcut şifre", "Yeni şifre" (hint "En az 10, en çok 128 karakter.
   Birkaç kelimelik uzun bir cümle iyi bir şifredir.") and "Yeni şifre (tekrar)", each with a "Göster"
   toggle, the line "Şifreni değiştirince diğer cihaz ve sekmelerdeki oturumların kapanır; bu oturum açık
   kalır." and the button "Şifreyi değiştir". On success the new password is stored with the current
   hashing of spec 0013, the old password no longer signs in, the fields are emptied and the green banner
   "Şifren değiştirildi. Diğer cihaz ve sekmelerdeki oturumların kapandı. Değişiklik olay kaydına
   yazıldı." is announced.
3. **Password rules (Q5).** Client and server alike: the current password is required ("Mevcut şifreni
   yaz."); the new password has 10 to 128 characters ("Şifre en az 10 karakter olmalı." / "Şifre en çok
   128 karakter olabilir."), is not trimmed (leading and trailing spaces are part of it), must differ from
   the current password ("Yeni şifre mevcut şifreyle aynı olamaz.") and must equal the repeat ("Şifreler
   aynı değil."); no composition rule. A refused form changes nothing, writes no event, shows each message
   under its field and moves focus to the first refused field.
4. **Wrong current password.** The server verifies the current password. A wrong one is refused with
   "Mevcut şifre hatalı." under that field (the field is emptied and focused, the new-password fields are
   kept), changes nothing, writes no event and counts as a failed attempt for the user's address key
   (Q1). While the address key is locked, a change is refused even with the right current password, with
   the red banner "Çok fazla hatalı deneme. Şifre değişikliği ve bu e-posta adresiyle giriş 15 dakika
   kapalı. Bu oturum açık kalır; 15 dakika sonra yeniden dene."; the session is not ended.
5. **Sessions after a change (Q6).** A successful change (Requirement 2 or 7) ends every other session of
   that user on its next request — the same "session ended" of spec 0012 Requirement 8 (401, "Oturumun sona
   erdi"), on every authenticated endpoint, reads included. The session that made the change continues
   without a new sign-in. Sessions of other users are not affected.
6. **Forced change at first sign-in (Q7, Q8).** A user added by the Owner (spec 0012) after this spec
   ships must replace the initial password before anything else. Signing in with the right initial
   password opens "Şifreni belirle" in the sign-in layout (no rail): the user's name and e-mail, the line
   "İlk kez giriş yaptın. Devam etmek için kurum sahibinin verdiği şifreyi kendi şifrenle değiştir.",
   the fields "Kurum sahibinin verdiği şifre", "Yeni şifre", "Yeni şifre (tekrar)", the button "Şifremi
   belirle" and the link "Çıkış yap". Until the change succeeds, that session may only read the user's own
   identity, change the password and sign out: every other request is refused by the server (403
   ProblemDetails naming the required change, no data), and any app address opens "Şifreni belirle". The
   rules, messages and lock of Requirements 3–4 apply; a wrong initial password reads "Kurum sahibinin
   verdiği şifre hatalı.". The session lasts the usual 15 minutes. Users who exist when this spec ships —
   seeded and Owner-added alike — are not required to change (Q8).
7. **After the forced change.** The session continues with the user's full role (no new sign-in), the
   Karne opens with the green banner "Şifren belirlendi. Hoş geldin, <ad>. Bundan sonra kendi şifrenle
   giriş yaparsın.", the initial password no longer signs in, and later sign-ins go straight to the
   Karne. Requirement 5 applies.
8. **Kullanıcı ekle texts.** In the spec 0012 dialog only the subtitle becomes "Kullanıcı bu kuruma
   eklenir. İlk girişinde verdiğin şifreyi kendi şifresiyle değiştirmesi istenir.", the password hint
   ends "…güvenli bir yoldan ilet; kullanıcı ilk girişte değiştirecek." and the success banner becomes
   "<ad> eklendi. <Rol> rolüyle; ilk girişinde verdiğin şifreyi değiştirecek. Değişiklik olay kaydına
   yazıldı.". Fields, rules, states and the list are unchanged.
9. **Sign-in lock (Q1, Q2).** Failed attempts are counted per address key. The fifth failed attempt
   within 15 minutes locks the address key for 15 minutes; that fifth attempt and every sign-in attempt
   during the lock — with the right password too — get the lock response, and during the lock no password
   is verified for that address key. The sign-in page shows "Çok fazla hatalı deneme. Bu e-posta
   adresiyle giriş 15 dakika kapalı; sonra yeniden dene. Şifreni hatırlamıyorsan kurum sahibine başvur."
   After the lock ends the count starts at zero. A successful sign-in or password change resets the count.
   Failed attempts older than 15 minutes no longer count. A lock does not end open sessions. A restart of
   the API does not lift a lock or forget the count. The lock ends only by time (no Owner unlock, Q4).
10. **No account discovery (Q2, Q3).** Unknown addresses are counted and locked exactly like existing
    ones; the lock response is byte-identical for an unknown address, an active account and a deactivated
    one; below the threshold the generic 401 of spec 0005 ("E-posta veya şifre hatalı.") is unchanged; the
    response never says how many attempts remain. A locked attempt for an unknown address and one for an
    existing address do the same work (no verification in either).
11. **Concurrency.** For one address key, at most 5 password verifications happen before the lock, also
    when many attempts arrive at the same moment; the others get the lock response. Of two simultaneous
    password changes of one user with the same right current password, exactly one succeeds; the other is
    refused as a wrong current password or as a conflict, and changes nothing.
12. **Per-address rate limit (Q2).** More than 20 sign-in requests within one minute from one network
    address are refused (429) with "Çok fazla giriş denemesi. Bir dakika sonra yeniden dene." (amber),
    whatever e-mail they carry, without verifying a password and without counting toward any address
    key's lock. Other network addresses, and every request other than sign-in, are not limited.
13. **Legacy check removed (Q10).** The single-pass HMAC-SHA512 verification is deleted with the legacy
    credential kind and the test helpers that write it. A stored credential in the legacy format now
    never signs in: with the right password it gets the generic 401 and no token, it is not upgraded, and
    it counts as a failed attempt. A wrong password costs every user the same work as an unknown address
    (one verification at the current parameters). The upgrade of a current-format credential at a lower
    cost (spec 0013 CB-3, 100,000 iterations) is kept.
14. **Existing legacy credentials (Q10).** No credential written since spec 0013 can be legacy (spec 0012
    adds users on the current format only); a legacy credential can exist only for a Development seed user
    created before spec 0013 and never signed in since (the local `scorecard_dev` database holds 8 of 8, on
    2026-12-11). In Development, the seeder replaces a seed user's credential that is not in the current
    format with one made from the configured seed password (Development only, idempotent, no other user
    or column touched); outside Development nothing rewrites a credential. At start-up the API logs one
    line with the number of users whose credential is not in the current format (a count only, never an
    id, e-mail or credential), so a non-zero count in any environment is visible.
15. **Audit (Q11).** A successful password change writes one append-only event for the user (actor = the
    user, kind "password changed", or "initial password set" for the forced change), with time and
    nothing about the password, hash, salt or e-mail, in the same transaction as the change. A refused,
    wrong, locked, failed or unauthorized change writes none. A lock is written as one warning log line
    (with the user id when the address belongs to a user, never the e-mail or the password); locks are
    not events.
16. **Own account only.** A user changes only their own password: the user and organization come from
    the session; a user id or organization id in the body, query or header is ignored; no other user's
    credential (in this or another organization) changes. Every role may change its own password; a
    request without a session gets 401.
17. **Credential safety.** No response (sign-in, lock, rate limit, change, forced change, `me`), no
    ProblemDetails and no log line contains a password, a hash or a salt in any encoding, or a full e-mail
    address in a log line. Password fields are never prefilled and use `autocomplete` `current-password`
    / `new-password`.
18. **States.** Giriş: Hatalı bilgi (1.–4. deneme), Hesap kilitlendi, Çok fazla deneme (adres), Oturum
    sona erdi (şifre başka yerde değişti). İlk giriş: Şifreni belirle, Doğrulama hatası, Verilen şifre
    hatalı, Kaydediliyor, Kaydedilemedi, Şifre belirlendi (Karne). Hesabım: Şifre değiştir, Doğrulama
    hatası, Mevcut şifre hatalı, Hesap kilitli, Kaydediliyor, Değiştirildi, Kaydedilemedi. Kullanıcılar:
    Kullanıcı ekle (ilk giriş notu), Eklendi. Telefon: Hesap kilitlendi, Şifreni belirle, Hesabım. While
    saving, fields and buttons are disabled, the button reads "Kaydediliyor…" and a double click sends
    one request; a network or server failure shows "Kaydedilemedi. Bir sorun oluştu, şifren değişmedi.
    Yeniden dene." without technical detail, keeps the typed values and re-enables the button.

## User experience
- **Flow (change):** any role → top bar "Hesabım" → type current, new and repeat → "Şifreyi değiştir" →
  green banner; on another device the old session lands on sign-in with "Oturumun sona erdi".
- **Flow (first sign-in):** Owner adds Elif with an initial password (spec 0012, new texts) and passes it
  on → Elif signs in → "Şifreni belirle" (nothing else reachable) → types the initial password and her
  own twice → Karne with "Şifren belirlendi. Hoş geldin, Elif.".
- **Flow (lock):** five wrong passwords for one address in 15 minutes → "Çok fazla hatalı deneme…" for 15
  minutes, the right password included → after 15 minutes sign-in works. Many requests from one network
  address → "Çok fazla giriş denemesi. Bir dakika sonra yeniden dene.".
- **States:** as Requirement 18. Hesabım has no loading or error state of its own (it shows the identity
  the shell already loaded). The sign-in page keeps its 0005 states (Boş, Yükleniyor, Sunucu hatası).
- **Design reference:** https://claude.ai/artifact/ERXuiiHp458guRaq8PamnK — version `1796989484-5454` —
  source `company-scorecard.design/0017-signin-security.html` (outside the repo; visual language
  1796558008-b9cf). Drawn with the decided answers to Q1–Q13. The approved version is the artifact version
  `1796989484-5454`; on 2026-12-11 the local source file was compared with it and matched (the ANALYZE
  scratch copy differed only in the header line "Q1–Q12'nin" → "Q1–Q13'ün", which the artifact already
  carries). Tabs (index): Giriş — 0 Hatalı bilgi
  (1.–4. deneme) · 1 Hesap kilitlendi · 2 Çok fazla deneme (adres) · 3 Oturum sona erdi (şifre başka yerde
  değişti); İlk giriş — 4 Şifreni belirle · 5 Doğrulama hatası · 6 Verilen şifre hatalı · 7 Kaydediliyor
  · 8 Kaydedilemedi · 9 Şifre belirlendi (Karne); Hesabım — 10 Şifre değiştir · 11 Doğrulama hatası ·
  12 Mevcut şifre hatalı · 13 Hesap kilitli · 14 Kaydediliyor · 15 Değiştirildi · 16 Kaydedilemedi;
  Kullanıcılar — 17 Kullanıcı ekle (ilk giriş notu) · 18 Eklendi; Telefon — 19 Hesap kilitlendi · 20
  Şifreni belirle · 21 Hesabım. Sample data is invented and marked as such; the Karne body in tab 9 is
  drawn faded because it is unchanged. New patterns (to accept at the gate): the top-bar name and avatar
  as one "Hesabım" link with a current-page state; the Hesabım page (read-only info card + password form
  card, two columns); a password form inside the sign-in layout (forced change) with the user's identity
  chip and a "Çıkış yap" text button; the amber (wait, not error) alert on the sign-in page for the rate
  limit; the sign-in page on a phone (one column, brand above the form).
- **Accessibility:** every field has a visible label, `aria-invalid` tied to its message and the right
  `autocomplete`; "Göster" is a toggle button (`aria-pressed`) per field; focus moves to the first refused
  field, to the lock or rate-limit alert on sign-in, and to the first field on "Şifreni belirle"; banners
  and alerts are announced (`role=status` / `alert`); the Hesabım link has the accessible name "Hesabım —
  <ad> (<rol>)" and `aria-current="page"` on the page; 44 px targets, visible focus, WCAG AA contrast; the
  sign-in, "Şifreni belirle" and Hesabım screens are one column at 390 px.

## Constraints & out of scope
- Sensitive area: Authentication · Authorization · Audit history · Tenant isolation (`docs/domain.md`) —
  Q1–Q13 decided by the owner at the spec gate (2026-12-11); no one-pass review; every fix round
  re-reviewed; the authentication, authorization, audit and isolation criteria are each proven red by a
  deliberate break; ship stops for the owner (UI spec).
- Builds on specs 0005 (sign-in, 15-minute in-memory session, "Oturumun sona erdi"), 0012 (users, initial
  password, `access_version` checked on every request, deactivation, `email_key`), 0013 (password hashing,
  rehash on sign-in, fixed-time compare, one verification for an unknown address).
- **Supersedes in part:**
  - spec 0012 Requirement 2 and AC-2 "can sign in at once … getting exactly the chosen role's rights" —
    a user added after this spec first gets the restricted session of Requirement 6; spec 0012 decision
    Q5 "no forced change at first sign-in"; the 0012 dialog subtitle, password hint and success banner
    texts (Requirement 8);
  - spec 0013 CB-1's "one allowed reference" (the legacy check is gone; no production code references
    HMAC-SHA512 or Core hashing at all), the legacy halves of CB-3 (legacy upgrade), CB-5 (legacy wrong
    password, and its accepted timing gap) and CB-7 (a legacy user signs in after migration), and PB-5's
    "the seeder does not rewrite existing users" for Development seed users with a non-current
    credential (Requirement 14);
  - spec 0005 AC-2 from the fifth failed attempt for one address key on (the lock response replaces the
    generic 401; below that it holds unchanged).
  The tests that pin exactly those points are replaced because the behavior is replaced, not weakened:
  the legacy cases in `PasswordUpgradeTests`, `AuthTests`, `CredentialLeakTests`,
  `PasswordCredentialFormatTests` (a legacy shape now describes as unrecognised), `PasswordCredentialHasherTests`,
  `AuthBusinessRulesTests`, `PasswordFormatRulesTests` (the "one allowed reference" rule becomes "no
  reference"), `TestCredentialRulesTests.CB1_OnlyTestCredentialsLegacy_CreatesLegacyCredentials` (no
  helper writes the legacy format any more), the legacy row in `DevelopmentDemoDataTests.PB5_*`,
  `TestCredentials.Legacy`, and the 0012 dialog/banner text assertions. Every other test stays; the lower-cost upgrade tests (`V3At`) stay.
- **Kept:** the sign-in response keeps exactly its fields (spec 0013 PB-1); the app learns that a change
  is required from the session's own identity read, not from a new sign-in field. The identity read also
  gains the user's own e-mail address (shown on Hesabım and "Şifreni belirle"; today it carries name, role
  and organization only) and never anything about the credential. A role or status change
  keeps its 0012 effect; a password change now also ends other sessions (Requirement 5).
- Docs to update at BUILD's docs step once approved: `docs/security.md` (lock and rate limit in place;
  password change and forced change; legacy check removed; password rules; the restricted session),
  `docs/architecture.md` (auth endpoints), `docs/conventions.md` T-12 if it names the legacy check,
  `docs/design.md` (the Hesabım link and page, the forced-change form in the sign-in layout, the amber
  sign-in alert). B-54, B-55 and B-73 close at ship.
- Backlog entries created by the decisions: password reset by the Owner (temporary password + forced
  change) — added at the spec gate as **B-81** (before pilot go-live, Medium; Q12); added to
  `specs/backlog.md` at ship (numbers assigned then): Owner unlock of a locked address (Q4);
  breached-password check (Q5); an "ilk giriş bekliyor" marker in the Kullanıcılar list.
- Out of scope: password reset by e-mail or by the Owner (Q12); MFA; CAPTCHA; refresh tokens and "sign
  out everywhere" as a button; Google/Microsoft sign-in; breached-password or dictionary checks; password
  expiry or history (beyond "differs from the current one"); notifying the user or the Owner of a lock or
  a change by e-mail; showing remaining attempts; Owner unlock (Q4); editing name or e-mail (B-71); an
  "ilk giriş bekliyor" marker in the Kullanıcılar list; dropping the now-unused salt column (a plan
  choice, not behavior).
- Risk: the per-address rate limit needs the real client address; behind a reverse proxy every request
  can appear to come from the proxy and one user would throttle everyone. The plan must name how the
  client address is taken (forwarded headers only from a configured, trusted proxy) — deployment is not
  decided yet.
- Risk: a deliberate lockout of a known address (e.g. the Owner's) is possible by design; Q1's short,
  time-limited lock and the per-address limit bound it, and open sessions are never ended by a lock.
- Size: three backlog items on one path (sign-in and the stored credential), 17 criteria — above the
  ~8–10 guideline because four sensitive areas each carry a deliberate-break criterion. Split considered
  : see Q13.

## Acceptance criteria
- [x] AC-1 — Change, worked example: Ceren (Finance) opens Hesabım from the top bar, types her current password and a new one twice, saves; the banner of Requirement 2 shows and the fields empty; the new password signs in and the old one gets the generic 401; the session that changed keeps working; a token Ceren obtained before the change in another session gets 401 on its next request (`me` included) and that SPA shows "Oturumun sona erdi"; another user's token in the same organization keeps working; every role (Owner, Sales, Finance, Viewer) can change its own password (Authentication — proven red by one deliberate break: the access-version bump removed from the change makes the other-session test fail) (Hesabım — Şifre değiştir, Değiştirildi; Giriş — Oturum sona erdi).
- [x] AC-2 — Rules, client and server alike (server: 400 ProblemDetails naming the field, nothing changed, no event): empty current → "Mevcut şifreni yaz."; new of 9 characters refused, 10 and 128 accepted, 129 refused; " leading and trailing " spaces kept as part of the new password (signs in only with them); repeat differing → "Şifreler aynı değil."; new equal to current → "Yeni şifre mevcut şifreyle aynı olamaz."; focus on the first refused field (Hesabım — Doğrulama hatası; İlk giriş — Doğrulama hatası).
- [x] AC-3 — Wrong current password: "Mevcut şifre hatalı." under the field (emptied, focused; new fields kept), stored credential byte-identical, no event; it counts toward the lock: after four wrong sign-ins and one wrong current password the address is locked, the change is refused with the lock banner even with the right current password, and the session keeps working (Hesabım — Mevcut şifre hatalı, Hesap kilitli).
- [x] AC-4 — Forced change: a user added by the Owner signs in with the initial password and sees "Şifreni belirle"; with that session every endpoint other than the identity read, the change and sign-out returns 403 (Karne, quotes, jobs, targets, settings — reads included) and no data; opening /karne in the app shows "Şifreni belirle"; after the change the same session gets the role's normal answers, the Karne shows "Şifren belirlendi. Hoş geldin, <ad>.", the initial password gets the generic 401 and a later sign-in lands on the Karne; "Çıkış yap" ends the session and a later sign-in with the initial password lands on "Şifreni belirle" again (Authorization — proven red by one deliberate break: the restricted-session check removed makes the 403 test fail) (İlk giriş — Şifreni belirle, Şifre belirlendi (Karne)).
- [x] AC-5 — Forced change edges: a wrong initial password reads "Kurum sahibinin verdiği şifre hatalı." and counts toward the lock; the new password equal to the initial one is refused; users seeded or added before this spec are not required to change (migration leaves them unrequired; their next sign-in lands on the Karne); a user deactivated while in the restricted session gets 401 on the next request; the restricted session ends after 15 minutes like any session (İlk giriş — Doğrulama hatası, Verilen şifre hatalı).
- [x] AC-6 — Kullanıcı ekle: the dialog subtitle, the password hint and the success banner read as Requirement 8; every other 0012 dialog behavior and test is unchanged (Kullanıcılar — Kullanıcı ekle (ilk giriş notu), Eklendi).
- [x] AC-7 — Lock, worked example (fake clock): four wrong passwords for ceren@boreas.example at 10:00–10:04 get the generic 401; the fifth at 10:05 gets the lock response; at 10:10 the right password gets the lock response and no password is verified (a verification counter shows 0 during the lock); at 10:20 (15 minutes after the fifth) the right password signs in; "CEREN@boreas.example" counts toward the same lock; four failures, a success, then four failures do not lock; four failures at 10:00–10:03 and one at 10:16 do not lock (the 10:00 failure has aged out); after an API restart a lock still holds; a lock does not end Ceren's open session (Authentication — proven red by one deliberate break: the lock check removed makes the lock test fail) (Giriş — Hesap kilitlendi).
- [x] AC-8 — No account discovery: an unknown address locks after the same five failures; the lock response bodies for an unknown address, an active account and a deactivated account are byte-identical; below five the generic 401 bodies stay byte-identical as in spec 0005 AC-2; no response states remaining attempts; a locked attempt for an unknown address and for an existing one each run zero verifications (unit test) (Giriş — Hatalı bilgi (1.–4. deneme)).
- [x] AC-9 — Concurrency: 20 simultaneous wrong-password sign-ins for one address run at most 5 verifications and every one beyond gets the lock response (repeated over many runs); two simultaneous changes of one user with the same right current password leave exactly one new password stored and one event; the other is refused and changes nothing.
- [x] AC-10 — Per-address rate limit: from one network address, the 21st sign-in request within a minute gets 429 with the Requirement 12 text, whatever e-mail it carries, verifies no password and adds nothing to any lock count; a request from another address in the same minute is answered normally; after the minute the first address signs in again; authenticated requests are never limited (Giriş — Çok fazla deneme (adres)).
- [x] AC-11 — Legacy removed: a user whose stored credential is the legacy HMAC-SHA512 shape gets the generic 401 with the right password, no token, the credential byte-identical and one failed attempt counted; a wrong password costs exactly one verification at the current parameters for every user; a current-format credential at 100,000 iterations still signs in and is upgraded (0013 CB-3); no production type references HMAC-SHA512 or `NArchitecture.Core.Security` hashing (architecture test), and `LegacyHmacSha512Credential`, the `Legacy` credential kind and `TestCredentials.Legacy` no longer exist (Authentication — proven red by one deliberate break: a legacy verification branch re-added makes the legacy-refused test fail).
- [x] AC-12 — Existing legacy credentials: in Development, a seed user holding a legacy credential gets a current-format credential from the configured seed password on start-up and signs in; seed users already in the current format stay byte-identical; a second start rewrites nothing; a non-seed user with a legacy credential and every user outside Development are never rewritten; the start-up log line carries the count of non-current credentials (e.g. 1 before, 0 after) and no id, e-mail or credential.
- [x] AC-13 — Audit: a change writes exactly one event (the user as actor and subject, "password changed" / "initial password set", time) with no password, hash, salt or e-mail (a test searches the stored events); refused, wrong, locked, failed and unauthorized changes write none; event and change commit or roll back together (a forced failure after the write rolls back both); the event log still refuses update and delete; a lock writes one warning log line without the e-mail (Audit history — proven red by one deliberate break: the event write removed from the change makes the audit test fail).
- [x] AC-14 — Own account and tenancy: a change request carrying another user's id or another organization's id (body, query or header) changes only the caller's credential; every other user's credential — same and other organization — is byte-identical; without a session 401 (Tenant isolation — proven red by one deliberate break: the user id taken from the request makes the isolation test fail).
- [x] AC-15 — Credential safety: no response or ProblemDetails of sign-in (success, generic 401, lock, 429), change, forced change and `me`, and no log line written while handling them, contains the old or new password, a hash or salt in raw, hex or Base64 form, or a full e-mail address in a log line (an integration test captures responses and logs); password fields are never prefilled and use `current-password` / `new-password`.
- [x] AC-16 — Saving behaviour: while saving, fields and buttons are disabled with "Kaydediliyor…" and a double click sends one request; a network or 500 failure shows "Kaydedilemedi. Bir sorun oluştu, şifren değişmedi. Yeniden dene." without technical detail, keeps the typed values and re-enables the button, and the password is unchanged (Hesabım — Kaydediliyor, Kaydedilemedi; İlk giriş — Kaydediliyor, Kaydedilemedi).
- [x] AC-17 — UI states match the approved mockup tabs by the VERIFY checklist (`workflows/project-overrides.md`): all 22 tabs including the three phone tabs; keyboard path, labels, `aria-invalid` tied to messages, focus rules of the Accessibility line, "Göster" with `aria-pressed`, announced banners and WCAG AA contrast hold in each (all tabs).

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed (`docs/security.md`, `docs/architecture.md`, `docs/design.md`, `docs/conventions.md` as listed above)
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Self-critique
Hostile-reader pass, 2026-12-11. Folded into the text: (1) "per account" lock would reveal which
addresses exist (only real accounts lock) — counted per address key, unknown addresses included, one
byte-identical lock body (Requirement 10, AC-8); (2) letter-case variants could multiply the attempts
because sign-in is case-sensitive — counted on `email_key` (Definitions, AC-7); (3) a correct password
during the lock would confirm a guess — nothing is verified during a lock (Requirement 9, AC-7); (4)
parallel requests could each pass the count before any failure is stored — at most 5 verifications, a
concurrency criterion (Requirement 11, AC-9); (5) a stolen session could brute-force the current password
through the change form — a wrong current password counts toward the same lock (Requirement 4, AC-3);
(6) a password change that leaves other sessions open is half a change — the 0012 access-version rule now
also covers a password change, and the changing session continues (Requirement 5, AC-1); (7) the forced
change enforced only in the SPA would be bypassable with the token — the server refuses every other
request from a restricted session (Requirement 6, AC-4); (8) "legacy credentials remain?" was a guess —
counted: none can be written since 0013, the local `scorecard_dev` (stale at the 0011 migration) holds
8 of 8 legacy seed users, test fixtures hold none; Requirement 14 repairs Development seed users and
logs a count everywhere else (AC-12); (9) the per-address limit could lock out a whole office behind
one NAT — 20 per minute is far above one person's typing and only sign-in is limited (Q2); behind a
proxy the address must be trusted (Risk); (10) the replaced 0005/0012/0013 tests are named so no other
test is dropped (Constraints); (11) a legacy-writing test helper rule
(`TestCredentialRulesTests.CB1_*`) was missing from that list — added (Constraints); (12) the access-version
bump of Requirement 5 also makes the changing session's own token stale — the session "continues" only if
the change answers with a replacement token for that session (a plan choice, no new sign-in, no new
sign-in-response field; Requirements 5 and 7, AC-1, AC-4). Checked and left as written: a password change bumps the user's
`access_version`, so an Owner's open role or status dialog for that user gets the 0012 conflict (409)
and reloads — rare and harmless; the restricted session cannot read the Karne, so a new user sees no
data until the change (intended); the forced screen asks the initial password again, though just typed
(one rule for every change, and a stolen restricted token alone cannot set a password, Q7).

Decisions on Q1–Q13 (spec gate, 2026-12-11, sadullahcihan; Q1–Q11 and Q13 as recommended, Q12 to the
backlog), folded into the Intent, Requirements and criteria:
- **Q1 Lock.** 5 failed attempts for one address key within 15 minutes → sign-in and password change for
  that key locked 15 minutes from the fifth failure; ends by time only; a success resets the count; a
  wrong current password on Hesabım counts (Definitions, Requirements 4 and 9, AC-3, AC-7).
- **Q2 Both limits.** The per-address-key lock (unknown addresses too) and 20 sign-in requests per minute
  per network address (429, amber) (Requirements 10 and 12, AC-8, AC-10).
- **Q3 Distinct lock message,** byte-identical for unknown, active and deactivated addresses
  (Requirements 9 and 10, AC-8).
- **Q4 No Owner unlock.** The lock ends by time only; Owner unlock is a backlog entry at ship
  (Requirement 9, Constraints).
- **Q5 Password rules.** 10–128 characters, not trimmed, different from the current one, typed twice, no
  composition rule; no breached-password check (backlog entry at ship) (Requirement 3, AC-2).
- **Q6 Other sessions end,** the changing session continues (Requirement 5, AC-1).
- **Q7 Server-enforced restricted session** for the forced change; the initial password is asked again
  (Requirement 6, AC-4, AC-5).
- **Q8 Existing users are not required to change;** only users the Owner adds after ship (Requirement 6,
  AC-5).
- **Q9 Hesabım page** from the top-bar name and avatar (Requirement 1, AC-1).
- **Q10 Legacy check deleted now,** fail closed; Development seed users repaired from the seed password;
  start-up count line everywhere (Requirements 13 and 14, AC-11, AC-12).
- **Q11 Audit** one event per successful change (forced change included); locks are a warning log line,
  not events (Requirement 15, AC-13).
- **Q12 Owner password reset → backlog, not in 0017:** **B-81** "Owner sets a temporary password (forced
  change at next sign-in)", before pilot go-live, severity Medium (Constraints, Out of scope).
- **Q13 One spec,** 17 criteria.

Owner decisions (2026-12-11, sadullahcihan, answered explicitly at the spec gate: recommended answers to
Q1–Q11 and Q13 accepted, Q12 to the backlog as B-81; spec and its mockup
https://claude.ai/artifact/ERXuiiHp458guRaq8PamnK version 1796989484-5454 approved in one decision): Q1–Q13
decided as recorded above. Approved — sadullahcihan, 2026-12-11.

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | |
| Fix rounds | |
| Review findings: real / noise / deferred | |
| Regressions introduced | |
| Bugs escaped to production | |
