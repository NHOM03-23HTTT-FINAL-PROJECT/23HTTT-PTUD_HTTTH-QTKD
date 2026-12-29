---
name: qtkd-clean-code
description: Use when writing, changing or self-checking QTKD code (backend or frontend), when checking whether code matches a SYS spec correctly and completely, when code may contain needless components or layers, or before reporting a use case as done.
---

# Clean code, correct and complete against the spec

Read `AGENTS.md` at the repo root first. The general principles are there; this skill says how to apply them while coding.

**Correct** means the behaviour matches the spec. **Complete** means every step, branch and error in the spec is handled and tested. **Clean** means there is nothing beyond those two.

## When to use

- Before and while writing any backend or frontend code.
- Checking whether a use case is implemented correctly and completely.
- Looking for needless components, layers or options in a change.
- Before reporting a use case as done.

## Input

- The spec of the use case, read with `qtkd-read-spec`.
- The approved plan, if there is one.
- The current code of the module, or the diff to check.

## Steps

When only checking existing code, do steps 1, 3 and 5.

### Step 1. Build a trace table before writing

Get the spec with the `qtkd-read-spec` skill. Each item in the spec is one row:

| Spec item | Expected result | Code (file:line) | Test |
| --- | --- | --- | --- |
| Preconditions | | | |
| Basic flow, each step | | | |
| Alternative flow, each A | | | |
| Exception flow, each E | | | |
| Postconditions, including on failure | | | |

The table goes in the plan or PR description, not in the code. If an item needs no code, write why. If an item is unclear, write the question and ask the person responsible.

### Step 2. Write the code

**Put it in the right place**

| Work | Place |
| --- | --- |
| Receive the request, get the actor, return the result | Controller |
| Validate input | The module's validator, or the service if it has none |
| Business rules, entity to DTO | Service |
| Queries, row locks, transactions, data scope | Repository |
| Call the API | `features/<module>/api` |
| Load data, screen state | The page; `hooks` when the logic is shared or long |
| Pure functions: formatting, turning errors into messages | `utils` |
| Display | `components`, `pages` |

Details per side: `qtkd-backend-dotnet`, `qtkd-frontend-react`.

**Names and functions**

- Names say the business meaning and use the same words as the existing module. Search the code before coining a new word.
- One job per function. Return early on invalid cases instead of nesting `if`.
- Values with business meaning (money thresholds, day counts, file sizes) are named constants in one place.
- Avoid boolean parameters that switch behaviour; write two clearly named functions.
- Do not swallow errors. An empty `catch` needs a one-line reason.

**Comments:** follow the Comments rule in `AGENTS.md`. Use case codes belong in the PR and the spec.

### Step 3. Add nothing extra

Search for something to reuse before writing anything new. Create a new piece only when it passes the test on the right:

| New piece | Allowed only when |
| --- | --- |
| Component | Used in two places, or has its own state, or the page is hard to read without it |
| Hook | It holds state or effects; otherwise it is a plain function |
| Shared function | Two places really use it now |
| Prop, parameter, option | A caller passes a different value today |
| Interface, base class, wrapper | There are two implementations, or a layer boundary in `STRUCTURE.md` requires it |
| DTO, type | No existing type fits, even with `Pick`, `Omit` or an added field |
| Endpoint | No existing endpoint serves that step |
| State | It cannot be computed from existing state or props |
| File | It does not fit in a file the module already has |
| `try/catch`, null check | The failure can really happen at that point |
| Dependency | Approved by the team |

Also leave out: buttons, columns, fields and text that are not in the spec or design; code kept "for later"; a second way to do something the repo already does; copies of an existing block with small changes; reformatting of unrelated lines.

### Step 4. Write the tests

Each A and E has a test that is rejected or branches; the basic flow has a success test. For thresholds add the boundary cases: just below, exactly at, just above. Test names describe behaviour, for example `Create_rejects_quantity_below_zero`.

Writes also need: repeated submission, stale version, wrong person, wrong scope, wrong status.

### Step 5. Self-check before reporting done

1. Fill in every Code and Test cell of the trace table. An empty cell means it is not done.
2. Read `git diff`: every line traces to a row in the table. Remove lines that do not.
3. For every new file, component, hook, prop and function, find its callers. No caller, or a wrapper around a single call: remove or inline it.
4. Delete your own unused imports, variables, functions and CSS classes, commented-out code and `console.log`.
5. Run the checks in `AGENTS.md`. Report passed, failed and skipped counts.

## Output

- The trace table with every Code and Test cell filled, in the plan or PR description.
- The cleaned code and its tests.
- A short report: passed, failed and skipped counts, missing parts, open questions.

## Common mistakes

| Mistake | Correct approach |
| --- | --- |
| Only doing the basic flow and leaving A and E for later | Build the table in step 1; state clearly what is missing |
| Hiding a button in the frontend and calling it authorisation | The backend checks permission, scope, assignee and status |
| Spec and code differ, picking one silently | State the difference and ask |
| Changing a test to match wrong code | Reread the spec and fix the code |
| Adding options or abstractions "for later" | Remove them |
| Splitting a page into many single-use components | Keep the JSX in the page |
| Writing a new button, table or dialog | Use `frontend/src/components` |
