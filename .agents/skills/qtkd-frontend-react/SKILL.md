---
name: qtkd-frontend-react
description: Use when writing, changing or reviewing QTKD frontend code in React or TypeScript - pages, components, hooks, state, effects, forms, data loading, routes or CSS - and when a screen re-renders too much, loads slowly or shows stale data.
---

# Frontend: React and TypeScript

React 18, TypeScript strict, Vite, React Router 6, rendered in the browser only. These rules describe how the QTKD code is written; each one names a file to copy from. Read `frontend/README.md` for the folders, `figma-design-system.md` for the look, and step 4 of `qtkd-implement` for API wiring.

There is no state, data-fetching, form or date library in the repo: do not add one.

Paths below start at `frontend/src/`.

## When to use

- Writing or changing a page, component, hook, form, table, route or CSS.
- Fixing a screen that shows stale data, re-renders too much or loads slowly.
- Reviewing frontend code.
- Not for: reading or editing Figma (`qtkd-figma`) or backend code (`qtkd-backend-dotnet`).

## Input

- The spec: fields, permissions, statuses, messages.
- The Figma frame, or the nearest template in `figma-design-system.md`.
- The API the screen calls: path, DTO, error codes.
- The current code of the feature and the shared components it uses.

## Steps

1. List the blocks and states of the screen, and match each block to an existing component.
2. Write the types and the API function in the feature.
3. Load the data and handle loading, empty, error and no permission.
4. Build the UI with existing components, then add CSS only for what is missing.
5. Add the actions: validation, sending state, error messages, reload after success.
6. Register the route, permission and menu entry for a new page.
7. Move testable logic to `utils/` and test it.
8. Run the frontend checks in `AGENTS.md`, then look at the screen at 1280, 1100 and 760.

Skip a step the task does not need.

## Output

- Page, component, API, type and test files in the feature's folders.
- A short report: what changed, the commands run and their results, the widths and states looked at, and what was not checked.
- If the UI was finalised and differs from Figma, the updated frames or the pending list.

## Rules

### Before creating a component

Stop at the first option that works:

1. A component in `components/` or in the same feature.
2. The same component with a prop it already has.
3. Plain JSX inside the page.
4. A new component, only when the markup is used in two places, or the part has its own state or effects, or the page is hard to read without the split.

- A new component starts in `features/<module>/components`. Move it to `components/` only when a second module uses it.
- No wrapper that only passes props on, and no prop that no caller uses.
- Never define a component inside another component: it loses its state on every render.

### File conventions

- Function components with named exports; no default exports, no `React.FC`, no barrel `index.ts`.
- Props are a `type`, for example `type ButtonProps`.
- Import across folders with `@/`, inside a feature with relative paths.
- A page is registered with `lazyPage` in `app/router/AppRouter.tsx`, and its path in `constants/routes.ts`.

### State

- Compute what can be derived during render instead of storing it.
- List filters, tabs and page numbers live in the URL with `useSearchParams`. Model: `features/payments/pages/PaymentListPage.tsx`.
- Use the functional form when the next state depends on the previous one.
- Context is only for app-wide values: session, toast, unread notifications.
- `useMemo` is for lists and values derived from loaded data, `useCallback` for functions used in effect dependencies. Do not wrap simple values. The repo does not use `memo`.

### Loading data

Pages and hooks load with `useEffect`. Both parts are required: an older answer must never replace a newer one, and the effect must clean up.

- Pass a `signal` when the API function accepts one: create an `AbortController`, abort it on cleanup, and ignore the error of an aborted request. Model: `features/audit-logs/pages/AuditLogPage.tsx`.
- Otherwise use a flag that cleanup turns off: `let current = true`. Model: `features/customers/hooks/useCustomer.ts`.
- In `outputs`, use the existing `useOutputRequest` hook.
- Start independent requests together, not one after another.
- Work caused by a click or submit goes in the event handler, not in an effect.
- Before writing a hook, check `hooks/`: `useAutoRefresh`, `useAutosave`, `useFormDraft`, `useNow`, `useTouched`.

### TypeScript

- No `any`. API types live in the feature's `types/` or beside its API file, and match the C# DTO including `null`.
- Status is a union, and its labels a `Record<Status, ...>` so that a missing case fails the build. Model: `CONTRACT_STATUS_BADGE` in `features/contracts/utils/contractStatus.ts`.
- Error codes from the API map to Vietnamese text in a `Record<string, string>` with a fallback message. Model: `features/outputs/utils/outputErrors.ts`.

### Lists and tables

- Use `DataTable`. It pages in the browser by default; when the API returns one page, pass `paginate={false}` and render `Pagination` with the API's total.
- A raw `<table>` is for layouts `DataTable` cannot express, such as grouped or editable rows.
- A clickable row keeps a real link in its first cell and uses `openRowLink` or `openPrimaryRowLink`, so keyboard and new-tab still work.
- `key` is a stable id. An index is acceptable only for a fixed list or text without an id.
- Test `items.length > 0` or `!!items.length`; `items.length && ...` prints `0`.

### Forms and accessibility

- Use the fields in `components/form` with their label, hint and error props.
- Show an error after the field is left (`useTouched`) or on submit, then call `focusFirstError`.
- Disable the button while sending and keep the entered data when the request fails.
- A write that can be sent twice sends an `Idempotency-Key` from `crypto.randomUUID()` and keeps the same key when retrying the same content.
- Use `Button` and `ButtonLink`; icon-only buttons have an `aria-label`. Use `Dialog` for dialogs, which already handles Escape.
- Every data screen handles loading, empty, error, no permission and data.
- Format dates with `utils/format.ts`, and money with the module's existing formatter. Do not use `dangerouslySetInnerHTML`.

### Styles

- Plain CSS next to the page or component (`areas` keeps its own in `styles/`), with `block__part--variant` class names.
- CSS uses `var(--token)` from `styles/tokens.css`, never hex. Hex values in TSX are only for SVG charts, map markers and print templates, and must be values from `figma-design-system.md`.
- Tailwind and daisyUI are used only in the payment workflow UI (`features/payments/components/WorkflowUi.css`, prefix `qtkd`). Do not spread them to other modules.
- Do not override shared components from a module's CSS.

### Tests

Put testable logic in pure functions under `utils/` and test them with `node:test` in `frontend/tests/*.test.mjs`. Model: `output-history-view.test.mjs`.

### When the UI is finalised

If the responsible developer finalises a UI that differs from Figma, update Figma as described in "Sync finalised UI to Figma" in `qtkd-figma`.

### Older code

Some `customers`, `dashboard` and `pricing` files call `apiRequest` directly instead of through `api/`, and a few pages exceed 600 lines. Leave them unless the task touches them; do not copy these forms into new code.

## References

The React rules were checked against the Vercel skill [vercel-react-best-practices](https://skills.sh/vercel-labs/agent-skills/vercel-react-best-practices) (MIT). Its Next.js and server rules do not apply here.
