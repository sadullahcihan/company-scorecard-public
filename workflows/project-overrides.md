# Project overrides

Project-owned rules that refine ANEW's workflows for this repository. ANEW core files point here
with one sentence each; the rules live only here (one source of truth) so `scripts/upgrade` can merge
new ANEW releases. Each section names the spec and ADR it comes from and its switch. The AGENTS.md
invariant rules are never changed by an override.

## Triage policy (spec 0001, ADR 0002)

**Switch.** On while the AGENTS.md Mode line contains `· Triage: policy (ADR 0002)` and the mode is
`lite`. Off (text removed, or mode `strict`) → ANEW's triage gate applies unchanged (see "Switch off").

**Precedence.** With the switch on, in lite, the owner's standing approval (ADR 0002) satisfies, for
the triage gate only, the ANEW statements that keep triage with a human: `workflows/README.md`
(Legend, "[GATE: human]"), `workflows/feature-development.md` step 7, `docs/roles/README.md` ("never
delegated … finding triage"), `specs/backlog.md` ("Findings a human triaged as defer"),
`docs/commands.md` (`/new-feature` "Stops at") and AGENTS.md rule 6. This is not a docs conflict
under rule 8. Spec approval is not affected; plan approval and ship are affected only by the
"Plan and ship policy" below, when its own switch is on.

**Self-reference.** A spec that introduces or changes this policy is triaged by the human, never by
the policy (a rule cannot approve itself).

**Where it acts.** Only in the lite chainer (`/new-feature`), at the point where it would stop for
triage after a REVIEW or a VERIFY. Segment commands (`/review`, `/verify`) still stop and hand
triage to the human (ANEW-0002). Spec approval always stops; plan approval and ship stop unless the
"Plan and ship policy" below is on.

**Who decides.** For each finding the chainer forms the triage verdict (real / noise / defer /
investigate) exactly as it would propose it at the human gate (proposal rule), from the reviewer's
finding, its evidence and its recommended action, and applies it. It never re-grades a finding's
severity to change the procedure. The reviewer stays independent: it does not know the policy and
reports as usual (findings and recommended actions; verdicts are triage's).

### Critical, High and Medium findings
Apply the chainer's verdict without waiting for the human, as one of:
- **real** → fix in the next fix round (`prompts/build.md` §fixes), commit `[plan NNNN/fix-k]`;
- **noise** → rejected; the Note holds the written rationale (why the finding does not hold, with file:line);
- **defer** → an entry in `specs/backlog.md` (format there), `Deferred by: policy ADR 0002, <YYYY-MM-DD>`;
- **investigate** → minimal reproduction first (R-05); its result turns it into real, noise or defer.
When in doubt between real and noise, the verdict is **real**.

### Low, Info and other findings
- Fix them as the reviewer recommends, in the same fix rounds.
- After **every** fix round the fix diff goes back to the reviewer, even a Low/Info-only round
  (stricter than `workflows/feature-development.md` step 8), to see which findings persist.
- At most **two** fix rounds address Low/Info findings. A Low/Info finding still open after the
  second such round goes to `specs/backlog.md` in its format (Source with round and file:line,
  Severity, the reviewer's Recommendation), with `Deferred by: policy ADR 0002, <YYYY-MM-DD>, Low/Info
  cap after two fix rounds`. The owner decides it later.

### Rounds and limits
- One round counter for the whole review: fix-1, fix-2, … whatever the severity.
- **R-06 unchanged:** past fix round 3 the work stops and the human is asked (`prompts/recovery/`).
- Sensitive areas (`docs/domain.md`): every fix round is re-reviewed; every criterion is proven red
  by one deliberate break (`prompts/verify.md`).

### VERIFY gaps
An empty or unproven cell in the criterion ↔ evidence table is a finding with only two possible
verdicts: **real** (produce the evidence in a fix round, then VERIFY again) or **investigate**. A
criterion gap is never noise and never deferred by the policy. A criterion still unproven when the
round limit is reached goes to the ship gate as an R-08 move-out proposal — the human's decision
(never waived).

### Triage record
Write the record exactly as `specs/plans/TEMPLATE.md` "## Triage" defines it, one table per round,
with the heading marked:

```
### Review round <n> — Triaged by: policy ADR 0002, <YYYY-MM-DD>
| Finding | Verdict (real / noise / defer / investigate) | Note (fix commit, rationale, B-<n>, A-<n>) |
```

Write the table by hand and commit it as `docs(plans): policy triage NNNN <review|verify> round <n>`.
`scripts/gate` is never used for a policy decision: it records a human's decision under the human's
name (`scripts/gate`, `docs/roles/README.md`). Every noise row carries its rationale; every defer
row its `B-<n>`.

### Ship gate
The ship gate message opens with the **policy summary**, before the evidence table:
- any criterion proposed for an R-08 move-out (VERIFY gaps), first;
- findings per verdict (real / noise / defer / investigate), per round;
- every noise rejection, each with its rationale;
- every backlog entry the policy added (`B-<n>`, one line each);
- the number of review and fix rounds.
The ship decision stays the human's unless the "Plan and ship policy" below is on (then the same
summary opens its auto-ship report); refusing it sends the work back with the owner's instructions.

### Switch off
With the switch off, the chainer stops for triage after every REVIEW and VERIFY exactly as
`workflows/segments.md` ("The chainer") and `.claude/commands/new-feature.md` describe — this
section is then ignored.

## Plan and ship policy (spec 0004, ADR 0003)

**Switch.** On while the AGENTS.md Mode line contains `· Plan/ship: policy (ADR 0003)` and the mode is
`lite`. Off → plan approval and ship are the human's, exactly as in ANEW. **Spec approval is always
the human's** — never pre-authorized.

**Precedence.** With the switch on, in lite, the owner's standing approval (ADR 0003) satisfies, for
the plan gate and the ship gate only and only under the conditions below, the ANEW statements that keep
them with a human: `workflows/README.md` (Legend, "[GATE: human]"), `workflows/segments.md` ("Steps 7
(triage) and 10 (ship) belong to the human"; the PLAN row's approval), `workflows/feature-development.md`
step 4 and step 10, `docs/roles/README.md` ("never delegated to an agent"), `docs/commands.md`
(`/new-feature` "Stops at"), ADR 0002's guardrail "Spec approval, plan approval and the ship gate stay
human decisions" (narrowed by ADR 0003 for plan and ship) and AGENTS.md rule 2. This is not a docs
conflict under rule 8. The two switches are independent.

**Self-reference.** A spec that introduces or changes the ADR 0002 or ADR 0003 policy has its plan
approved and its ship decided by the human.

### Plan gate
Approve the plan by policy only when its `## Risks & open questions` holds **no unresolved question**
and **no unmet environment prerequisite** (doctor's per-profile verdict covers the plan's steps). A
Risk is resolved when its recommendation decides it without a choice the owner has to make; a Risk
that offers alternatives, a trade-off of cost or scope, or an external dependency is unresolved.
**Never** approve by policy after the spec changed since its approval (a re-approval would hide the
change from `scripts/status`): a spec change is R-08 and stops.
Then write by hand, and commit as `docs(plans): policy plan approval NNNN`:

```
- Status: Approved
- Approved by / on: policy ADR 0003 (for <owner>), <YYYY-MM-DD>
```

Never use `scripts/gate approve-plan` for it (it records the human under the human's name).
Any open question or unmet prerequisite → stop and ask the owner (R-13 for the environment).

### Ship gate
Ship by policy only when **all** hold:
1. `./scripts/status` shows the spec at stage SHIP with **no warning** (the guard `scripts/gate ship`
   applies: no spec or plan change after approval without its A-n, no open finding);
2. every acceptance criterion has evidence in the table — no R-08 move-out pending;
3. a full green of HEAD exists: CI on HEAD, or a local `./scripts/check` full run, or the rule-6
   inheritance for a `specs/`-only ship commit (`docs/testing.md`);
4. every triage row of every round is resolved (real fixed, noise with its rationale, defer with its
   `B-<n>`), no investigate is open, and the last REVIEW and VERIFY rounds raised no new real finding;
5. `./scripts/doctor --strict` passes on the ship commit, run before it is pushed;
6. after the PR is opened, its required checks are green on the PR head (`gh pr checks <n> --watch`);
   red or not run → stop and ask.

Ship by hand, mirroring `scripts/gate ship` step by step (never the script itself): set `Status:
Shipped`, tick the proven criteria and the Definition of Done boxes, fill the Evidence table and the
Scorecard, `git mv` the spec to `specs/done/`, update the plan's `- Spec:` path, run condition 5, commit
as `docs(specs): policy ship NNNN [ADR 0003]`, push, open the PR with the PR template, wait for
condition 6, and merge with a **merge commit** (`docs/git.md`). If the local permission mode refuses the merge, stop and give
the owner the one command to run.

Any condition unmet → stop and ask the owner with what is missing.

### Always stop and ask (overrides the switch)
- the ship of a spec in a sensitive area (`docs/domain.md`; the spec's `Sensitive area:` line);
- a spec under "Self-reference" above;
- the ship of a spec whose User experience is not `none` — the screenshots are the owner's visual
  sign-off (`docs/testing.md`, Evidence for UI criteria);
- R-06 (fix-round limit), R-07 (plan drift — amendments need the owner, except the A-n lines a policy
  triage records for its own fix rounds), R-08 (spec change) and R-13 (environment gap);
- any destructive or irreversible action other than the merge (force push, history rewrite,
  deleting data or branches that are not merged).

### Report after an auto-ship
In chat: the triage summary (the ADR 0002 policy summary when that policy is on, otherwise the human
triage tables), the PR link and the merge commit, and `Plan/ship: policy ADR 0003`.

### Switch off
Without the switch text, the chainer stops for plan approval and ship as `workflows/segments.md`
("The chainer") and `.claude/commands/new-feature.md` describe; this section is ignored.

## Mockup-backed UI specs (spec 0002)

**Applies to** every spec whose User experience is not `none`, and every mini-spec whose `Design:`
field applies (UI change). Always on; no switch. ADR: none — refines ANEW-0008 inside the spec gate;
no human gate is delegated.

### At ANALYZE — before the spec approval gate
- Build the mockup as **one private Claude artifact**: one HTML page with a tab per screen and per
  state the User experience lists (empty, loading, error, success, no permission — each reachable
  with one click, none to guess), fixed realistic sample data, marked once as sample.
- It follows the visual language reference in `docs/design.md` (tokens, shell, patterns) and names
  the reference version it follows. A new pattern the reference lacks is called out at the gate.
- Write the **Design reference** in the spec's User experience (a mini-spec: in its `Design:` field)
  as the artifact URL **and its version id**: `Design reference: <url> — version <id> (visual language <reference version>)`.
- A spec whose User experience is not `none` is **not approved** without that line. The mockup is
  approved **in the same single decision** as the spec (no separate gate, ANEW-0008); the gate
  message links the mockup and lists its tabs.
- After approval the mockup is frozen at that version. A change to it is a spec change (R-08): the
  spec is updated first with the new version id, then approved again.

### At VERIFY — comparison with the mockup
The independent QA (reviewer subagent with the QA hat, never the builder) captures one screenshot
per screen and state (`docs/testing.md`, Evidence for UI criteria) and compares each with the same
tab of the approved mockup version, using this checklist:
1. **Information architecture** — same regions, same order, same content per region.
2. **States** — every listed state exists and looks like its tab.
3. **Texts and labels** — wording, status names, number formats (`₺`, K/M, "KDV hariç").
4. **Visual hierarchy and alignment** — sizes, weights, case, colours and number alignment as in `docs/design.md`.
5. **Accessibility** — WCAG AA contrast, keyboard path and visible focus, a label on every control.

Each difference is a **finding** (file or screen, state, what differs, which checklist item) and
enters triage like any other finding (the Triage policy when it is on). Pixel identity is not the
test; the checklist is.

### At SHIP
The gallery shows each screenshot **next to its mockup tab** (state → mockup | screenshot). A spec
with a user interface always stops at ship for the owner's visual sign-off (ADR 0003, Always stop).

### Never in the repo
Mockups, the reference and screenshots are linked, never stored in the repository (ANEW-0006,
`docs/testing.md` Evidence policy). Mockup source files live outside the repo
(`C:\anewcourse2demos\company-scorecard.design\`).

## Parallel runs in worktrees (spec 0003)

**Applies to** every plan and every BUILD, in lite and strict. Always on; no switch. ADR: none —
it changes how BUILD is organised, not who approves; every gate stays where it is.

### Tracks — in the plan
Every plan has a `## Tracks` section (after `## Ordered steps`). For each track:

```
- T<n> — <name> · steps <k–m> · files: <paths or globs> · depends on: <T<i> | none> · owns: <shared files | —>
```

- File sets of tracks that may run at the same time are **disjoint**; a track that needs another's
  output names it in `depends on` and starts after that track is merged.
- A small or tightly coupled plan says `One track (sequential)` with one line of reason; then BUILD
  runs as before, in the main working tree.
- The track split is part of the plan and is approved with it (human, or ADR 0003 policy when on) —
  no new gate. Changing the split after approval is an amendment (R-07).

### Shared files — one owner each
These files belong to **exactly one track** per plan, named in its `owns:` field:
`Directory.Packages.props`, `CompanyScorecard.sln` (any `*.sln`/`*.slnx`), the `DbContext` and its
configuration registrations, EF migrations (`**/Migrations/**`), `scripts/check.conf`,
`frontend/package.json` and its lock file, `.editorconfig`, `Directory.Build.props`. Another track
that needs a change there waits for the owner to merge, or the owning track makes the change for it.
A plan may add files to this list for itself; it never removes one.

### Worktrees — during BUILD
- One worktree per track, on branch `track/<NNNN>-<id>` (e.g. `track/0005-t2`), created from the
  feature branch's current head, with an absolute path and an explicit start point:
  `git worktree add -b track/<NNNN>-<id> /c/anewcourse2demos/company-scorecard.worktrees/track-<NNNN>-<id> feature/<NNNN>-<name>`
  i.e. under `C:\anewcourse2demos\company-scorecard.worktrees\` — **never inside the repo's working
  tree** (not `.claude/worktrees`; the Agent tool's own worktree isolation is not used). The folder
  is the branch name with `/` replaced by `-` (flat, no nested folder).
- At most **3 linked worktrees** (track or feature worktrees under `company-scorecard.worktrees`)
  exist at once, across all specs; the main working tree is not counted. A fourth waits.
- One builder per track (a fresh subagent given the worktree path, the plan and its track only).
  Inside the track, `./scripts/check --fast` is the working state; it is **never cited as evidence**.
- Resource hygiene: every process a track starts (dev servers, test databases, containers) is
  stopped before the track is merged; nothing it started survives it.

### Merge — one track at a time
1. Merge tracks into the feature branch **one at a time**, in dependency order, in the tree that
   holds the feature branch:
   `git merge --no-ff -m "chore(<scope>): merge track T<n> [plan NNNN/<step>]" track/<NNNN>-<id>`.
2. After each merge run `./scripts/check --fast`; after the last merge run the full `./scripts/check`
   — and, when `scripts/check.conf` changed, the residue test — on the merged feature branch. **Only
   this full run is evidence** (`## Build evidence`).
3. Right after a track's merge and its fast check — not at the end of BUILD — remove its worktree
   (`git worktree remove <path>`), delete its merged track branch (`git branch -d`, merged only), and
   `git worktree prune`, freeing the slot. When BUILD ends, `git worktree list` shows no track
   worktree. Track branches are never pushed and never get their own PR.

### Conflicts
A merge conflict stops that merge. Decide in this order:
1. The file is in one track's file set (or `owns:`): resolve it on the feature branch in that track's
   favour and re-apply the other track's stray edit through the owner's version; if this adds a file
   to a track's set, record an A-n line. Stage only the resolved files by name and commit without
   paths — a partial commit is refused during a merge, and the message from Merge step 1 is already
   in MERGE_MSG: `git add -- <resolved paths> && git commit --no-edit`. Then run
   `./scripts/check --fast` again before the next merge.
2. The file is in no track's set, or the resolution would change what a track does: plan drift
   (R-07) — stop and ask; the plan is amended first.

### Parallel specs
Independent specs may be in BUILD at the same time, each on its own `feature/` branch with its own
track worktrees (the cap of 3 is shared). The main working tree holds **one** spec at a time; each
additional spec gets its feature branch in its own worktree from the moment the branch is first
needed (ANALYZE or PLAN, not only BUILD), which counts toward the cap:
- branch does not exist yet:
  `git worktree add -b feature/<NNNN>-<name> /c/anewcourse2demos/company-scorecard.worktrees/feature-<NNNN>-<name> main`
- branch already exists (e.g. with its plan on it): the same without `-b`, never `-B` (it would reset
  the branch and drop the approved plan):
  `git worktree add /c/anewcourse2demos/company-scorecard.worktrees/feature-<NNNN>-<name> feature/<NNNN>-<name>`

That spec's plan, track merges, full check, push and PR run there, and the worktree is removed after
the spec ships. Never switch branches in a tree another session is using. Each keeps its own gates: a spec never starts BUILD before
its own plan is approved, and the specs are merged into main one at a time, each with its own full
green.

### Independence
REVIEW and VERIFY stay independent of **every** builder (AGENTS.md rule 3): no track builder
reviews or verifies any track of the same spec; the reviewer subagent reviews the merged feature
branch as one change.
