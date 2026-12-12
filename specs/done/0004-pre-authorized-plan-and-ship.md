# Spec 0004 — Pre-authorized plan and ship gates

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0004-plan.md`
- Self-critique: done

## Intent
The owner wants to be asked only at spec approval: that is where the owner decides what is built and
how it looks (with spec 0002, the mockup). Plan approval and the ship decision are given in advance,
in writing, like triage in ADR 0002: the agent approves the plan and ships (merges) when the written
conditions hold, and the owner sees everything in the PR and the ship summary afterwards. Success: a
feature runs from an approved spec to merged without stopping, unless a stop condition fires. Not
done: automating spec approval; removing any check, review or evidence.

Clarify decisions (2026-12-06, owner): "ask at specs; approve the other parts yourself and continue".
Agent's note given at the gate: AGENTS.md rule 2 ("A human approves the plan before any code is
written") is kept word for word; the standing approval is the human's approval, given in advance.

## Requirements
1. The decision is recorded as an ADR extending ADR 0002's standing approval to the plan and ship
   gates (lite only; one switch on the Mode line, separate from the triage switch).
2. **Plan gate:** the agent approves its plan only when the plan's Risks hold no unresolved question
   and no unmet environment prerequisite (R-13). The record names the policy:
   `Approved by / on: policy ADR 0003 (for <owner>), <YYYY-MM-DD>`. Otherwise it stops and asks.
3. **Ship gate:** the agent ships (moves the spec to `specs/done/`, opens the PR, merges with a merge
   commit) only when: every criterion has evidence (no R-08 move-out pending), the full green of HEAD
   exists (CI or local, rule 6), `./scripts/doctor --strict` passes on the ship commit, and no review
   or verify finding is open. Otherwise it stops and asks.
4. Always stop and ask the owner, whatever the switch: a spec in a sensitive area (`docs/domain.md`)
   at ship; a spec that introduces or changes these policies (self-reference); R-06; R-13; any
   destructive or irreversible action besides the merge itself.
5. After each auto-ship the agent reports, in chat, the ship summary (ADR 0002 policy summary plus PR
   link and merge commit).
6. Removing the switch restores the human plan and ship gates exactly as before.

## User experience
none — no user interface

## Constraints & out of scope
- AGENTS.md invariant block unchanged; AGENTS.md ≤ 40 lines; rules in `workflows/project-overrides.md`.
- `scripts/gate approve-plan|ship` record a human's decision under the human's name; the policy
  writes its records by hand with the policy marker (as ADR 0002 does for triage).
- Out of scope: spec approval (stays human), strict mode.

## Acceptance criteria
- [x] AC-1 — An accepted ADR 0003 records the standing plan/ship approval, lite-only, its switch and its stop conditions.
- [x] AC-2 — `workflows/project-overrides.md` holds the plan-gate conditions and the policy approval marker; the plan is not approved by policy while a Risk is open or a prerequisite unmet.
- [x] AC-3 — The overrides hold the ship conditions (evidence complete, full green of HEAD, doctor --strict on the ship commit, no open finding) and the merge-commit rule.
- [x] AC-4 — The always-stop list (sensitive-area ship, self-reference, R-06, R-13, destructive actions) is written and overrides the switch.
- [x] AC-5 — The lite chainer instructions point to it; with the switch off, plan and ship stop as before; spec approval always stops.
- [x] AC-6 — AGENTS.md invariant block byte-identical, ≤ 40 lines; `./scripts/doctor --strict` and `./scripts/check` green.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Evidence (VERIFY, independent QA subagent, one-pass after review round 2, HEAD 3311ef0)
CHECK GREEN (full, 0 steps — greenfield no-op) @162d0f1, inherited by 3311ef0 (specs/-only diff, rule 6) · CI run 47644661875 success @3311ef0 · doctor --strict 0 fail @3311ef0.
| Criterion | Evidence | Status |
|---|---|---|
| AC-1 | docs/decisions/0003-pre-authorized-plan-and-ship.md:3 (Accepted), :14 (lite, switch), :16-24 (conditions), :26-29 (always stop), :34 | PASS |
| AC-2 | workflows/project-overrides.md:112-127 (plan conditions, resolved-Risk definition, no re-approval after spec change, marker :123) | PASS |
| AC-3 | workflows/project-overrides.md:129-149 (ship conditions 1-6, gate-ship mirror, merge commit) | PASS |
| AC-4 | workflows/project-overrides.md:151-159 ("overrides the switch") | PASS |
| AC-5 | .claude/commands/new-feature.md:29-32; workflows/project-overrides.md:165-167; docs/commands.md:316; AGENTS.md:9 | PASS |
| AC-6 | invariant block identical to main; 39 lines; doctor --strict 0 fail; check green | PASS |

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 |
| Fix rounds | 1 |
| Review findings: real / noise / deferred | 7 / 0 / 0 |
| Regressions introduced | 0 |
| Bugs escaped to production | n/a (process docs) |
