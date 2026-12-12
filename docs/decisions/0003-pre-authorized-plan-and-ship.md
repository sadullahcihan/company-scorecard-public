# ADR 0003 — Pre-authorized plan and ship gates in lite mode

- Status: Accepted
- Date: 2026-12-06

## Context
After ADR 0002 (pre-authorized triage) the owner asked to be stopped only at spec approval: "ask at
specs; approve the other parts yourself and continue" (spec 0004, 2026-12-06). Spec approval is where
the owner decides what is built and, with spec 0002, how it looks. AGENTS.md rule 2 ("A human approves
the plan before any code is written") and the ship gate's "[GATE: human]" stay word for word; as in
ADR 0002, what changes is **when** the human approves: in advance, in writing, with conditions.

## Decision
In lite mode, while the AGENTS.md Mode line contains `· Plan/ship: policy (ADR 0003)`, the owner's
standing approval covers:
- **Plan gate** — the chainer approves its own plan only if the plan's Risks hold no unresolved
  question and no unmet environment prerequisite (R-13); the record reads
  `Approved by / on: policy ADR 0003 (for <owner>), <YYYY-MM-DD>`.
- **Ship gate** — the chainer ships (spec to `specs/done/`, PR, merge commit) only if every criterion
  has evidence (no R-08 move-out pending), a full green of HEAD exists (CI or local, rule 6),
  `./scripts/doctor --strict` passes on the ship commit, and no review or verify finding is open.

Ship also requires `scripts/status` to show the spec at SHIP with no warning and the PR's checks to be
green. A plan is never approved by policy after its spec changed (R-08).

It **always stops and asks**, whatever the switch: the ship of a spec in a sensitive area
(`docs/domain.md`); the ship of a spec with a user interface (the screenshots are the owner's visual
sign-off); a spec that introduces or changes ADR 0002/0003 policies; R-06; R-07; R-08; R-13; any
destructive or irreversible action other than the merge.

This narrows ADR 0002's guardrail "Spec approval, plan approval and the ship gate stay human
decisions" for plan and ship only, while this switch is on; ADR 0002 itself is unchanged. The list of
ANEW statements this standing approval satisfies is kept in `workflows/project-overrides.md`
("Plan and ship policy", Precedence). Spec approval is never pre-authorized.
The procedure lives in `workflows/project-overrides.md` ("Plan and ship policy"); removing the switch
text restores the human plan and ship gates unchanged.

## Consequences
- + A feature runs from approved spec to merged without stops when nothing is in doubt.
- + Every approval stays a file record with the policy marker; the PR and the ship summary show it.
- − A weak plan is not seen by a human before BUILD; review and verify are the safety net.
- − Product specs touching money, tenancy, authorization or audit history, or having a user interface,
  still stop at ship (owner's choices at clarify and review triage), so the speed-up at ship is mostly
  for process and back-end-only work; plan approval and triage are still pre-authorized for all.

## Alternatives considered
- **Also auto-ship sensitive-area specs** — offered; the owner kept the exception (agent's recommendation).
- **Pre-authorize plan only, keep ship human** — not chosen: the owner asked for both.

## Revisit triggers
- A policy-approved plan or an auto-shipped change causes a defect a human gate would have caught.
- A second developer joins, or the mode changes to strict.
