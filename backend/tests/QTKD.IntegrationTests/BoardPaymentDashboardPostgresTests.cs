using Microsoft.EntityFrameworkCore;
using QTKD.Application.Features.Dashboard;
using QTKD.Application.Features.Payments;
using QTKD.Application.Features.Workflows;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class BoardPaymentDashboardPostgresTests
{
    [ApprovalPostgresRollbackFact]
    public async Task Only_the_current_board_approver_sees_the_payment_task()
    {
        await using var db = new QtkdDbContext(QtkdPersistence.Options(
            Environment.GetEnvironmentVariable("QTKD_APPROVAL_ROLLBACK_CONNECTION")!));
        await using var transaction = await db.Database.BeginTransactionAsync();
        var dashboard = new BoardDashboardService(new BoardDashboardRepository(db), TimeProvider.System);
        var deputy = await ActorFor(UserRole.BoardMember);
        var chair = await ActorFor(UserRole.BoardChair);
        var creator = await ActorFor(UserRole.AccountingManager);
        var sales = await ActorFor(UserRole.SalesStaff);
        var operations = await ActorFor(UserRole.OperationsManager);

        foreach (var value in new[] { BoardApprovalPolicy.Threshold - 1, BoardApprovalPolicy.Threshold })
        {
            var payment = await CreateStatement(value);
            var round = new ApprovalRound
            {
                RoundId = Guid.NewGuid(), StatementId = payment.StatementId, RecordType = DocumentRecordType.PaymentStatement,
                RecordVersion = 1, RoundNo = 1, SubmittedBy = creator.Id, SubmittedAt = DateTime.UtcNow, RecordSnapshot = "{}"
            };
            var steps = BoardApprovalPolicy.ResolveStages(value).Select((stage, index) => new ApprovalStep
            {
                StepId = Guid.NewGuid(), RoundId = round.RoundId, StepOrder = index + 1,
                StepName = PaymentApprovalRoute.BoardStepName(stage.Role, stage.RequiresSignature),
                StepStatus = ApprovalStepStatus.NotStarted
            }).ToArray();
            Assert.Equal(value < BoardApprovalPolicy.Threshold ? 1 : 2, steps.Length);
            Assign(steps[0], deputy);
            db.Add(round);
            db.AddRange(steps);
            await db.SaveChangesAsync();
            await CheckTask(deputy, payment, true);
            await CheckTask(chair, payment, false);

            if (steps.Length == 2)
            {
                steps[0].StepStatus = ApprovalStepStatus.Completed;
                steps[0].Decision = ApprovalDecision.Approve;
                steps[0].DecidedAt = DateTime.UtcNow;
                steps[0].DecidedBy = deputy.Id;
                steps[0].Comment = "Đồng ý";
                // The database checks the previous decision before the next assignment.
                await db.SaveChangesAsync();
                Assign(steps[1], chair);
                await db.SaveChangesAsync();
                await CheckTask(deputy, payment, false);
                await CheckTask(chair, payment, true);
            }
        }
        await transaction.RollbackAsync();

        async Task<Actor> ActorFor(UserRole role)
        {
            var user = await db.UserAccounts.AsNoTracking().OrderBy(u => u.UserId)
                .FirstAsync(u => u.Role == role && u.Status == UserStatus.Active);
            return new Actor(user.UserId, role.ToString(), user.DepartmentId, user.FullName);
        }

        static void Assign(ApprovalStep step, Actor actor)
        {
            step.StepStatus = ApprovalStepStatus.Pending;
            step.AssigneeId = actor.Id;
            step.AssignedAt = DateTime.UtcNow;
        }

        async Task CheckTask(Actor actor, PaymentStatement payment, bool expected)
        {
            var view = await dashboard.Get(actor, default);
            var tasks = view.Tasks.Where(t => t.PaymentCode == payment.Code).ToList();
            if (!expected) { Assert.Empty(tasks); return; }
            var task = Assert.Single(tasks);
            Assert.Equal(("PaymentStatement", "pay-approve", payment.StatementId.ToString()),
                (task.RecordType, task.PrimaryAction, task.Ref));
        }

        async Task<PaymentStatement> CreateStatement(decimal value)
        {
            var contractId = Guid.NewGuid();
            var priceId = Guid.NewGuid();
            var periodId = Guid.NewGuid();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO qtkd.contract(contract_id,customer_id,title,contract_type,start_date,end_date,contract_value,
                    payment_terms,content,status,owner_id,owning_department_id)
                SELECT {contractId},customer_id,'Board dashboard test','Test','2026-01-01','2026-12-31',{value},
                    'Payment','Content','Active',{sales.Id},{sales.DepartmentId}
                FROM qtkd.customer WHERE status='Active' ORDER BY customer_id LIMIT 1;
                INSERT INTO qtkd.price_list(price_list_id,contract_id,effective_from,effective_to,created_by,owner_id)
                VALUES ({priceId},{contractId},'2026-01-01','2026-12-31',{sales.Id},{sales.Id});
                INSERT INTO qtkd.volume_period(volume_period_id,contract_id,billing_period,status,revision)
                VALUES ({periodId},{contractId},'2026-10','Confirmed',1);
                UPDATE qtkd.volume_period SET status='Locked',locked_by={operations.Id},locked_at=now()
                WHERE volume_period_id={periodId};
                INSERT INTO qtkd.volume_period_version(volume_period_version_id,volume_period_id,revision,snapshot,locked_by,locked_at)
                VALUES ({Guid.NewGuid()},{periodId},1,jsonb_build_object(),{operations.Id},now());
                """);
            var statement = new PaymentStatement
            {
                StatementId = Guid.NewGuid(), Code = $"BTT-2026-{Random.Shared.Next(100000, 999999)}",
                ContractId = contractId, BillingPeriod = "2026-10", PriceListId = priceId, VolumePeriodId = periodId,
                VolumeRevision = 1, CustomerNameSnapshot = "Test", Subtotal = 1000, TotalAmount = 1000,
                Status = PaymentStatus.Submitted, CreatedBy = creator.Id, CreatedByRole = UserRole.AccountingManager,
                CreatedAt = DateTime.UtcNow
            };
            db.Add(statement);
            await db.SaveChangesAsync();
            return statement;
        }
    }
}
