---
name: qtkd-backend-dotnet
description: Use when writing, changing or reviewing QTKD backend code in C#, ASP.NET Core or EF Core - controllers, services, validators, repositories, queries, transactions, migrations, background workers or xUnit tests.
---

# Backend: ASP.NET Core and EF Core

.NET 10, controllers, EF Core 10 on PostgreSQL, xUnit. These rules describe how the QTKD code is written; each one names a file to copy from. Read the module pattern in `docs/architecture/STRUCTURE.md` first. For the endpoint contract (routes, status codes, CSRF) see step 2 of `qtkd-implement`.

Keep the style of the module you are editing. The repo has no minimal APIs, MediatR, AutoMapper, FluentValidation or generic repository: do not add them.

Paths below start at `backend/src/`.

## When to use

- Writing or changing a controller, service, validator, repository, query, migration, background worker or backend test.
- Reviewing backend code for correctness, speed or concurrency.
- Not for: choosing what the endpoint must do (`qtkd-read-spec`, `qtkd-implement`) or frontend code (`qtkd-frontend-react`).

## Input

- The spec or the approved plan: actor, permission, scope, statuses, errors.
- The endpoint row from the wiring table in `qtkd-implement`, if an API is involved.
- The current code of the module, and the callers of what will change.

## Steps

1. Open the module and the model file named in the matching rule below. Note the module's own style.
2. If the schema changes, write the entity, table configuration and migration first.
3. Write the repository method: scope filter, lock, transaction, audit.
4. Write the validator and the service method, then the DTOs.
5. Write the controller action with its permission and CSRF attribute, and register new services in `Program.cs`.
6. Write the tests: success, each rejection, boundary, stale version, repeated submission.
7. Run the backend checks in `AGENTS.md`, and `npm run check` in `DB/` if the schema changed.

Skip a step the task does not need.

## Output

- Code and tests in the module's folders, with no change outside the scope.
- The migration, if the schema changed.
- A short report: what changed, the commands run with passed, failed and skipped counts, and what was not checked.

## Rules

### Controllers

Model: `QTKD.Api/Controllers/Notifications/NotificationsController.cs`.

- An action gets the actor with `await actor.Get(ct)`, calls a service and returns its result. Identity controllers call `IIdentityService` instead.
- Pass the `CancellationToken` from the action down to EF Core.
- Return DTOs, never entities. Do not accept the actor, role or department from the request.
- Throw `BusinessException(code, status, details)`; the middleware in `Program.cs` turns it into JSON.
- `try/catch` in a controller is only for turning malformed input into a `BusinessException` (`JsonException`, a broken protected token) or for public pages that return HTML (`PublicPaymentSigningController`).

### Services

- Take dependencies through the primary constructor. Inject the concrete service and register it with `AddScoped` in `Program.cs`. Interfaces are for repositories, external systems and the few existing service contracts such as `IIdentityService`.
- Split a large service into `partial` files by topic, as in `OutputService.Unlocks.cs` and `PaymentService.Customer.cs`.
- Validators are static classes that throw `BusinessException` (`PaymentValidator`). A module without a validator file checks input in the service.
- New DTOs are `sealed record`. Use a class with settable properties for query strings with optional values (`NotificationListQuery`). Keep them in the module's `Dtos` or `*Models.cs` file.
- Read the time from the injected `TimeProvider` (`clock.GetUtcNow()`). For a business date use `ContractCalendar.Today(clock)`; store UTC and show UTC+7.
- Money and quantities are `decimal`.
- No `.Wait()`, `GetAwaiter().GetResult()` or `async void`.
- Approval flows use `WorkflowEngine`.

### Repositories and queries

Model: `QTKD.Infrastructure/Repositories/NotificationRepository.cs`.

- Query with LINQ on `QtkdDbContext`. Read-only queries use `AsNoTracking()`.
- Load related data with `Select` projections or a second query by ids. Use `Include` only when the whole graph is needed.
- Put the user's scope in the `Where`, so an out-of-scope record behaves as missing (404).
- Filter, sort and page before `ToListAsync`. End the sort with a unique key when paging.
- Use `AnyAsync` for existence. Do not query inside a loop.
- Use `ExecuteUpdateAsync` for simple updates that need no loaded entity.
- One `DbContext` runs one query at a time: no `Task.WhenAll` on it.
- For SQL that LINQ cannot express, use interpolated `SqlQuery` or `ExecuteSqlAsync`. `SqlQueryRaw` is only for a constant SQL text with parameters passed separately, as in `OperationsDashboardRepository`. Never put a value into the SQL string.

### Writes, locks and concurrency

Model: `RequestAsync` and `DecideAsync` in `QTKD.Infrastructure/Repositories/PaymentCancellationRepository.cs`.

1. Open the transaction in the repository with `BeginTransactionAsync`.
2. Lock the row with `.ForUpdate()`, or a logical key with `AdvisoryLockAsync` (`Persistence/RowLocks.cs`).
3. Recheck status, scope and version on the locked row.
4. Take the time of the write from `db.ClockTimestampAsync(ct)`, or from the time the service passed in.
5. Add the change, the audit entry and the notification rows, then save and commit once.

- A stale version returns 409 with the module's own code, for example `PRICE_LIST_CHANGED`.
- Creates and submits that can be sent twice read the `Idempotency-Key` header, as in `ContractsController` and `PaymentsController`.
- Notifications and automatic notices are saved as pending rows in the same transaction; a `BackgroundService` sends them and retries. Model: `ContractDeliveryWorker`, `PaymentNoticeWorker`.
- When a user sends a document to a customer and must see the result, the service sends it through `IPriceMailSender` and writes a `MailOutbox` row; a failed send returns `MAIL_FAILED` (502). Model: `PriceConfirmationService`.

### Background workers

Create a scope per round with `IServiceScopeFactory`, stop on the `stoppingToken`, limit the batch and the attempts, and log the error code or type without personal data or secrets.

### Migrations

- One migration per schema change, named `<yyyyMMddHHmmss>_<WhatItDoes>`. Hand-written SQL goes in `Persistence/Migrations/Sql/<same name>.sql` and runs through `MigrationSql.Run`. Model: `20261219000200_TerminationCancelsPriceLists`.
- Do not edit a migration that is already merged.
- A non-null column or a new constraint needs a plan for existing rows.
- Run `npm run check` in `DB/`. Never apply to the shared Supabase from here.

### Tests

- xUnit with hand-written fakes nested in the test class (`FakeRepository`, `FakeClock`, `FakeStorage`). No mocking library.
- Names describe behaviour with underscores: `Stale_row_version_is_conflict_and_nothing_is_saved`.
- Place tests as listed in the testing section of STRUCTURE.md. SQLite ignores row locks, so locks and triggers need a PostgreSQL test on a temporary database.

### Older code

Some repositories still stamp rows with `DateTime.UtcNow`, and `Outputs`, `Prices` and `Pricing` keep files outside the standard folders. Leave them unless the task touches them; do not copy these forms into new code.

## References

The query and API rules were checked against [dotnet/skills](https://github.com/dotnet/skills) (`dotnet-webapi`, `optimizing-ef-core-queries`, MIT). Where they differ, this repo wins.
