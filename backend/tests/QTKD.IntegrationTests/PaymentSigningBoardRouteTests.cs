using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Features.Payments;
using QTKD.Application.Features.Workflows;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class PaymentSigningBoardRouteTests
{
    [Theory]
    [InlineData(3, 1_999_999_999L, UserRole.BoardMember)]
    [InlineData(3, 2_000_000_000L, UserRole.BoardChair)]
    [InlineData(3, 2_000_000_001L, UserRole.BoardChair)]
    [InlineData(2, 2_000_000_000L, UserRole.BoardMember)]
    public async Task Company_representative_is_selected_from_the_final_approved_stage(
        int version, long contractValue, UserRole expectedRole)
    {
        await using var fixture = await Fixture.Create();
        var round = await fixture.AddRound(version, contractValue);
        var (representative, role, _) = await fixture.Repository.FindFinalBoardRepresentative(round, default);
        Assert.Equal(expectedRole, role);

        Assert.NotNull(representative);
        Assert.Equal(expectedRole, representative.Role);
        Assert.Equal(expectedRole == UserRole.BoardChair ? fixture.Chair : fixture.Deputy, representative.Signer.Id);
    }

    [Fact]
    public async Task Company_role_remains_available_to_show_after_the_signer_becomes_inactive()
    {
        await using var fixture = await Fixture.Create();
        var round = await fixture.AddRound(3, 1_999_999_999L);
        await fixture.DisableDeputy();

        var (representative, role, _) = await fixture.Repository.FindFinalBoardRepresentative(round, default);
        Assert.Null(representative);
        Assert.Equal(UserRole.BoardMember, role);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task No_representative_is_returned_when_the_final_signing_stage_is_missing_or_mismatched(bool omitFinalStage)
    {
        await using var fixture = await Fixture.Create();
        var round = await fixture.AddRound(3, 2_000_000_000L, omitFinalStage, useDeputyForFinalStep: !omitFinalStage);

        var (representative, role, _) = await fixture.Repository.FindFinalBoardRepresentative(round, default);
        Assert.Null(representative);
        Assert.Null(role);
    }

    private sealed class Fixture(SqliteConnection connection, QtkdDbContext db) : IAsyncDisposable
    {
        public Guid Deputy { get; } = Guid.NewGuid();
        public Guid Chair { get; } = Guid.NewGuid();
        public PaymentWorkflowRepository Repository => new(db, TimeProvider.System);

        public Task DisableDeputy() => db.UserAccounts.Where(user => user.UserId == Deputy)
            .ExecuteUpdateAsync(update => update.SetProperty(user => user.Status, UserStatus.Disabled));

        public static async Task<Fixture> Create()
        {
            var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=False");
            await connection.OpenAsync();
            var db = new QtkdDbContext(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
            await db.Database.EnsureCreatedAsync();
            var fixture = new Fixture(connection, db);
            var board = new Department { DepartmentId = Guid.NewGuid(), Code = "BGD", DepartmentName = "Ban Giám đốc" };
            db.AddRange(board, User(fixture.Deputy, UserRole.BoardMember), User(fixture.Chair, UserRole.BoardChair));
            await db.SaveChangesAsync();
            await db.UserAccounts.ExecuteUpdateAsync(update => update.SetProperty(user => user.MustChangePassword, false));
            return fixture;

            UserAccount User(Guid id, UserRole role) => new()
            {
                UserId = id, DepartmentId = board.DepartmentId, Username = role.ToString(), FullName = role.ToString(),
                Role = role, Status = UserStatus.Active, CompanyEmail = $"{id:N}@example.invalid", PasswordHash = "test"
            };
        }

        public async Task<ApprovalRound> AddRound(
            int version, long contractValue, bool omitFinalStage = false, bool useDeputyForFinalStep = false)
        {
            var stages = version == 2
                ? new[] { new BoardApprovalStage(UserRole.BoardMember, true) }
                : BoardApprovalPolicy.ResolveStages(contractValue);
            var round = new ApprovalRound
            {
                RoundId = Guid.NewGuid(), StatementId = Guid.NewGuid(), Result = ApprovalResult.Completed, RoundNo = 1,
                RecordType = DocumentRecordType.PaymentStatement,
                RecordSnapshot = version == 2
                    ? """{"workflow":{"version":2,"targetBoardRole":"BoardMember","stages":["Ký duyệt"]}}"""
                    : JsonSerializer.Serialize(new
                    {
                        workflow = new
                        {
                            version, stages = stages.Select((stage, i) => new
                            {
                                order = i + 1, role = stage.Role.ToString(), department = "BGD",
                                type = stage.RequiresSignature ? PaymentApprovalRoute.BoardSignApprovalType : PaymentApprovalRoute.BoardReviewType,
                                requiresSignature = stage.RequiresSignature
                            })
                        }
                    })
            };
            db.Add(round);
            foreach (var (stage, index) in stages.Select((stage, index) => (stage, index)))
            {
                if (omitFinalStage && stage.RequiresSignature) continue;
                var signer = stage.Role == UserRole.BoardChair && !useDeputyForFinalStep ? Chair : Deputy;
                db.Add(new ApprovalStep
                {
                    StepId = Guid.NewGuid(), RoundId = round.RoundId, StepOrder = index + 1, AssigneeId = signer, DecidedBy = signer,
                    StepName = version == 2 ? PaymentApprovalRoute.BoardSignApprovalStepName : PaymentApprovalRoute.BoardStepName(stage.Role, stage.RequiresSignature),
                    Decision = ApprovalDecision.Approve, StepStatus = ApprovalStepStatus.Completed
                });
            }
            await db.SaveChangesAsync();
            return round;
        }

        public async ValueTask DisposeAsync()
        {
            await db.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
