# Spec 0001 — Pre-authorized triage policy

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0001-plan.md`
- Self-critique: done

## Intent
The project owner works solo and wants feature work to move without waiting on a human decision for
every review or verify finding. The owner gives a **standing, written approval** in advance: the
agent applies its own recommendation to each finding by a fixed policy, and only what the policy
cannot settle reaches the human — through `specs/backlog.md`, decided later. Success: a feature passes
from review to the ship gate with no per-finding stops, and every decision the agent took is
visible in the triage record and summarized at the ship gate. Not done: spec approval, plan approval
and the ship gate stay human decisions; the AGENTS.md invariant rules keep their exact wording.

Clarify decisions (2026-12-06): split from a three-part request (0001 triage policy, 0002 mockups,
0003 parallel worktrees); High/Medium findings follow the agent's recommendation **including
"noise" with written rationale** (owner's choice, option (a)); Low/Info get at most two fix rounds,
then the backlog; the ship gate stays human.

## Requirements
1. The policy is a recorded project decision (an ADR) that states it is the owner's advance approval
   for the triage gate (`workflows/segments.md`, Gate; AGENTS.md rule 6) and names its scope.
2. The policy applies in **lite** mode only. In strict mode triage stays a human gate.
3. **Critical, High and Medium findings:** the agent applies its own recommendation — real (fix), noise
   (rejected with a written rationale), defer (backlog entry) or investigate (minimal repro first,
   R-05) — without waiting for the human.
4. **Low, Info and other findings:** the agent fixes them as it recommends. After each fix round the
   change is reviewed again (even a Low/Info-only round), to see whether findings persist. At most
   **two** fix rounds are spent on Low/Info findings; what is still open after the second round goes
   to `specs/backlog.md` with its evidence and `Deferred by: policy ADR 0002`.
   Rounds are counted on one counter for the whole review (fix-1, fix-2, …), whatever the severity.
5. A gap in the VERIFY criterion ↔ evidence table is a finding and follows the same policy.
6. The existing fix-round limit is unchanged: past round 3, R-06 stops the work and asks the human.
7. Every policy decision is written in the plan's `## Triage` record in the normal format, marked
   `Triaged by: policy ADR 0002, <YYYY-MM-DD>`, with the rationale for each noise rejection.
8. The ship gate stays human. Its message summarizes, in one place: every policy triage decision
   (counts per class, each noise rejection with its rationale), every backlog entry the policy
   added, and the review rounds spent.
9. The switch is `· Triage: policy (ADR 0002)` at the end of the AGENTS.md Mode line; removing it is the one-line change that turns the policy off, and with it off the workflow behaves exactly as
   before this spec.
10. Sensitive areas (`docs/domain.md`) keep their stricter rules: every fix round is re-reviewed and
    every criterion is proven red by one deliberate break.

## User experience
none — no user interface

## Constraints & out of scope
- AGENTS.md invariant rules: wording unchanged (bootstrap hard rule); AGENTS.md stays ≤ 40 lines.
- ANEW core files are changed as little as possible: project-specific rules live in the project-owned
  `workflows/project-overrides.md` (and the ADR); commands and `workflows/segments.md` only point to it, so `scripts/upgrade` can
  still merge future releases.
- `./scripts/doctor --strict` keeps passing; CI behavior unchanged.
- Out of scope: automating spec approval, plan approval or the ship gate; changing R-06; strict mode.
- Split: proposed 0001 / 0002 / 0003 — accepted at clarify, 2026-12-06. Built in order 0001 → 0002 → 0003
  (they share command files and the overrides file), each on its own branch and PR.
- Self-critique folded in (2026-12-06): Critical joins the High/Medium group; one round counter; switch on
  the Mode line; rules in `workflows/project-overrides.md`.

## Acceptance criteria
- [x] AC-1 — An accepted ADR records the policy as the owner's advance triage approval, its lite-only scope and the switch that turns it off.
- [x] AC-2 — The lite chainer instructions (`/new-feature` and the workflow text it reads) send review/verify findings through the policy instead of stopping at triage, and still stop at spec approval, plan approval and ship.
- [x] AC-3 — In strict mode nothing changes: the triage gate text and commands are as before.
- [x] AC-4 — The written procedure for Critical/High/Medium findings covers all four outcomes (fix, noise with rationale, defer, investigate) and requires the `Triaged by: policy ADR 0002, <YYYY-MM-DD>` marker in the plan's `## Triage`.
- [x] AC-5 — The written procedure for Low/Info findings re-reviews after every round, caps them at two rounds, and sends the remainder to `specs/backlog.md` with `Deferred by: policy ADR 0002` and evidence.
- [x] AC-6 — VERIFY table gaps are covered by the same procedure; R-06 after round 3 is unchanged.
- [x] AC-7 — The ship gate instructions require the policy summary (counts, noise rationales, backlog additions, rounds).
- [x] AC-8 — With the switch off, the lite chainer stops at triage as before (shown by reading the instructions with the switch in each position).
- [x] AC-9 — AGENTS.md invariant block is byte-identical to before, AGENTS.md ≤ 40 lines, `./scripts/doctor --strict` and `./scripts/check` green.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Evidence (VERIFY, independent QA subagent, HEAD bf37ad0)
CHECK GREEN (full, 0 steps — greenfield no-op) @bf37ad0 · doctor --strict 0 fail @bf37ad0 · CI run 47642754339 success @d487c95; `git diff --name-only d487c95 bf37ad0 -- . ':!specs/'` empty.
| Criterion | Evidence | Status |
|---|---|---|
| AC-1 | docs/decisions/0002-pre-authorized-triage.md:3 (Accepted), :16-23 (advance approval), :44 (lite only), :32-33 (switch) | PASS |
| AC-2 | .claude/commands/new-feature.md:26-29; workflows/segments.md:77-78; workflows/project-overrides.md:23-25; docs/commands.md:316 | PASS |
| AC-3 | git diff main...HEAD on review/verify commands, prompts/review.md, reviewer agent: empty; new-feature.md 0 removed lines | PASS |
| AC-4 | workflows/project-overrides.md:33-39 (four outcomes), :63-75 (marked heading, hand-written record) | PASS |
| AC-5 | workflows/project-overrides.md:43-48 | PASS |
| AC-6 | workflows/project-overrides.md:51-52, :56-61; ADR 0002:48 | PASS |
| AC-7 | workflows/project-overrides.md:77-84; new-feature.md:28-29 | PASS |
| AC-8 | new-feature.md:18, :26-29; workflows/project-overrides.md:10-11, :86-89 | PASS |
| AC-9 | invariant block identical to main; 39 lines; doctor --strict 0 fail; check exit 0 @bf37ad0 | PASS |

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 1 (fix-1: typo, AC-4 placeholder; plan re-approved) |
| Fix rounds | 2 |
| Review findings: real / noise / deferred | 11 / 0 / 0 |
| Regressions introduced | 0 |
| Bugs escaped to production | n/a (process docs) |
