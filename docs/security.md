# Security

> Decided at bootstrap 2026-12-06. Baseline rules agents must honor in every plan and review.

## Secrets
- Secrets never enter the repo, specs, prompts, or chat. `.env` is gitignored; provide `.env.example`.
- Agents never print secret values, even when debugging.
- Secrets (DB connection strings, JWT signing key, OAuth client secrets, SMTP credentials) come from
  environment variables or `.env`; never from `appsettings*.json`.

## Input & output
- Every command/query is validated with FluentValidation in the validation pipeline; the domain
  re-checks invariants in `BusinessRules`.
- EF Core parameterizes all queries; raw SQL only with parameters and a written reason (T-2).
- Errors follow `docs/conventions.md` (ProblemDetails); no stack traces, SQL or internals reach users.
- Logs never contain passwords, tokens, full e-mail addresses or contact details of customers.
- **Excel import:** `.xlsx` only, ≤ 5 MB; macro-enabled files (`.xlsm`) rejected; formula cells
  are read as their cached values, never evaluated; whole file in one transaction (T-5).
- **Export (if added):** cells starting with `=`, `+`, `-`, `@` are escaped (CSV/formula injection).
- Personal data (customer contacts, user e-mails) stays tenant-isolated. Legal KVKK duties
  (privacy notice, erasure) are tracked in `specs/backlog.md`.

## AuthN / AuthZ
- Authentication: nArchitecture `Core.Security` — e-mail + password, Google and Microsoft external login.
  - Access token: JWT, 15-minute lifetime, held in memory by the SPA (never `localStorage`).
  - Refresh token: `httpOnly; Secure; SameSite=Strict` cookie, rotated on every use; reuse of a
    rotated token revokes the whole token family.
  - Passwords (spec 0013): PBKDF2-HMAC-SHA512, 220,000 iterations (OWASP Password Storage Cheat Sheet, checked
    2026-12-08), 128-bit random salt, 256-bit key, stored in the ASP.NET Core Identity V3 format (self-describing:
    marker, algorithm, iteration count, salt length); the one setting is `PasswordHashing.CurrentIterationCount`.
    Verification compares in fixed time. A current-format credential at a lower cost is rehashed on the next
    successful sign-in (atomically; a failed save never fails the sign-in). Spec 0017 removed the single-pass
    HMAC-SHA512 check: a stored credential in that format (or any malformed one) never signs in, is not upgraded,
    counts as a failed attempt, and a wrong password costs every user the same one verification as an unknown
    address. In Development only, the seeder replaces a seed user's non-current credential from the seed password;
    every environment logs at start-up "{Count} user credentials are not in the current format" (a count only).
    Rules (client and server): 10–128 characters, never trimmed, no composition rule. Nothing about a credential
    is ever returned or logged, and no log line carries a full e-mail address.
  - **Sign-in lock (spec 0017):** failed attempts are counted per address key (SHA-256 of `email_key`, table
    `sign_in_throttles`, one row per key, also for unknown addresses). The fifth failure within 15 minutes locks the
    key for 15 minutes: 429 `{code: "SIGN_IN_LOCKED"}`, byte-identical for unknown, active and deactivated
    addresses, never a remaining count; during the lock no password is verified. A slot is reserved before the
    verification under an `xmin` check with bounded retries (fails closed), so parallel attempts verify at most 5
    times. Success or a password change resets the count; a lock ends by time (or by an Owner's password reset of that
    user, spec 0019), survives a restart and does not end open sessions. A lock is one warning log line (user id when known, never the e-mail); not an event.
  - **Per-address rate limit (spec 0017):** more than 20 sign-in requests per minute from one client address get
    429 `{code: "RATE_LIMITED"}` before any verification or count; only `POST /api/auth/login` is limited. The window
    is in memory (a restart resets it; several instances would count separately — acceptable until deployment is
    decided). The client address is the socket address; `X-Forwarded-*` is honoured only from proxies listed in
    `Network:TrustedProxies` (empty by default, so nothing is trusted). Idle addresses are swept at most once per minute, and only
    above 10,000 tracked addresses (no per-request scan; a request racing a sweep counts on a fresh entry). The key
    is the full address: an IPv6 client usually controls a whole /64 and can rotate through it, so for IPv6 this limit
    is weak per host — the per-address-key lock still caps guesses per e-mail. Keying IPv6 by its /64 is a deployment-
    time decision (review R-5).
  - **Password change (spec 0017):** `PUT /api/me/password` changes the caller's own password only (user and
    organization from the session; ids in body, query or header are ignored), for every role. The current password is
    verified under the address-key lock (a wrong one counts as a failure). The new credential, `AccessVersion + 1`
    (every other session ends on its next request) and one `PasswordChanged` / `InitialPasswordSet` event (no secret)
    are one save; the answer is a replacement token with a fresh 15-minute lifetime for the changing session.
  - **Forced change (spec 0017):** a user added by the Owner carries `password_change_required`. Its session is
    restricted: every mediator request other than those marked `IAllowedDuringPasswordChange` (`GetMe`,
    `ChangeOwnPassword`) is 403 `{code: "PASSWORD_CHANGE_REQUIRED"}` with no data, checked in `AuthorizationBehavior`
    from the per-request session read. Users that existed when spec 0017 shipped are not required to change.
  - **Owner password reset (spec 0019):** `POST /api/organization/users/{id}/password-reset` (Owner only, never the caller's
    own account, never a deactivated user) sets a temporary password: new credential, `password_change_required`,
    `AccessVersion + 1` (every session of the user ends, restricted ones too) and one `PasswordReset` event (no payload,
    no secret) in one transaction under the organization lock; the temporary password is never returned or logged. The
    address key's count and lock are cleared **after the commit** (`IAfterCommitActions`, run by `TransactionBehavior`
    once the scope was disposed without error; a failing clear is logged with no address and does not fail the reset).
    Validation (10–128, not trimmed) runs before the handler, so a bad password answers 400 before a stale version 409.
- Authorization: `ISecuredRequest` roles in the mediator pipeline, **default deny** — a request without
  a declared role list does not run.

  | Role | May |
  |---|---|
  | `Owner` | Everything, including targets, organization settings and the same job writes as Finance |
  | `Sales` | Customers, quotes, revisions, quote → job conversion; reads only the jobs of quotes it is responsible for and the expenses linked to those jobs |
  | `Finance` | Jobs: plan, invoices, collections, cancellations, payment term; expenses and expense categories (`RoleSets.ExpenseWriters`: Owner, Finance) |
  | `Viewer` | Read only — no write of any kind, except changing its own password (spec 0017; `DefaultDenyTests` names that one exception) |

  The Karne (spec 0015): every role reads it, but Gelir − gider goes to an allow-list (`RoleSets.CashFlowReaders`: Owner, Finance, Viewer); Sales gets `cashFlow: null` (its figures are never computed or sent) and Geciken tahsilat for its own jobs only.

  Targets (spec 0016): the Owner writes (`RoleSets.TargetWriters`); Finance and Viewer read Hedefler and get the Karne's target band (`RoleSets.TargetReaders`, an allow-list separate from `CashFlowReaders`); Sales gets 403 on `/api/targets`, `target: null` on the Karne and no target query runs for it. A write by Sales, Finance or Viewer is 403 and writes nothing. The target history is append-only (event log trigger and DbContext guard) and keeps the actor's name after a deactivation.

- Tenant: `OrganizationId` only from the token; global query filter; another tenant's resource → 404
  (`docs/architecture.md`, Multi-tenancy).
- Required tests: a `Viewer` write gets 403; a cross-tenant read/write gets 404 (`docs/testing.md`).

### User administration and sessions (spec 0012)
- Only the Owner adds users, changes roles, deactivates and reactivates. A role or status change adds 1 to the user's `access_version`; every request is checked against it, so older tokens end on the next request (401), also after a reactivation.
- A deactivated user's sign-in fails with the same body as a wrong password, after the one password verification; no credential upgrade is written for that user.
- An e-mail is unique across organizations, compared by `email_key` (trimmed, invariant lower-case). The organization always has at least one active Owner; user changes of one organization are serialized by an advisory lock.
- Events of user changes never carry an e-mail address, password, hash or salt. The initial password is hashed with the current hasher and never returned or logged.

## Dependencies
- Allowed licenses: MIT, Apache-2.0, BSD. Anything else (commercial, copyleft) needs an ADR — this
  excludes MediatR ≥ 13, AutoMapper ≥ 14 and commercial EPPlus (none are used; ADR 0001).
- Every new package is named with its reason in the plan's file list; the human approves it with the plan.
- Prefer maintained packages with recent releases; versions are pinned exactly (T-8).
- `scripts/check` (full profile) runs a dependency audit: `dotnet list package --vulnerable
  --include-transitive` and `npm audit --audit-level=high`; a finding is red.
- Runtime: only a supported .NET runtime in production (ADR 0001).

## Review lens
Security is a mandatory dimension of every independent review (see `prompts/review.md`), not a
separate afterthought phase.
