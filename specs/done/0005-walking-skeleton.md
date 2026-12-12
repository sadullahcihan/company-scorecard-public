# Spec 0005 — Walking skeleton: sign-in, app shell, tenant isolation

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0005-plan.md`
- Self-critique: done

## Intent
Before the first business feature, the team wants proof that the chosen stack — nArchitecture with
`NArchitecture.Core.*` 2.0 on .NET 10, PostgreSQL 17, React 19 — works end to end in this repository
(ADR 0001 asks for exactly this proof). Success: a user of a seeded organization signs in with e-mail
and password, sees the app shell of the brief's visual language and an empty scorecard showing their
organization and role as the API reports them; one organization never sees another's data, proven by
automated tests; the layer rules are guarded by architecture tests; and `./scripts/check` runs real
steps, green locally and in CI. Not done: business screens (quotes, jobs, expenses, targets),
refresh tokens, Google/Microsoft sign-in, rate limiting, Excel import, a customer screen.

Clarify decisions (2026-12-06, owner): (1) sign-in with e-mail + password and a 15-minute access
token held in memory; refresh, external sign-in and rate limiting go to an auth spec; (2) tenant
isolation is proven in the back end on the Customer entity with two organizations; no customer
screen; (3) Development seeds two demo organizations, each with an Owner and a Viewer, passwords from
the environment; (4) CI runs the full check with a PostgreSQL 17 service; (5) one spec, built as two
parallel tracks (back end, front end) per the worktree override; (6) one mockup for sign-in and the
shell, the other menu items shown as "coming soon".

Self-critique decisions (2026-12-06, owner): e-mail addresses are matched exactly, **case-sensitive**
(`Selim@…` and `selim@…` are different users — owner's decision, against the agent's
recommendation to normalize); a page reload ends the session (accepted until the auth spec); after a
401 the SPA goes to sign-in without remembering the page; seed passwords obey the 10-character
minimum or Development start-up fails with a clear message; a long organization name is truncated
with "…" and shows in full on hover/focus.

## Requirements
1. A user signs in with e-mail and password. Success gives an access token valid for 15 minutes that
   carries the user's organization and role; the SPA keeps it in memory only. The e-mail is matched
   exactly as stored, case-sensitive.
2. A failed sign-in (unknown e-mail or wrong password) gives one generic message and no token; the
   response does not reveal which part was wrong.
3. Every API request except sign-in needs a valid token; without one, or with an expired one, it is
   refused and the SPA returns to sign-in with a "session ended" notice.
4. The current organization comes only from the token. Every tenant-owned record is visible and
   changeable only within its organization; another organization's record behaves as if it does not
   exist (not found), including when its id is guessed.
5. Every request declares the roles allowed to run it; a request without a declaration does not run
   (default deny). A Viewer can read but never write.
6. The scorecard page shows the user's organization name, role, time zone and currency as returned
   by the API, and an empty state ("no data yet"); the front end computes nothing. A long
   organization name is truncated with "…" and shown in full on hover and focus.
7. Settings is open to the Owner only (a "coming soon" placeholder in this spec); other roles see a
   "no permission" page. Other menu items are visible, marked "coming soon", and not navigable.
8. Sign-out discards the token and returns to sign-in.
9. The layer rules of `docs/architecture.md` (Forbidden dependencies 1–4 and 6) are checked
   automatically and fail when broken.
10. `./scripts/check` runs build, format, unit and architecture tests, front-end lint, type check,
    tests and build, integration tests against PostgreSQL, and the dependency audit — locally and in
    CI.
11. Development data: two demo organizations ("Boreas Mühendislik A.Ş." and a second one), each with
    an Owner and a Viewer and a few customers; seeded only in Development; no password in the repo; a
    seed password shorter than 10 characters stops Development start-up with a clear message.
12. Errors reach the user as ProblemDetails with a plain message; no stack trace, SQL or internals.

## User experience
- **Flow:** open the app → sign-in → (success) app shell with the scorecard → menu (Settings or a
  "coming soon" item) → sign-out → sign-in. Token expiry or a page reload → sign-in with "session ended".
- **States:**
  - Sign-in: empty · loading · invalid credentials · server error · session ended.
  - Scorecard: loading · empty (success; Owner and Viewer) · error.
  - Settings: no permission (non-Owner) · coming soon (Owner).
- **Design reference:** https://claude.ai/artifact/Hkj3KKo1PXyz8oEhWVJZCw — version 1796563817-cbaf
  (visual language 1796558008-b9cf; v2 = v1 with WCAG AA contrast and 44px targets, owner 2026-12-06). Tabs: Giriş — Boş, Yükleniyor, Hatalı bilgi, Sunucu hatası,
  Oturum sona erdi · Karne — Yükleniyor, Boş (başarılı), Boş — Görüntüleyici, Hata · Ayarlar — Yetki
  yok, Yakında (Owner).
- **Accessibility:** keyboard path e-mail → password → sign-in, Enter submits, focus moves to the
  error message; every input labelled; visible focus ring; WCAG AA contrast; "coming soon" menu items
  are focusable and announced as unavailable; 44px targets.

## Constraints & out of scope
- Sensitive area: Tenant isolation · Authorization (`docs/domain.md`) — every fix round re-reviewed;
  every isolation/authorization criterion proven red by one deliberate break; ship stops for the owner.
- Stack fixed by ADR 0001 (Core 2.0 packages pinned exactly, T-8); a Core 2.0 package failing on
  .NET 10 or Npgsql is R-13 (fallback named in ADR 0001).
- Conventions: ProblemDetails, TimeProvider, `Europe/Istanbul` default, decimal money (no money logic
  in this spec), English code / Turkish UI text.
- A page reload ends the session in this spec (token in memory, no refresh) — accepted until the
  auth spec.
- Out of scope: refresh token and rotation, Google/Microsoft sign-in, rate limiting, password reset,
  user management, organization settings, any business screen or entity beyond Organization, User and
  Customer, Excel import, background jobs, deployment.
- Split: proposed back end / front end specs — kept as one with two parallel tracks (owner, 2026-12-06).

## Acceptance criteria
- [x] AC-1 — An Owner of a seeded organization signs in with correct e-mail and password and lands on the scorecard showing their organization name, role, time zone and currency from the API (mockup: Karne — Boş (başarılı)); a Viewer sees the same page with the Viewer role (Karne — Boş — Görüntüleyici).
- [x] AC-2 — Unknown e-mail, wrong password and the right e-mail in a different letter case all return the same generic 401 ProblemDetails and no token; the sign-in page shows "E-posta veya şifre hatalı." (Giriş — Hatalı bilgi); a server or network failure shows Giriş — Sunucu hatası; the in-flight request shows Giriş — Yükleniyor.
- [x] AC-3 — A request without a token, with a tampered token or with a token past its 15-minute lifetime gets 401; the SPA then shows Giriş — Oturum sona erdi; sign-out and a page reload return to Giriş — Boş / Oturum sona erdi without a token in localStorage or sessionStorage.
- [x] AC-4 — With two organizations A and B: a user of A listing customers gets only A's; reading, updating or deleting a customer of B by its id gets 404; an OrganizationId supplied in a body or query is ignored. (Tenant isolation — proven red by removing the query filter once.)
- [x] AC-5 — A Viewer's write request gets 403; a request type without a declared role list is refused (default deny) — asserted by a test over all request types. (Authorization — proven red by one deliberate break.)
- [x] AC-6 — A non-Owner opening Settings sees Ayarlar — Yetki yok; an Owner sees Ayarlar — Yakında; "coming soon" menu items are not navigable and are announced as unavailable.
- [x] AC-7 — The scorecard shows Karne — Yükleniyor while loading and Karne — Hata (with retry) when the API fails; errors carry no technical detail.
- [x] AC-8 — Architecture tests assert Forbidden dependencies 1–4 and 6 of `docs/architecture.md`; each turns red when a violation is introduced on purpose.
- [x] AC-9 — `./scripts/check` (full) runs every step listed in `scripts/check.conf` and is green locally and in CI (with PostgreSQL 17); the residue test is clean for both profiles; development seed data comes from the environment, a seed password under 10 characters stops start-up with a clear message, and no secret is committed.
- [x] AC-10 — UI states match the approved mockup tabs by the VERIFY checklist (`workflows/project-overrides.md`), including the keyboard path, labels, focus ring and WCAG AA contrast.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Evidence (VERIFY, independent QA subagent: verify round 1 after review round 3, verify round 2 after review round 4)
CHECK GREEN (full, 10 steps, 136 s) @5d4d911 · CI run 47683243097 success @c457508 (check with PostgreSQL 17, doctor, extension) · later commits touch specs/ only (rule 6) · RESIDUE CLEAN (full + fast) at BUILD, fast in fix rounds; check.conf unchanged since 37fe201.
| Criterion | Evidence | Status |
|---|---|---|
| AC-1 | `AC1_OwnerAndViewer_SeeOwnOrganizationAndRole`, `AC1_OtherOrganizationsOwner_SeesTheirOwnOrganization`; Karne.test AC1_* (owner, viewer, long name truncation); Login.test `AC1_success_sends_email_exactly_as_typed_stores_token_and_lands_on_karne`; S-7, S-8 | PASS |
| AC-2 | `AC2_UnknownEmail_WrongPassword_WrongCase_SameProblem` (byte-identical 401 bodies), `AC2_SuccessfulSignIn_ReturnsTokenValidForFifteenMinutes`; Login.test AC2_* (invalid, 5xx, network, loading); S-2, S-3, S-4 | PASS |
| AC-3 | `AC3_MissingTamperedExpiredToken_Gets401` (fake clock 14:59 → 200, 15:00 → 401), `AC3_TokenSignedWithAnotherKey_Gets401`, `AC3_UnsignedAlgNoneToken_Gets401`; Session.test (expiry timer, 401 → notice, no web storage, sign-out, `AC3_a_page_reload_of_a_signed_in_page_shows_session_ended`, first-visit and sign-in-reload cases); S-5, S-13 (storage 0/0), S-14 | PASS |
| AC-4 | `AC4_CrossTenant_ListReadUpdateDelete`, `AC4_OrganizationIdInBodyOrQuery_IsIgnored`, `AC4_OrganizationIdInPutBody_IsIgnored`, unit TenantIsolationTests; deliberate break (query filter removed) → 4 unit + 2 integration red (builder and QA) | PASS |
| AC-5 | `AC5_ViewerWrite_Gets403` (POST/PUT/DELETE, data unchanged), `AC5_ViewerInvalidWrite_Gets403NotValidationError`, `AC5_EveryRequest_DeclaresRoles` over all request types; deliberate breaks (role check, default deny, ISecuredRequest removed) → red | PASS |
| AC-6 | Settings.test (Owner Yakında; Viewer/Sales/Finance Yetki yok; API 403), Nav.test (yakında items focusable, aria-disabled, not navigable); S-10, S-11 | PASS |
| AC-7 | Karne.test AC7_* (loading, 5xx/network error with retry); `AC7_ServerError_IsPlainProblemDetails` and the malformed-body, non-numeric/huge pageIndex, 415/405/404 problem tests; S-6, S-9 | PASS |
| AC-8 | LayerDependencyTests Rule1–Rule4, PipelineOrderTests Rule6; each rule broken on purpose → its test red (builder and QA) | PASS |
| AC-9 | full green locally and in CI with PostgreSQL 17; residue clean; `AC9_ShortSeedPassword_FailsStartup`, `AC9_PlaceholderSeedPassword_FailsStartup`, `AC9_PlaceholderJwtKey_FailsStartup`; only `.env.example` tracked; CI uses throw-away values | PASS |
| AC-10 | S-1…S-14 vs mockup v2 tabs by the 5-item checklist (verify rounds 1–2); `AC10_page_subtitle_meets_WCAG_AA_on_the_canvas`; accepted AA deviations from mockup v2: `.psub` #475569, dark-card #94a3b8/#cbd5e1 (V-2, V-4); no name in the top bar while `/api/me` loads or fails (V-3). Gallery https://claude.ai/artifact/Ro4gq3k7mHjZKL9UoWhGYJ version 1796580607-f2ec. S-1…S-14 agent-captured, judged by sadullahcihan at SHIP, 2026-12-06 | PASS |

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 1 (mockup v2 for WCAG AA, R-08) |
| Fix rounds | 3 |
| Review findings: real / noise / deferred | 9 / 2 / 4 (B-11…B-14) |
| Regressions introduced | 0 |
| Bugs escaped to production | n/a (not deployed) |
