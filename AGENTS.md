# AGENTS.md — Project Rules

**Company Scorecard (Şirket Karnesi)** — multi-tenant SaaS management scorecard for 5–100 person SMEs:
quote → job → revenue plan → collection → target, in one chain. Actuals are never typed in; they flow
from the chain. .NET 10 (nArchitecture, Core 2.0) + PostgreSQL 17 + React 19. Not a CRM, not accounting.

## Operating mode

**Mode: lite** — set at bootstrap 2026-12-06 (`workflows/README.md`); every workflow honors its gates. · Triage: policy (ADR 0002) · Plan/ship: policy (ADR 0003)
**Start work** with `/new-feature` in lite (it chains the segments and asks at each gate) or with
`/analyze` in strict (one segment per role). Segment commands always stop (`workflows/segments.md`).
**Language: chat=tr · docs=en** — protocol fields stay English (`docs/conventions.md`).

## Invariant rules (these survive bootstrap — never delete or weaken them)

1. **No spec, no code.** Every piece of work starts as a spec in `specs/active/` (from `specs/TEMPLATE.md`).
2. **Plan before build.** A human approves the plan before any code is written.
3. **The producer never verifies its own work.** Review and QA run in a separate session or a read-only subagent, working from files (diff + spec), never from the builder's chat.
4. **Evidence over claims.** "Done" requires `scripts/check` green and every acceptance criterion mapped to proof. Never claim completion without showing evidence.
5. **Tests are protected.** Weakening asserts, deleting or skipping tests to get to green is forbidden — always.
6. **Proposal rule.** Every question, option, or finding comes with your own recommendation and rationale. The human decides; nothing is applied without approval.
7. **Shipped specs are immutable.** Files under `specs/done/` are never edited.
8. **Uncertainty is surfaced, not assumed.** On ambiguity or a docs/code conflict: stop and use the matching recovery ramp (`prompts/recovery/`).

## Where things live

| What | Where |
|---|---|
| Architecture, layers, forbidden dependencies, tenancy | `docs/architecture.md` |
| Domain language, business rules (BR-n), sensitive areas | `docs/domain.md` (source brief: `sirket-karnesi-domain-brief.pdf`) |
| Coding conventions, data rules, known traps · visual language | `docs/conventions.md` · `docs/design.md` |
| Testing rules | `docs/testing.md` |
| Security rules | `docs/security.md` |
| Git & branching rules | `docs/git.md` |
| Decisions (ADRs) · roles (who may do what) | `docs/decisions/` · `docs/roles/` |
| Specs & plans | `specs/active/` · `specs/plans/` · shipped → `specs/done/` · deferred findings → `specs/backlog.md` |
| Processes & gates · project overrides · prompts & recovery ramps | `workflows/` · `workflows/project-overrides.md` · `prompts/` |
| Every command: what it does, where it stops, lite vs strict | `docs/commands.md` |
| The single verification command | `scripts/check` |
