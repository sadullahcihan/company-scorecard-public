# Git

> Set at bootstrap 2026-12-06. Defaults kept; values filled in. Default branch: `main`.

## Branching
- `feature/<spec-no>-<short-name>` — **no branch without a spec.** Also for CHANGE-lane mini-specs.
- `track/<spec-no>-<track-id>` — a plan track in its own worktree; merged into its feature branch only,
  never pushed to main, deleted after merge (`workflows/project-overrides.md`, "Parallel runs in worktrees").
- Refactors: `refactor/<spec-no>-<short-name>` (mini-spec with Changed behavior = none).
- Fixes: `fix/<report-id>-<short-name>` (bug fixes carry a report, not a spec number);
  incidents: `incident/<date>-<short-name>`; trivial changes: `trivial/<short-name>` (see below).
- Bootstrap: `chore/bootstrap` — the bootstrap output (`workflows/bootstrap.md`), merged like
  any branch.

## Commits
- Conventional Commits, with a plan reference: `feat(quotes): revision chain [plan 0003/2]`.
  Scopes: `quotes`, `customers`, `jobs`, `revenue`, `expenses`, `targets`, `scorecard`, `import`,
  `auth`, `tenancy`, `frontend`, `infra`, `docs`.
  Review fixes name their fix round instead of the step:
  `fix(catalog): empty page size [plan 0001/fix-2]` — the reviewer counts rounds from these
  (R-06 after round 3).
- Agent commits follow the same standard: the agent writes the message, the human approves it
  through the gate before the commit, not one by one — an approved plan covers its
  `[plan NNNN/n]` and `[plan NNNN/fix-k]` commits, the ship approval the ship commit. Every
  message stays visible in the branch and the PR. Lite and strict alike.
- Only `./scripts/check`'s own exit code gates a commit or a push. Never pipe its output into
  another command in the chain that decides it: in `./scripts/check | grep … && git commit` the
  chain takes grep's exit code, so a red check commits. Keep the output aside and gate on check
  alone: `./scripts/check > check.log 2>&1 && git commit …` (then show `check.log`).
- Commit named paths only: `git commit -- <paths>`, never `git add -A`, `git add .` or
  `commit -a`. Another session or tool may have written or staged files in the same tree.

## Forbidden
- Direct commits to the default branch. (The one exception is history: the initial import commit
  `c78fc67` that put ANEW into the empty repo, made before any branch could exist.)
- Force push, history rewriting on shared branches. Undo = `git revert` (see recovery R-11).

## Trivial changes
<!-- Set at bootstrap. Applies only to requests the change-request triage rubric
     (workflows/change-request.md) classifies as TRIVIAL: no acceptance criterion changes, no shared code. -->
- Policy: **(1) PR + one reviewer, no spec** — chosen at bootstrap 2026-12-06. Working solo, the
  reviewer may be the read-only reviewer subagent (invariant rule 3). Not chosen: (2) direct commit
  on a `trivial/<short-name>` branch · (3) everything through a mini-spec.
- Always: one narrow commit, `scripts/check` green. A second file or a new test means re-triage.

## Pull requests
- PR template checklist completed; `scripts/check` full green (CI when it exists, else a local full
  run cited per `docs/testing.md` rule 6); **merge commit, not squash** — the `[plan NNNN/n]` and
  `[plan NNNN/fix-k]` commits stay visible for the reviewer's round count.
