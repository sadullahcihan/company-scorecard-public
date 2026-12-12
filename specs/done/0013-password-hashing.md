# Spec 0013 — Password hashing: a real KDF with rehash-on-login (mini)

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0013-plan.md`
- Self-critique: done
- Source: B-9 (`specs/backlog.md`; from spec 0005, BUILD report T1; `docs/conventions.md` T-12) — owner approved the start on 2026-12-08
- Design: none — no user interface change
- Supersedes: none — no acceptance criterion of a shipped spec changes (0005 names no hashing
  algorithm in its criteria; the rule being replaced is `docs/security.md` "Passwords" and
  `docs/conventions.md` T-12, both updated at build)

## Triage
- (a) Bug? **No.** Today's single HMAC-SHA512 pass with a non-constant-time compare is what was
  agreed: `docs/security.md` (AuthN / AuthZ, "Passwords") mandates `NArchitecture.Core.Security`
  hashing until a hashing spec, and B-9 deferred the switch (user, 2026-12-06).
- (b) Behavior test: **yes** — new criteria are needed (how passwords are stored, how old ones are
  upgraded, what sign-in may and may not reveal).
- (c) Blast radius: **yes** — sign-in, the Development seeder and the integration-test fixtures all
  share the hashing code, and the stored user credential is shared by every request that signs in.
- Verdict: **CHANGE lane** (mini-spec → plan → build → review → verify → ship).
- Order: spec 0011 recorded the owner's decision that B-9 is done before 0012 Kullanıcılar (user
  management). 0013 is that step, standalone, so 0012 creates accounts on the new hashing only.

## Intent
Passwords are stored today with one fast hashing pass: if the user table ever leaked, common
passwords could be guessed at billions of tries per second. Before the pilot goes live and before
0012 adds user management, passwords are stored with a slow, salted, versioned password hash, and
every existing password is upgraded silently the next time its owner signs in. Users notice nothing:
sign-in looks and answers exactly as today.

- User experience: none — no user interface change; the sign-in page, its messages and states are
  those of spec 0005.
- Sensitive area: Authentication — proposed, not yet in `docs/domain.md` (Q2).

## Changed behavior
<!-- Terms: "credential" = what is stored for a user's password. "Legacy credential" = the current
NArchitecture.Core.Security HMAC-SHA512 hash + salt. "Current parameters" = the KDF and cost
decided in Q1 (recommended: PBKDF2-HMAC-SHA512, 210,000 iterations, 128-bit salt, 256-bit key). -->
- [x] CB-1 — **New format, only.** Every credential written from now on — Development seed users,
  integration-test users, and every upgrade of CB-3 — uses the current parameters, carries a
  version/format marker that identifies the algorithm and its cost (iteration count), and has its own
  random salt of at least 128 bits. Observable: a stored credential decodes to the marker, the
  algorithm, the iteration count 220,000, a 16-byte salt and a 32-byte key; two users with the same
  password get different stored credentials; no code path outside the legacy check of CB-3 still
  creates the legacy format (a test or architecture rule names the one allowed reference).
- [x] CB-2 — **Verification.** The right password verifies; a wrong one fails — including one that
  differs only in its last character, an empty string, the password with trailing whitespace, and a
  stored key altered only in its first byte or only in its last byte. The derived key is compared in
  constant time (a fixed-time comparison of the full key, no early exit). Observable: unit tests for
  each case; the comparison routine is named in the plan and checked by review.
- [x] CB-3 — **Upgrade on sign-in.** A user whose credential is legacy, or is the new format at a
  lower cost than the current parameters (proved with a stored credential at 100,000 iterations),
  signs in with the right password and gets exactly today's success response; afterwards the stored
  credential is in the new format at the current parameters and the same password signs in again.
  A wrong password for such a user gets the generic 401 and leaves the stored credential byte for byte
  unchanged. A user already at the current parameters is not rewritten on sign-in. Works for every
  role, Viewer included (see Self-critique decisions, 2).
- [x] CB-4 — **Upgrade is atomic.** The upgrade stores the whole new credential or nothing: after
  any sign-in the stored credential is either the complete old one or the complete new one, never a
  mix (e.g. a new hash with the old salt). If the upgrade cannot be stored, sign-in still succeeds,
  the old credential stays valid, the next sign-in tries again, and a warning without any credential
  data is logged (Q3). Two simultaneous sign-ins of the same legacy user both succeed and leave one
  valid new-format credential. Observable: integration tests with a failing save and with two
  parallel sign-ins.
- [x] CB-5 — **Failures look the same.** Unknown e-mail, wrong e-mail letter case, wrong password
  for a new-format user and wrong password for a legacy user return the same 401 ProblemDetails,
  byte-identical bodies, no token (0005 AC-2). An unknown e-mail costs one verification at the current
  parameters, the same work as a wrong password for a new-format user. Observable: the AC-2
  integration test extended with the legacy case; a unit test shows the unknown-e-mail path runs
  exactly one verification at the current parameters. (A wrong password for a legacy user is cheaper
  until that user's first successful sign-in — accepted, see Self-critique decisions, 3.)
- [x] CB-6 — **No credential data leaves the server.** No API response (sign-in, `me`, any user
  data) and no log line written during sign-in — success, failure, upgrade or failed upgrade —
  contains the password, a hash, a salt, or a credential in any encoding (raw, hex, Base64).
  Observable: an integration test captures the responses and the log output of those four cases and
  searches them for the password and for the hex and Base64 forms of the stored hash and salt.
- [x] CB-7 — **Existing rows survive.** If storing the new format needs a schema change (e.g. the
  credential column's type, length or the salt column's role), it is one migration that keeps every
  existing user row — id, e-mail, name, role, organization and the legacy credential — and every
  legacy user can sign in after it (and is upgraded by CB-3). Observable: a migration test on a
  database holding legacy users: row count and those fields unchanged after migrating, then a legacy
  user signs in. If no schema change is needed, the plan says so and this criterion is proved by the
  same legacy sign-in test on the migrated test database.

## Preserved behavior
<!-- Observed at main 7a31b68: sign-in (LoginCommand), the dummy-credential check for unknown e-mails,
the Development seeder (adds only missing users), the integration fixtures. There is no refresh token,
logout endpoint, lockout or rate limiter in the code today (spec 0005 put them in a later auth spec),
so there is nothing of them to preserve and this spec adds none of them (Q5). -->
- [x] PB-1 — **Sign-in success (0005 AC-1).** An Owner and a Viewer of a seeded organization sign in
  with the right e-mail and password and get a token valid for 15 minutes carrying their organization
  and role; the response has the same fields as today (`accessToken`, `expiresAt`) and nothing more.
  Observable: `AC1_*` and `AC2_SuccessfulSignIn_ReturnsTokenValidForFifteenMinutes` green, unchanged.
- [x] PB-2 — **Sign-in failure (0005 AC-2).** Unknown e-mail, wrong password and wrong e-mail letter
  case keep returning the same generic 401 ProblemDetails; the e-mail is still matched exactly
  (case-sensitive); the sign-in page shows "E-posta veya şifre hatalı." as today. Observable:
  `AC2_UnknownEmail_WrongPassword_WrongCase_SameProblem` and the Login.test AC2_* tests green, their
  assertions not weakened.
- [x] PB-3 — **Session (0005 AC-3).** No token, a tampered token or an expired token gets 401; sign-out
  and a page reload return to sign-in with no token in browser storage. Observable: the AC-3 tests
  green, unchanged.
- [x] PB-4 — **Tenancy and roles (0005 AC-4, AC-5).** Sign-in still reads one user by exact e-mail
  outside the tenant filter and nothing else; the upgrade writes only the signing-in user's own
  credential and no other column or row; cross-tenant access stays 404, Viewer business writes stay
  403, default deny stays. Observable: a test that an upgrade changes exactly one row and one
  credential (other users' credentials, including another organization's, byte-identical); the
  AC-4/AC-5 tests green, unchanged.
- [x] PB-5 — **Seed rules (0005 AC-9).** Seed passwords come from the environment; one under 10
  characters (or a placeholder) stops Development start-up with the same clear message; the seeder
  still adds only missing users and does not rewrite existing ones (they upgrade at sign-in, CB-3);
  no secret is committed. Observable: the AC-9 seed tests green, unchanged.

## Out of scope
- Password reset, password change by the user, password policy changes (minimum length stays 10,
  no new composition rules), breached-password checks.
- MFA, account lockout, login rate limiting, refresh tokens, Google/Microsoft sign-in (Q5).
- User management — adding users, initial passwords, role change, deactivate: spec 0012 Kullanıcılar.
- Removing the legacy check once no legacy credential remains (Q4: a later cleanup, backlog entry).
- A pepper / server-side secret mixed into the hash, and hardware-backed key storage.
- Size: 7 changed + 5 preserved criteria for one capability ("store passwords safely"); no split
  proposed.

## Recommendation — which KDF (proposal rule; owner decides in Q1)
**Recommended: PBKDF2-HMAC-SHA512, 210,000 iterations, 128-bit random salt, 256-bit derived key,
stored in the ASP.NET Core Identity `PasswordHasher<T>` version-3 format** (`IterationCount` set to
210,000; its default is 100,000).
- 210,000 is the OWASP Password Storage Cheat Sheet figure for PBKDF2-HMAC-SHA512 (re-check the
  cheat sheet at PLAN and use its number if it has moved).
- The V3 format is self-describing (format marker, algorithm, iteration count, salt length, salt,
  key), so raising the cost later is a configuration change plus the same rehash-on-login (CB-3).
- Its verification already compares in fixed time and reports "correct, but rehash needed" for a
  lower cost — exactly CB-2 and CB-3.
- Microsoft-maintained, MIT-licensed (`Microsoft.Extensions.Identity.Core`, part of the ASP.NET Core
  shared framework), FIPS-friendly; no third-party code in the authentication path. The plan names
  the package or framework reference and its pinned version (T-8, `docs/security.md` Dependencies).
- Cost: roughly 0.1–0.2 s of CPU per sign-in; acceptable for this app's sign-in volume.

**Alternative: Argon2id** (OWASP minimum: 19 MiB memory, 2 iterations, parallelism 1). Memory-hard,
so stronger against GPU/ASIC guessing — the better algorithm on paper. Against it here: .NET has no
built-in Argon2, so it needs a third-party package (e.g. Konscious.Security.Cryptography.Argon2, MIT,
or Isopoh.Cryptography.Argon2) in the most sensitive code path, its own versioned format, and 19 MiB
per concurrent sign-in on the server. Kept as Q1's alternative.

## Notes for build (not changed now)
- `docs/security.md`, AuthN / AuthZ, "Passwords": replace "`NArchitecture.Core.Security` hashing"
  with the KDF and parameters decided in Q1, the versioned format, constant-time verification and
  rehash-on-login; keep "minimum length 10". The same bullet says login and refresh are rate-limited
  — not true in code today (Q5); the build corrects or flags it as decided there.
- `docs/conventions.md` T-12: mark it resolved by spec 0013 and replace it with the trap that stays:
  legacy credentials are still accepted (and upgraded) until the cleanup of Q4; nothing may write
  the legacy format.
- `docs/domain.md` Sensitive areas: add "Authentication" if Q2 is accepted.
- `specs/backlog.md`: B-9 closed at ship; new entries for the legacy-check removal (Q4) and, if Q5
  says so, login rate limiting / lockout.

## Open questions (owner) — each with the Analyst's recommendation
- **Q1 — Algorithm and cost.** Recommend PBKDF2-HMAC-SHA512 at 210,000 iterations, 128-bit salt,
  256-bit key, in the ASP.NET Core Identity V3 format (see Recommendation). Rationale: meets OWASP
  guidance, built and maintained by Microsoft, self-describing for future upgrades, fixed-time
  compare and rehash signal included, no third-party code in authentication. Alternative: Argon2id
  (19 MiB, t=2, p=1) — stronger against GPU guessing but needs a third-party package and its own format.
- **Q2 — Treat this as a sensitive area.** Recommend adding "Authentication" to the sensitive areas in
  `docs/domain.md` (0011 already calls it that) and running 0013 as sensitive: no one-pass
  review, a review after every fix round, and deliberate-break evidence for CB-2, CB-3 and CB-5 (e.g.
  a non-constant-time or always-true compare turns tests red). Rationale: a mistake here locks every
  user out or lets anyone in, and 0012 builds on it. Alternative: keep the list as is and run 0013 as
  an ordinary CHANGE-lane spec (faster, less evidence).
- **Q3 — If the upgrade cannot be saved.** Recommend: sign-in still succeeds, the old credential
  stays valid, the next sign-in retries, a warning without credential data is logged (CB-4).
  Rationale: the user typed the right password; refusing sign-in for a background upgrade would turn
  a database hiccup into a lock-out. Alternative: fail the sign-in with the generic server error
  ("Giriş — Sunucu hatası"), which guarantees no successful sign-in leaves a weak hash behind.
- **Q4 — How long legacy credentials are accepted.** Recommend: accept and upgrade them (CB-3) with no
  deadline in this spec, and add a backlog entry to remove the legacy check once no legacy credential
  remains (checked by a count, before pilot go-live). Rationale: the pilot is not live, so legacy
  credentials exist only in Development and demo databases; upgrading keeps them working with no
  reset. Alternative: no legacy support at all — reset the Development/demo databases and re-seed
  (simpler code, but every existing environment must be rebuilt and the upgrade path, needed again
  for any future cost raise, would be untested).
- **Q5 — Rate limiting and lockout stay out.** `docs/security.md` says login and refresh are
  rate-limited, but the code has no rate limiter, refresh token or lockout (spec 0005 deferred them to
  an auth spec). Recommend: keep them out of 0013, fix the `docs/security.md` sentence at build to say
  they are not yet in place, and add a backlog entry "login rate limiting and lockout, before pilot
  go-live". Rationale: one capability per spec; a slower hash already makes online guessing costlier,
  but it is not a rate limit. Alternative: add login rate limiting to 0013 (a second capability,
  about 3 more criteria).

## Self-critique decisions (proposed — confirmed with the questions at the spec gate)
1. "Current parameters" are one setting used by sign-in, the dummy check, the seeder and the test
   fixtures; tests run at the production cost too (no test-only weakening). If the full check slows
   noticeably, the plan may propose a lower test cost only together with a test proving the
   production setting is 220,000.
2. The upgrade of CB-3 is a system update of the signing-in user's own credential, not a business
   write: it is allowed for a Viewer, it is not an `ISecuredRequest` write, and it writes no EventLog
   entry (EventLog records business history).
3. Timing: a wrong password for a legacy user is checked by the old fast hash, so it answers faster
   than other failures until that user's first successful sign-in. Accepted for the transition (Q4);
   the response body is still identical (CB-5).
4. The schema choice (one self-describing credential value, what happens to the salt column) is the
   plan's; the spec only requires CB-1, CB-4 and CB-7.

## Definition of Done
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Criterion ↔ evidence table complete for CB-* **and** PB-* (UI: before/after screenshots, agent-captured, judged at SHIP)
- [x] Spec moved to `specs/done/` (immutable there)

Owner decisions (2026-12-08 20:53 +03:00, sadullahcihan: "13/14 onaylıyorum", all as recommended): Q1 PBKDF2-HMAC-SHA512, 210,000 iterations, 128-bit salt, 256-bit key, ASP.NET Core Identity PasswordHasher V3 format; Q2 Authentication is a sensitive area (added to docs/domain.md at build; no one-pass review, re-review every fix round, deliberate breaks for CB-2, CB-3, CB-5); Q3 a failed upgrade save does not fail the sign-in, the next sign-in retries; Q4 legacy credentials accepted and upgraded with no deadline, a backlog entry removes the legacy check before pilot go-live; Q5 rate limiting and lockout stay out, docs/security.md corrected at build and a backlog entry added. The self-critique decisions are confirmed as proposed.

Spec change at PLAN (R-08, 2026-12-08 22:23 +03:00, sadullahcihan ("Onaylandı ve Plan onaylarını yaz")): the OWASP Password Storage Cheat Sheet checked on 2026-12-08 lists PBKDF2-HMAC-SHA512 at 220,000 iterations, so CB-1 and the production setting use 220,000 (was 210,000 in Q1); everything else in Q1 stands.
