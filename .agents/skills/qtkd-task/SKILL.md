---
name: qtkd-task
description: Runs a QTKD task through spec, plan, code, test and cross-review. Use when assigned to implement, fix a bug or review in the QTKD repo; not for questions that only need an explanation.
---

# Do a QTKD task

Read `AGENTS.md` at the repo root first. Paths below are relative to the repo root.

## When to use

- Assigned to implement a feature, fix a bug or review in this repo.
- Not for: questions that only need an explanation. For a feature whose requirements are clear and carry no high risk, `qtkd-implement` is enough.

## Input

- A use case code or issue number, the scope, and what must not be touched.
- The responsible member, who approves the plan and the PR.

## Steps

### Choose the process level

- **Small** (text, styling, a bug with a clear cause; no change to permissions, data or business behaviour): skip step 1 and keep the plan to a few lines.
- **Normal:** all steps.
- **High risk** (permissions, money, signing, approval, migrations, transactions, concurrency): all steps, and the review must use a different tool from the one that wrote the code.

If assigned only one step, for example only a review, do just that step.

### Go through the steps

| Step | Role | Output | Gate |
| --- | --- | --- | --- |
| 1. Spec | `.agents/roles/spec-analyst.md` | A clear use case | No open question that affects the result |
| 2. Plan | `.agents/roles/planner.md` | A plan in the template | **Member approves** |
| 3. Code | `.agents/roles/implementer.md`, `qtkd-implement` skill | Code and tests | Within the approved scope |
| 4. Test | `.agents/roles/implementer.md` | Results of the commands run | Related checks pass |
| 5. Cross-review | `.agents/roles/reviewer.md` | Verdict and defect list | No P1 or P2 left; **member approves the PR** |
| 6. Merge | Member | Merged PR, updated docs | Done by a member |

Stop at step 2 and step 5 to wait for approval.

### Run the roles

- Each role has a subagent of the same name in `.claude/agents/` (Claude Code) and `.codex/agents/` (Codex).
- Only one agent may edit the task's code at a time. Reading and analysis agents may run in parallel.
- The reviewer gets the spec, plan and diff, not the implementer's reasoning.

### When something fails

- A test fails: return to step 3, find the root cause, then fix.
- The review has a P1 or P2: return to step 3, then the reviewer rechecks each finding.
- The plan no longer holds: return to step 2; do not widen the scope yourself.
- The same defect remains after two rounds: stop and tell the responsible member.

## Output

- An approved plan, then code, tests and a review verdict with no P1 or P2 left.
- A PR ready for the member to approve and merge.
- Updated specs and docs, if behaviour changed.

When passing the task to another person or tool, fill in the PR using `.github/pull_request_template.md`: use case, scope, tools used, check results, what was not checked.
