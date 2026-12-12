# Conventions

> Decided at bootstrap 2026-12-06. Every rule is enforced by tooling (preferred) or checked in review.

## Language
- Chat language (interviews, sessions): Turkish
- Document language (docs/, specs, plans, ADRs, review and verify reports): English
- Always English (protocol, not prose): ANEW core files, template headings and field labels,
  `Status:` values (Draft / Approved / In progress / Shipped), `Approved by / on:`, `Source:`.
- Code identifiers, branch names, commit messages: English. Domain terms use the English column of
  `docs/domain.md` (brief §10 glossary).
- UI text (labels, messages, status names shown to users): Turkish (the pilot is a Turkish SME).
- Visual language (colours, type, layout patterns, states): `docs/design.md`; UI mockups follow it.
- Agent messages (handoff summaries, refusals, `Next:` lines): chat language; command names, file
  paths and protocol fields verbatim.

## Language & framework versions
- .NET SDK 10.0.x pinned in `global.json` (`rollForward: latestFeature`); all projects `net10.0`
  (ADR 0001). C# with `Nullable` and `ImplicitUsings` enabled; warnings as errors.
- nArchitecture layout; `NArchitecture.Core.*` 2.0.x (incl. `NArchitecture.Core.Mediator`), Mapperly,
  FluentValidation 12.x, EF Core 10 + Npgsql — exact versions pinned in `Directory.Packages.props`
  (central package management). No floating versions.
- PostgreSQL 17.
- Node ≥ 24, React 19, TypeScript (strict), Vite; exact versions in `frontend/package.json`
  with `package-lock.json` committed.

## Naming
- C#: nArchitecture conventions — `CreateQuoteCommand`/`CreateQuoteCommandHandler`,
  `GetListQuoteQuery`, `QuoteBusinessRules`, `QuotesMessages`; one feature folder per aggregate.
- Database: `snake_case` tables and columns (`UseSnakeCaseNames()` in Persistence, no package — spec 0005 A-2).
- TypeScript: `camelCase` values, `PascalCase` components and types; one component per file.
- API: JSON `camelCase`; enums serialized as their English string names (`"WON"`).
- Status enums are English (BR-2, BR-6, BR-8); Turkish names exist only in the UI.
- Ids: `TKF-YYYY-NNN` (quote) and `IS-NNN` (job) stored ASCII; the UI shows `İŞ-NNN`.
- Tests: `<AcId>_<behavior>` when a test proves an acceptance criterion, e.g. `AC3_rejects_line_total_mismatch`.

## Error handling
- One pattern: the nArchitecture exception middleware returns **RFC 7807 ProblemDetails**.
  - `BusinessException` → 400 (business rule violated; message names the rule, in Turkish for users).
  - `ValidationException` → 400 with per-field errors.
  - `AuthorizationException` → 403; unknown resource → 404.
  - Another tenant's resource → **404**, never 403 (no existence leak).
- Users never see stack traces, SQL, exception types or internal ids of other tenants; details go to the log only.
- Business rules throw from `<Aggregate>BusinessRules` methods, not from handlers or controllers.

## Data rules
- Money: `decimal` in C#, `numeric(18,2)` in PostgreSQL (`HasPrecision(18,2)` on every money
  property). `double`/`float` never hold money. Rounding: `MidpointRounding.AwayFromZero`; the
  allocation remainder goes to the last line (BR-7).
- "Kuruşsuz varsayılan" is a display rule: storage keeps cents; input and display default to whole
  units. The API sends numbers (`12500.00`); the frontend formats with `Intl.NumberFormat('tr-TR')`.
- Timestamps: UTC, `DateTimeOffset` ↔ `timestamptz`. Business dates (collection, expense, quote
  validity): `DateOnly` ↔ `date`. Periods: `Period` value object, `YYYY-MM`.
- "Now" comes from `TimeProvider` only — no `DateTime.Now/UtcNow` in production code. "Today" for
  overdue is computed in the organization's time zone (default `Europe/Istanbul`).
- Parsing and comparing in code: `CultureInfo.InvariantCulture`, `StringComparison.Ordinal`.
- Demo data (Development only): extend it with an `IDemoDataTopUp` under `Persistence/Seeding/DemoTopUps/` with its
  own marker key (`docs/architecture.md`, Development demo-data top-ups) — it adds rows only, works on an existing
  development database, and does not touch `DevelopmentDataSeeder`. Integration tests that assert exact figures
  create their own organization (the test class shares one database) instead of relying on seeded data.

## Known traps
- T-1 — Npgsql rejects `DateTime` with `Kind=Unspecified` for `timestamptz` — use `DateTimeOffset`; never enable `EnableLegacyTimestampBehavior` — from bootstrap.
- T-2 — `IgnoreQueryFilters()`, `FromSql` and `ExecuteUpdate/Delete` can bypass the tenant filter — only with a written reason and a tenant-isolation test — from bootstrap.
- T-3 — EF `decimal` without precision drifts migrations; client-side sums cause N+1 and rounding drift — `HasPrecision(18,2)`; aggregate in SQL — from bootstrap.
- T-4 — `tr-TR` culture: `"i".ToUpper()` is `"İ"`, `decimal.Parse("1.000")` is 1 — invariant culture/ordinal in code; the UI parses user numbers and sends numbers — from bootstrap.
- T-5 — Excel stores dates as serial numbers, amounts as text or formulas, separators vary — preview first, per-row error report, all-or-nothing transaction — from bootstrap.
- T-6 — Mediator pipeline order matters (an unauthorized request must not get a validation error) — authorization → validation → transaction → logging, asserted in an architecture test — from bootstrap.
- T-7 — Mapperly reports unmapped members as diagnostics (e.g. RMG012, RMG020) whose default severity is below error — raise them to `error` in `.editorconfig`; ignore a member only explicitly (`[MapperIgnoreTarget]`/`[MapperIgnoreSource]`) — from bootstrap.
- T-8 — `NArchitecture.Core.*` 2.0 is a fresh breaking major and the starter/examples still show 1.x APIs (ADR 0001) — pin exact versions in `Directory.Packages.props`, never bulk-upgrade; check APIs against the 2.0 packages, not the starter — from bootstrap.
- T-9 — Vite inlines `import.meta.env` at build time — no secrets in the frontend; every `VITE_` variable is public — from bootstrap.
- T-10 — `.env` is sourced by `scripts/check.conf`; an unquoted connection string is cut at the first `;` — keep every value double-quoted (`.env.example`) — from spec 0005.
- T-11 — xunit.v3 on SDK 10 defaults to Microsoft.Testing.Platform, where `dotnet test --filter "Category=…"` (the fast/full selector) does not work — test projects set `UseMicrosoftTestingPlatformRunner=false` and `IsTestingPlatformApplication=false` — from spec 0005.
- T-12 — `NArchitecture.Core.Security` `HashingHelper` is one HMAC-SHA512 pass with a non-constant-time compare — resolved by spec 0013, see T-19 — from spec 0005.
- T-13 — Core 2.0 `TransactionScopeBehavior` runs at Serializable (System.Transactions default); with Npgsql concurrent writers on one row fail with 40001 instead of waiting — use the own ReadCommitted `TransactionBehavior` — from spec 0006.
- T-14 — Npgsql cannot translate `ToLowerInvariant`; Turkish search uses `lower()` with the `tr-x-icu` collation via `ToLower` in queries (CA1304/CA1311 suppressed locally with a comment) — from spec 0006.
- T-15 — the snake-case naming convention must not rename the `xmin` concurrency token, or migrations emit an `xmin` column in CreateTable (`SnakeCaseNamingExtensions` skips it) — from spec 0006.

## Enforced by tooling
Wired into `scripts/check` by the walking skeleton (spec 0005):
- Compiler warnings as errors + nullable; Mapperly RMG012/RMG020 and culture analyzers
  CA1304/1305/1307/1309/1310/1311 as errors (`.editorconfig`); `dotnet format --verify-no-changes`.
- Architecture tests (forbidden dependencies 1–4, pipeline order, default deny over all requests).
- Frontend: ESLint (bans `localStorage`/`sessionStorage` in `src`), `tsc --noEmit`, Vitest, Vite build.
- Frontend formatting (spec 0007): Prettier 3 (`frontend/.prettierrc.json`: single quotes, print width 120,
  tab width 2) — step `frontend-format` (`prettier --check .`); fix with `npm --prefix frontend run format`.
- Production-bundle assertion (spec 0007): `frontend-build` runs `frontend/scripts/assert-prod-bundle.mjs`
  after `vite build` — no `/_ui` gallery code in `dist/`, the Inter woff2 and `fonts/Inter-OFL.txt` present,
  no http(s) font URL in CSS or HTML.
- Dependency audit (full profile): `dotnet list package --vulnerable` + `npm audit --audit-level=high`.
- T-16 — a write on a job must check the caller's `version` early (`JobShouldBeAtVersion`) as well as at save (`ExpectVersion`, xmin): without the early check a stale caller can hit a business rule first and get 400 instead of 409; fact tables (`invoices`, `collections`) are never updated or deleted, so a correction is a cancellation; a rule failure raised from reads taken after the version check must re-read the version first (409 if it moved; `JobBusinessRules.RunFactRulesAsync`); every new fact write must touch `Job.LastChangedAt` and write its event; every unique index a concurrent write can hit must be mapped in `Translate` (`ScorecardDbContext`), or the loser of the race gets a 500 instead of a 409 — from spec 0009.
- T-17 — an `EventLog.Payload` (`jsonb`) is written as a JSON string by `ExpenseEventWriter`, never built by string concatenation, and is mapped as `jsonb` in `EventLogConfiguration`; a unique expression index (`lower(name COLLATE turkish_icu)`) cannot be modelled in EF, so it is raw SQL in the migration and its violation is mapped in `Translate`; a FluentValidation failure raised in a handler must keep the PascalCase property name (the front end camel-cases it) — from spec 0010.
- T-18 — A demo top-up that depends on another top-up's data must have a key that sorts after it: the runner orders by `StringComparer.Ordinal`, not by spec number (`expenses-v1` ran before `revenue-v1`, so no demo expense got a job) — name it `<dependency-key>-<name>` and cover the real order with a whole-runner test — from spec 0010.
- T-19 — Legacy password credentials (spec 0005's `HashingHelper`: HMAC-SHA512 hash plus a 128-byte HMAC key in the salt column) were accepted and upgraded at sign-in until spec 0017 removed the check (B-54): such a row now never signs in and counts as a failed attempt; nothing reads or writes the format (`PasswordFormatRulesTests` pins that no HMAC-SHA512 or Core hashing reference remains; a test that needs such a row writes raw bytes). A credential is recognised by its shape: current = empty salt + hash starting `0x01` (Identity V3 bytes), anything else is "not current" and fails without throwing. `PasswordHasher` lives in `WebAPI/Security` because architecture Rule 2 forbids `Microsoft.AspNetCore.*` in Application. Identity's `VerifyHashedPassword` throws on malformed Base64, so it only ever gets Base64 made from stored bytes. Test fixtures create credentials with `TestCredentials.Current(factory, …)` (the app's hasher), never with `HashingHelper` — from spec 0013.
- T-20 — Every change of a user's role or status must add 1 to `User.AccessVersion` (it is the `av` claim, the list `version` and the row's concurrency token). A new write path that changes either without the bump leaves old tokens valid. A later name or e-mail edit (B-71) must decide explicitly whether it bumps — from spec 0012.
