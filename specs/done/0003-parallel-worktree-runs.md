# Spec 0003 — Parallel runs in worktrees

- Status: Shipped
- Mode: lite
- Plan: `specs/plans/0003-plan.md`
- Self-critique: done

## Intent
The owner wants independent work to run at the same time instead of one step after another. Plans
are cut into tracks that touch disjoint files, each track is built in its own git worktree by its own
builder, and independent specs may move forward on their own feature branches at once. Success:
wall-clock time per feature drops while evidence stays as strong — the full green is still taken on
the merged result. Not done: running gates in parallel for the same spec, more than three concurrent
worktrees, or letting two tracks edit the same shared file.

Clarify decisions (2026-12-06): two levels — tracks inside a plan, and independent specs in
parallel; at most 3 concurrent worktrees; shared files have a single owning track; full green and
the residue test run on the merged result.

## Requirements
1. A plan states its **tracks**: for each, its steps, its file set, and what it depends on. File sets
   of tracks that run at the same time are disjoint.
2. Shared files (`Directory.Packages.props`, the `DbContext`, EF migrations, `scripts/check.conf`,
   `frontend/package.json` and its lock file, the solution file) belong to exactly one track; other
   tracks that need a change there wait for it or route the change through that track.
3. The plan approval covers the track split; the human approves it with the plan (no new gate).
4. During BUILD each track runs in its own git worktree on its own branch, by its own builder; at
   most **3** worktrees run at once.
5. Inside a track, `./scripts/check --fast` is the working state. Tracks are merged into the
   feature branch one at a time; the full `./scripts/check` (and, when check.conf changed, the
   residue test) runs on the merged feature branch and is the only evidence.
6. A merge conflict between tracks stops that merge: the conflict is resolved on the feature
   branch with the plan's file ownership as the rule, then check runs again.
7. Independent specs may be in BUILD at the same time on separate feature branches; each keeps its
   own gates, and a spec never starts its BUILD before its own plan is approved.
8. Worktrees live outside the repo's working tree, under `C:\anewcourse2demos\company-scorecard.worktrees\<branch>` (Git Bash: `/c/anewcourse2demos/company-scorecard.worktrees/<branch>`), and are removed after their track is merged; no
   process started by a track survives it (resource hygiene).
9. REVIEW and VERIFY stay independent of every builder (AGENTS.md rule 3): no builder reviews any
   track.

## User experience
none — no user interface

## Constraints & out of scope
- Machine limits: .NET builds and PostgreSQL integration tests are heavy; 3 worktrees is the cap.
  Integration test databases are already unique per test class (`docs/testing.md`).
- Project-specific rules live in `workflows/project-overrides.md`; ANEW core changes are minimal pointers.
- Out of scope: parallel gates for one spec, parallel REVIEW of one change by several reviewers,
  CI matrix changes.
- Split: proposed 0001 / 0002 / 0003 — accepted at clarify, 2026-12-06; built after 0002 ships, so
  parallel runs start with the walking skeleton.
- Self-critique folded in (2026-12-06): worktree location fixed; sequential build of 0001–0003.

## Acceptance criteria
- [x] AC-1 — The plan instructions/template require a Tracks section: steps, file set, dependencies per track, and disjoint file sets for concurrent tracks.
- [x] AC-2 — The shared-file list and its single-owner rule are written in the project rules.
- [x] AC-3 — The build instructions run each track in its own worktree (outside the working tree) with at most 3 concurrent, and remove worktrees after merge.
- [x] AC-4 — The build instructions merge tracks one at a time and take the full check (and the residue test when check.conf changed) only on the merged feature branch; fast green inside a track is never cited as evidence.
- [x] AC-5 — The conflict procedure (stop, resolve by file ownership, re-run check) is written.
- [x] AC-6 — Parallel specs are allowed only with each spec's own approved plan; review/verify independence from every builder is stated.
- [x] AC-7 — A dry run on this repo shows two worktrees created outside the working tree and removed afterwards, with `git worktree list` clean at the end; `./scripts/doctor --strict` and `./scripts/check` green.

## Definition of Done
- [x] Every acceptance criterion mapped to proof (test or reproducible observation)
- [x] `scripts/check` green
- [x] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [x] Docs / ADRs updated if behavior or architecture changed
- [x] Spec moved to `specs/done/` (it becomes immutable there)

## Evidence (VERIFY, independent QA subagent, verify round 1 after review round 3)
CHECK GREEN (full, 0 steps — greenfield no-op) @31deb30 · CI run 47647397047 success @0d7b5ec · `git diff --name-only 31deb30 <ship> -- . ':!specs/'` empty (rule 6) · doctor --strict 0 fail on the ship commit.
| Criterion | Evidence | Status |
|---|---|---|
| AC-1 | workflows/project-overrides.md:217-229 (`## Tracks`, per-track line, disjoint sets, one-track option, approved with the plan); .claude/commands/plan.md:13 | PASS |
| AC-2 | workflows/project-overrides.md:231-237 (shared-file list, single owner, add never remove) | PASS |
| AC-3 | workflows/project-overrides.md:240-251, :260-263 (absolute outside path, cap 3 linked, one builder, hygiene, removal after merge); .claude/commands/build.md:13-15; docs/git.md:7-8 | PASS |
| AC-4 | workflows/project-overrides.md:249, :254-259 (one at a time, full check + residue only on merged branch); docs/testing.md:164-165 | PASS |
| AC-5 | workflows/project-overrides.md:265-274 (stop, ownership order, re-run check, R-07); B-8 commit hygiene deferred | PASS |
| AC-6 | workflows/project-overrides.md:276-290 (own approved plan, feature worktree, one at a time into main), :292-295 (independence) | PASS |
| AC-7 | plan Build evidence DRY RUN @1355989 (2 worktrees outside the tree, removed, list clean); end state re-checked by QA (only main tree, no track/* branch, folder absent); doctor --strict + check green | PASS |

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 |
| Fix rounds | 2 |
| Review findings: real / noise / deferred | 10 / 2 / 1 |
| Regressions introduced | 0 |
| Bugs escaped to production | n/a (process docs) |
