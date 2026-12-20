# Dashboard To-do and Charts Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans.

**Goal:** Every role has a to-do card and can read its workload at a glance.

**Architecture:** Charts are one shared React component fed by the task rows each page already loads. Only the chief accountant needs backend work.

**Tech Stack:** .NET + xUnit, React + TypeScript, inline SVG/CSS, `node --test`.

**Spec:** docs/superpowers/specs/2026-12-20-dashboard-todo-charts-design.md

## Global Constraints

- No chart library, no new API, no DB schema change.
- Easy to read: few words, few colours; no spec codes in code or test names.
- Sales staff charts stay as they are.
- No commits unless the user asks.

## Review Focus

- A statement the chief accountant did not create must not appear as their create/reconcile/issue task.
- Zero tasks: charts show an empty state, not NaN or blank SVG.
- More than three record types: the donut folds the rest into "Khác".
- Month grouping uses Vietnam time (a decision at 18:00 UTC on the last day belongs to the next month).
- Admin: one data source failing still shows the others, marked incomplete.

---

### Task 1: Chief accountant dashboard data

**Files:** `AccountingDashboardService.cs`, `IAccountingDashboardRepository.cs`, `AccountingDashboardRepository.cs`, `AccountingDashboardServiceTests.cs`

**Interfaces — Produces:** `AccountingStatementRow(..., Guid CreatedBy)`, `AccountingChangeRow(..., Guid CreatedBy)`, `AccountingCounts(..., int ToAssign)`; task kind `"Assign"` with action `"assign"`.

- [ ] Failing tests: `Chief_accountant_gets_statements_to_assign_and_own_work_only`, `Chief_accountant_does_not_get_unbilled_periods_as_tasks`
- [ ] Run `dotnet test backend/tests/QTKD.UnitTests --filter FullyQualifiedName~AccountingDashboard`: FAIL
- [ ] Implement; `Submitted` + step `PaymentApprovalRoute.AccountingReviewStepName` + no assignee = `Assign`
- [ ] Re-run: PASS

### Task 2: Chief accountant page

**Files:** `accountingDashboardApi.ts`, `AccountingWorkspace.tsx`, `DashboardPage.tsx`

- [ ] `TP_KTOAN` renders `AccountingWorkspace manager`; cards: chờ phân công, cần sửa, chờ gửi ký, chờ phát hành, chưa lập bảng
- [ ] `npm run typecheck`: clean

### Task 3: Shared charts

**Files:** create `utils/taskCharts.ts`, `components/TaskCharts.tsx` + `.css`, `frontend/tests/task-charts.test.mjs`

**Interfaces — Produces:** `typeSlices(rows: {recordType: string; recordLabel: string}[]): {label: string; count: number}[]` (max 4, last "Khác"); `waitBuckets(rows: {waitDays: number}[]): number[]` (`[today, 1–2 days, 3+]`); `monthlyDecisions(rows: {decision: string; decidedAt: string}[], now: number): {month: string; approve: number; revise: number; reject: number}[]` (6 months, oldest first, `month` = `YYYY-MM`); `<TodoOverview tasks={WorkTask[]}>{first task card}</TodoOverview>`.

- [ ] Failing node tests for the three functions: FAIL
- [ ] Implement functions, then the component: PASS, typecheck clean

### Task 4: Apply to role pages

**Files:** `SalesManagerWorkspace.tsx`, `OperationsStaffWorkspace.tsx`, `OperationsManagerWorkspace.tsx`, `LegalWorkspace.tsx`, `AccountingWorkspace.tsx`, `BoardWorkspace.tsx`

- [ ] Wrap `FirstTaskCard` in `TodoOverview`; typecheck clean

### Task 5: Admin to-do

**Files:** create `components/AdminTodo.tsx` from the queue in `AdminWorkspace.tsx`; modify `ActivityDashboardPage.tsx`; delete `AdminWorkspace.tsx`, its export, and CSS if unused

- [ ] To-do queue and type donut sit above the activity filters, loaded independently of them; typecheck clean

### Task 6: Board trend

**Files:** create `components/DecisionTrendCard.tsx`; modify `BoardWorkspace.tsx`

- [ ] Uses `boardDashboardApi` history and `monthlyDecisions`; typecheck clean

### Task 7: Verify

- [ ] `dotnet test backend/tests/QTKD.UnitTests`, `npm run typecheck`, `npm run build`, `node --test tests/*.test.mjs`
- [ ] Open each role on a throwaway DB (needs Docker Desktop on)
