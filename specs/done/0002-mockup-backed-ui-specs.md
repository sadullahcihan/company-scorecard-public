# Spec 0002 — Mockup-backed UI specs

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0002-plan.md`
- Self-critique: done

## Intent
The owner wants every screen to be agreed visually before it is planned, and judged against that
agreement when it ships. Every spec with a user interface gets a mockup published as a private
Claude artifact, approved together with the spec, and VERIFY compares the built screens with it.
The brief's mockups (Scorecard, Pipeline, Jobs & Revenue Plan) set the visual language every later
mockup follows. Success: no UI spec reaches PLAN without an approved mockup version, and every
visual difference at VERIFY is a named finding, not a surprise at the ship gate. Not done: a new
gate, a design role, pixel-diff tooling, or copying designs into the repo.

Clarify decisions (2026-12-06): mockups are Claude artifacts linked by a fixed version; approval is
part of the spec approval gate (ANEW-0008: no new gate); a mockup change after approval is a spec
change (R-08); comparison is done by the read-only reviewer/QA subagent with a checklist, the human
gives the final visual sign-off at ship; no pixel-diff tool.

## Requirements
1. A spec whose User experience is not "none" cannot be approved without a **Design reference**
   that links a Claude artifact mockup **and its version**.
2. The mockup is one HTML artifact with tabs per screen and state, fixed realistic sample data, and shows every screen and every state the spec's User experience lists (empty, loading,
   error, success, no permission) — one view per state, reachable without guessing.
3. The mockup follows the project's **visual language reference**: one artifact derived from the
   brief's mockups (palette, typography, spacing, card/table/chart patterns, information
   architecture of the three screens). The reference is linked from the project docs.
4. Mockup approval is asked in the spec approval gate, as part of the same single decision.
5. A change to the mockup after approval is handled as a spec change (R-08): new version link, spec
   updated first, approval again.
6. At VERIFY, each screen/state is captured (per `docs/testing.md`, Evidence for UI criteria) and
   compared with the matching mockup state by the independent reviewer/QA subagent using a written
   checklist: information architecture, presence of every state, texts and labels, visual
   hierarchy and alignment, accessibility basics (WCAG AA contrast, keyboard path, labels). Each difference is a finding (it enters triage
   — spec 0001's policy when active).
7. The ship gate gallery shows each screenshot next to its mockup state.
8. Mockups and screenshots are never stored in the repo — linked only (ANEW-0006).

## User experience
none — no user interface (this spec changes the process; the mockups it requires are produced by later specs)

## Constraints & out of scope
- Tool: `claude-artifacts` (private artifacts, owner-only until shared by the owner).
- Requires the brief's mockup images to build the visual language reference: the agent cannot
  extract images from the PDF on this machine (no poppler image tools). Owner supplies PNGs or
  installs poppler — a BUILD prerequisite, decided at the plan gate.
- Project-specific rules live in `workflows/project-overrides.md`; ANEW core changes are minimal pointers.
- Out of scope: a design segment or gate, pixel-diff tooling, design-token sync, Figma.
- Split: proposed 0001 / 0002 / 0003 — accepted at clarify, 2026-12-06; built after 0001 ships.
- Self-critique folded in (2026-12-06): one HTML artifact with state tabs; AA/keyboard/labels in the
  checklist; brief PNGs (or poppler) are a plan prerequisite.

## Acceptance criteria
- [x] AC-1 — Project rules (docs + analyze instructions) require a versioned Claude-artifact Design reference for every spec whose User experience is not "none", and state that such a spec is not approved without it.
- [x] AC-2 — The analyze instructions require one mockup view per listed screen and state, and fold mockup approval into the spec approval decision (no separate gate).
- [x] AC-3 — A visual language reference artifact exists, derived from the brief's three mockups, and is linked from `docs/conventions.md` (or a project design doc).
- [x] AC-4 — The procedure states that a mockup change after approval is a spec change (R-08) with a new version link.
- [x] AC-5 — The verify/review instructions contain the comparison checklist and require each difference to be reported as a finding.
- [x] AC-6 — The ship gate instructions show screenshots next to their mockup states.
- [x] AC-7 — Nothing under the repo holds mockup or screenshot files; `./scripts/doctor --strict` and `./scripts/check` green.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Evidence (VERIFY, independent QA subagent, one-pass after review round 3, HEAD 7bdda7e)
CHECK GREEN (full, 0 steps — greenfield no-op) @4357988, inherited by 7bdda7e (specs/-only diff, rule 6) · doctor --strict 0 fail @4357988 · reference artifact version 1796558008-b9cf.
| Criterion | Evidence | Status |
|---|---|---|
| AC-1 | workflows/project-overrides.md:171-172, :181-183 ("not approved without that line"); .claude/commands/analyze.md:12-13 | PASS |
| AC-2 | workflows/project-overrides.md:176-178 (tab per screen and state), :183-185 (same single decision, ANEW-0008) | PASS |
| AC-3 | docs/design.md:8-14 (artifact URL + version, brief §5 source); docs/conventions.md:13; AGENTS.md:31; tokens checked against the brief's three mockups in review rounds 1-3 | PASS |
| AC-4 | workflows/project-overrides.md:186-187 (R-08, new version id); docs/design.md:12-14 | PASS |
| AC-5 | workflows/project-overrides.md:189-201 (five-item checklist, each difference a finding); .claude/commands/verify.md:12-13; docs/testing.md:106-108 | PASS |
| AC-6 | workflows/project-overrides.md:203-205 (state → mockup \| screenshot); docs/testing.md:107-108; verify.md:13 | PASS |
| AC-7 | no tracked png/jpg/gif/webp/svg/html file; brief PDF is the pre-existing domain source (triage I-2 noise); check + doctor --strict green @4357988 | PASS |

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 |
| Fix rounds | 2 |
| Review findings: real / noise / deferred | 8 / 2 / 0 |
| Regressions introduced | 0 |
| Bugs escaped to production | n/a (process docs) |
