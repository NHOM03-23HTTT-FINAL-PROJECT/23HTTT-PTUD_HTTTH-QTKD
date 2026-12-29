---
name: qtkd-implement
description: Use when implementing or changing a QTKD feature from a SYS spec, in the backend, frontend or both; when creating an API, wiring a screen to an API, replacing mocks with the real API, or when a button may be calling the wrong endpoint, permission or data.
---

# Implement a feature from its spec

Read `AGENTS.md` first. Tasks that change permissions, money, signing, approval or migrations go through `qtkd-task` and need an approved plan.

## When to use

- Implementing or changing a feature from a SYS spec, in the backend, frontend or both.
- Creating an API, wiring a screen to an API, or replacing mocks with the real API.
- A button may be calling the wrong endpoint, permission or data.
- Not for: a whole task with plan approval and cross-review (`qtkd-task`).

## Input

- The use case code or issue, and what must not be touched.
- The spec, read with `qtkd-read-spec`.
- The approved plan, when the task changes permissions, money, signing, approval or migrations.
- The Figma frame, if the screen has one.

## Steps

| Step | Do it when | How |
| --- | --- | --- |
| Read the spec | Always; for a small bug, only the related part | `qtkd-read-spec` skill |
| 1. Build the wiring table | An API is called | Step 1 |
| 2. Create or change API, DB | The table shows a missing or wrong API | Step 2 |
| 3. Build the UI | There is a new screen or a layout change | Step 3 |
| 4. Wire the API to the UI | The screen reads or writes data | Step 4 |
| 5. Verify and self-check | Always | Step 5 |

Skip steps whose condition does not apply. In every step, write code according to `qtkd-clean-code`.

### Step 1. Build the wiring table

Each user action or system step in the spec is one row:

| Spec step | Button or load moment | Method, path | Permission | Sends | Receives | Error → UI |
| --- | --- | --- | --- | --- | --- | --- |

Look for an existing API before adding one, in this order:

1. `docs/specs/<module>/README.md`: the module's endpoint list.
2. The controllers in `backend/src/QTKD.Api/Controllers/<Module>/`: **the most reliable source** for paths, permissions and data.
3. `docs/api/list_api-<module>.md`: may be older than the code. Items marked "đề xuất" may not exist.

A matching name is not enough. Open the service to confirm that the endpoint does that step, for the right role and status. If it exists, reuse it; if a field is missing, extend the DTO; create a new endpoint only when none serves that step.

### Step 2. Create or change API, DB

Follow the module pattern ("Mẫu module") in `docs/architecture/STRUCTURE.md` and the `qtkd-backend-dotnet` skill; the reference module is Notifications. A module in the old style keeps its own style.

| From the spec | Becomes |
| --- | --- |
| Actor | `[Authorize(Policy = "<permission>")]`; permissions come from `PermissionCatalog` |
| Scope, assignee, status | Checked in the service, filtered in the repository |
| Input data, required fields | Request DTO and validator |
| Basic flow | One service method |
| A and E flows | `BusinessException(code, HTTP, details)` |
| Postconditions, log | Written in the same transaction |

- Path: `/api/v1/<plural resource>`. Reads use `GET`, editing a record uses `PUT`, business actions use `POST .../<verb>`, for example `/submit`, `/lock`. Use the key the module already uses: `{code}` in contracts, appendices, customers, areas and price lists; `{id:guid}` in outputs, approvals, notifications and accounts; payments has both.
- Write actions have `[RequireCsrf]`, except sign-in and the public link pages, which have their own protection. Creates guard against repeated submission; updates send the version being viewed and return 409 when it is stale.
- Error codes are `UPPER_SNAKE_CASE`; reuse existing codes first. HTTP: 400 or 422 invalid data, 401 session ended, 403 missing permission, 404 not found or out of scope, 409 status conflict, stale version or duplicate, 410 expired public link, 503 a required service is unavailable.
- Lists are filtered, sorted and paged in the DB.
- A new permission is added to `PermissionCatalog`, a grant migration, `demo-seed.json` and `frontend/src/constants/roles.ts`.

Test as described in "Thêm một module mới" in STRUCTURE.md: validator, service with a fake repository, API with permission and CSRF, repository on SQLite. Row locks also need a PostgreSQL test on a temporary database.

### Step 3. Build the UI

Follow the `qtkd-figma` skill, `qtkd-frontend-react` and `figma-design-system.md`: pick a template, use existing components and tokens. If there is no Figma frame, ask the user whether to draw first or build from the nearest template.

### Step 4. Wire the API to the UI

Each module calls its API through a file in `features/<module>/api`. Pages and components do not call `fetch` directly.

- **Client:** use the client that the module's API file already imports: `apiRequest` in `lib/http/client.ts`, or `api` in `contracts/api/contractHttp.ts`. The two have different `ApiError` classes (`detail` and `details`); with the wrong import, `instanceof` is always false. Use `api` to send files with `FormData`, because `apiRequest` always sets the JSON type. Both attach the token, CSRF header and `/api/v1` prefix.
- **Types:** put them in `types/`, matching the names and nullability of the C# DTO. Enums match value by value.
- **Loading data:** drop the result of an older call when the filters change, with an `AbortSignal` or a cleanup flag; see `qtkd-frontend-react`.
- **Writes:** disable the button while sending, report success only after the API succeeds, then reload related data.
- **Errors:** every error code in the wiring table has a Vietnamese message, in the module's existing message map (usually in `utils`). Field errors show at the field. A 403 does not sign the user out. A 409 from a stale version offers a reload and keeps the entered data.
- **Permissions:** the route and button use the same permission code as the endpoint's `[Authorize]`. A business route turns on `apiReady` in `AppRouter.tsx` once wired to the real API.
- **Show `code`;** call the API with whichever key the endpoint takes, `code` or `id`.
- After wiring, remove that feature's fake data.

### Step 5. Verify and self-check

For each row of the wiring table:

1. Click the button or open the screen and check the Network tab: correct method, path and body.
2. The data on screen matches the response, and is still right after a page reload.
3. Try an account without the permission, a record out of scope, and one error from the spec.

Then:

1. Self-check with step 5 of `qtkd-clean-code`, including the commands in `AGENTS.md`.
2. If the API changed, update `docs/api/list_api-<module>.md` and the endpoint list in `docs/specs/<module>/README.md`.
3. If the developer finalised a UI that differs from Figma, sync it as described in `qtkd-figma`.

If there is no environment to run in, state which rows were not verified.

## Output

- The filled wiring table, in the plan or PR description.
- Code and tests for each layer that changed.
- Updated API docs and endpoint list, if the API changed.
- A short report: what works, the checks run with passed, failed and skipped counts, and the rows not verified.
