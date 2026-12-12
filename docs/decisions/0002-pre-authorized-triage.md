# ADR 0002 — Pre-authorized triage in lite mode

- Status: Accepted
- Date: 2026-12-06

## Context
The project owner works alone. In lite mode `/new-feature` stops at four human gates; the triage gate
stops once per review or verify round, often for findings whose handling the agent has already
recommended. The owner wants features to move from review to the ship gate without those stops, and
to decide later, in one place, on what the agent could not settle. ANEW says a human gate is never
automated (`workflows/README.md`, Legend) and that nothing is applied without approval (AGENTS.md
rule 6). Those rules are kept word for word; what changes is **when** the human gives the approval.
Decided in spec 0001 (clarify, 2026-12-06).

## Decision
The owner gives a **standing, written approval in advance** for the triage gate of lite mode: the
chainer (`/new-feature`) forms the triage verdict for every review and verify finding as it would
propose it at the human gate (from the reviewer's finding and recommended action) and applies it, by
the policy in `workflows/project-overrides.md` ("Triage policy"), records each decision in the
plan's `## Triage` as `Triaged by: policy ADR 0002, <YYYY-MM-DD>`, and reports all of them at the
ship gate. For Critical, High and Medium findings the agent's verdict is final, **including a
noise rejection with a written rationale**. Low/Info findings get at most two fix rounds; the rest
goes to `specs/backlog.md` for the owner.

**Precedence:** with the switch on, in lite, this standing approval satisfies, for the triage gate
only, every ANEW statement that keeps triage with a human (`workflows/README.md` Legend,
`workflows/feature-development.md` step 7, `docs/roles/README.md`, `specs/backlog.md`,
`docs/commands.md`, AGENTS.md rule 6); the list is kept in `workflows/project-overrides.md`. A
VERIFY criterion gap is never noise or deferred by the policy (R-08: moved out only by the human).
A spec that changes this policy is triaged by the human.

The policy is on while the AGENTS.md Mode line contains `· Triage: policy (ADR 0002)`; removing
that text turns it off and restores ANEW's triage gate unchanged.

## Consequences
- + No triage stop per round; the owner decides deferred items in batches from the backlog.
- + Every decision stays a file record (plan `## Triage`, backlog entry) and is summarized at ship,
  where the owner can still refuse the merge.
- − A wrong "noise" call on a High finding is not seen before the ship gate. The owner accepted this
  risk at clarify (option (a)) against the agent's recommendation to keep noise calls human.
- − Fix rounds include Low/Info-only re-reviews (ANEW normally skips those), so review runs more often.

## Guardrails (unchanged by this decision)
- Lite mode only; strict mode keeps the human triage gate.
- Spec approval, plan approval and the ship gate stay human decisions.
- Segment commands (`/review`, `/verify`) still stop and hand triage to the human (ANEW-0002); the
  policy acts only inside the chainer.
- R-06: past fix round 3 the work stops and the human is asked.
- Sensitive areas (`docs/domain.md`): every fix round is re-reviewed and every criterion is proven
  red by one deliberate break.
- The producer never verifies its own work: review and verify stay with the read-only reviewer.

## Alternatives considered
- **Agent fixes or defers, human keeps noise calls** — recommended by the agent; not chosen by the
  owner (more stops for the rare noise case).
- **Policy outside sensitive areas only** — rejected: in this product money, tenancy and
  authorization touch almost every feature, so the policy would rarely apply.
- **No change** — rejected: the stop per round is the cost the owner wants removed.

## Revisit triggers
- A finding rejected as noise by the policy turns out real (in review, at ship or in production).
- A second developer joins, or the mode changes to strict.
- The backlog fills with policy deferrals faster than the owner decides them.
