using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.ContractApprovals;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using Xunit;

namespace QTKD.IntegrationTests;

// Opt-in (QTKD_APPROVAL_ROLLBACK_CONNECTION). SYS-CTR-04 → 09 trên PostgreSQL thật: trình qua ContractService + ContractRepository (EF Core),
// rồi tiếp nhận, phân công, chấp thuận, bàn giao bằng module duyệt. Mọi thay đổi nằm trong một transaction và luôn rollback.
public sealed class SubmissionApprovalPostgresRollbackTests
{
    [ApprovalPostgresRollbackFact]
    public async Task Submitted_contract_runs_sales_legal_board_with_a_stable_version_then_rollback()
    {
        // The connection comes from QtkdDbContext so EF's PostgreSQL enum mapping applies to the contract repository.
        await using var db = new QtkdDbContext(QtkdPersistence.Options(Environment.GetEnvironmentVariable("QTKD_APPROVAL_ROLLBACK_CONNECTION")!));
        var activeArea = await db.Areas.AsNoTracking().Where(area => area.Status == QTKD.Domain.Enums.ActiveStatus.Active)
            .Select(area => new { area.AreaId, area.Status }).FirstAsync();
        Assert.Equal(QTKD.Domain.Enums.ActiveStatus.Active, activeArea.Status);
        await db.Database.OpenConnectionAsync();
        await using var efTransaction = await db.Database.BeginTransactionAsync();
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var transaction = (NpgsqlTransaction)efTransaction.GetDbTransaction();
        var ct = CancellationToken.None;
        var prefix = "submit.rollback." + Guid.NewGuid().ToString("N")[..12];
        async Task Exec(string sql, params (string Name, object? Value)[] args)
        {
            await using var cmd = ApprovalPostgresRollbackTests.Command(connection, transaction, sql, args);
            await cmd.ExecuteNonQueryAsync();
        }
        async Task<object?> Scalar(string sql, params (string Name, object? Value)[] args)
        {
            await using var cmd = ApprovalPostgresRollbackTests.Command(connection, transaction, sql, args);
            return await cmd.ExecuteScalarAsync();
        }
        try
        {
            // owner, TP KD, NV Pháp chế, TP Pháp chế, thành viên BGĐ, Tổng Giám đốc
            var people = new (string Role, string Dept)[] { ("SalesStaff", "KD"), ("SalesManager", "KD"), ("LegalStaff", "PC"),
                ("LegalManager", "PC"), ("BoardMember", "BGD"), ("BoardChair", "BGD") };
            var ids = people.Select(_ => Guid.NewGuid()).ToArray();
            for (var i = 0; i < people.Length; i++)
                await Exec("""
                    INSERT INTO qtkd.user_account(user_account_id,username,company_email,password_hash,full_name,department_id,role,status,failed_login_count,must_change_password,can_sign)
                    SELECT @id,@name,@email,'unused-test-hash',@name,department_id,@role::qtkd.user_role,'Active',0,false,false FROM qtkd.department WHERE code=@dept
                    """, ("id", ids[i]), ("name", prefix + "." + i), ("email", prefix + "." + i + "@example.invalid"), ("role", people[i].Role), ("dept", people[i].Dept));
            var (owner, salesHead, legalStaff, legalHead, boardMember, boardHead) = (ids[0], ids[1], ids[2], ids[3], ids[4], ids[5]);
            await Exec("UPDATE qtkd.department SET manager_id=@m WHERE code='KD'", ("m", salesHead));
            await Exec("UPDATE qtkd.department SET manager_id=@m WHERE code='PC'", ("m", legalHead));
            await Exec("UPDATE qtkd.department SET manager_id=@m WHERE code='BGD'", ("m", boardHead));
            var sales = (Guid)(await Scalar("SELECT department_id FROM qtkd.department WHERE code='KD'"))!;

            // Hồ sơ Nháp đủ điều kiện: một hạng mục ở khu vực gốc đang Hoạt động và một tệp đính kèm.
            var id = Guid.NewGuid();
            var code = (string)(await Scalar("""
                INSERT INTO qtkd.contract(contract_id,customer_id,title,contract_type,start_date,end_date,contract_value,payment_terms,content,status,owner_id,owning_department_id)
                SELECT @id,customer_id,@title,'Test',CURRENT_DATE,CURRENT_DATE+30,1000,'Payment','Content','Draft',@owner,@dept
                FROM qtkd.customer WHERE status='Active' ORDER BY customer_id LIMIT 1
                RETURNING contract_code
                """, ("id", id), ("title", prefix), ("owner", owner), ("dept", sales)))!;
            await Exec("""
                INSERT INTO qtkd.contract_item(contract_id,service_id,area_id,area_name_snapshot)
                SELECT @id,s.service_id,a.area_id,a.area_name FROM qtkd.service s, qtkd.area a
                WHERE a.status='Active' AND a.parent_area_id IS NULL ORDER BY s.service_id,a.area_id LIMIT 1
                """, ("id", id));
            await Exec("""
                INSERT INTO qtkd.attachment(record_type,contract_id,file_name,file_path,uploaded_by,content_type,file_size)
                VALUES('Contract',@id,'hop-dong.pdf','rollback/none',@owner,'application/pdf',1)
                """, ("id", id), ("owner", owner));
            await Exec("""
                WITH p AS (
                    INSERT INTO qtkd.price_list(contract_id,effective_from,effective_to,status,created_by,owner_id)
                    VALUES(@id,CURRENT_DATE,CURRENT_DATE+30,'Draft',@owner,@owner)
                    RETURNING price_list_id, version)
                INSERT INTO qtkd.customer_response(price_list_id,version,result,document_name,document_path,document_content_type,document_size,snapshot,recorded_by)
                SELECT price_list_id,version,'Agreed','dong-y.pdf','rollback/none','application/pdf',1,'{}',@owner FROM p
                """, ("id", id), ("owner", owner));

            async Task<string> PriceStatus() => (string)(await Scalar("SELECT status::text FROM qtkd.price_list WHERE contract_id=@id", ("id", id)))!;
            var actor = new Actor(owner, "SalesStaff", sales, prefix);
            var contracts = new ContractService(null!, new RollbackContracts(new ContractRepository(db)));
            Task<JsonObject> Submit() => contracts.Submit(actor, code, Guid.NewGuid().ToString(), ct);
            var submitted = await Submit();
            Assert.Equal("submitted", submitted["contract"]!["status"]!.GetValue<string>());

            var store = new ContractApprovalRepository(db, new NotificationDeliveryRepository(db));
            var engine = new ContractApprovalEngine(store, new(), TimeProvider.System);
            var assignment = new ApprovalAssignmentService(new ApprovalAssignmentRepository(db));
            async Task<ReviewDocument> Read() => (await store.Read(id, ct))!;
            async Task Act(string step, string action) => await engine.Execute(WorkflowEngineTests.Command(await Read(), step, action), ct);
            async Task Assign(Guid head, string step, Guid assignee)
            {
                var document = await Read();
                await assignment.Assign(new Actor(head, "", Guid.Empty, ""), id, new(document.RoundId, document.Steps.Single(s => s.Key == step).Id, document.Version, assignee), ct);
            }

            // Trình: bước đầu giao TP KD; Pháp chế và BGĐ chờ phân công; lượt ghi đúng version hiện tại.
            var document = await Read();
            Assert.Equal(("submitted", 1), (document.Status, document.RoundNo));
            Assert.Equal(["pending-accept", "waiting", "waiting"], document.Steps.Select(s => s.State));
            Assert.Equal(salesHead, document.Steps[0].AssigneeId);
            Assert.Equal(document.Version, document.SubmittedVersion);
            Assert.Equal("Submitted", await PriceStatus());
            Assert.Single(document.PriceLists!);
            Assert.Equal(1L, await Scalar("SELECT count(*) FROM qtkd.notification WHERE record_id=@id AND recipient_id=@m", ("id", id), ("m", salesHead)));
            var twice = await Assert.ThrowsAsync<BusinessException>(Submit);
            Assert.Equal("STATUS", twice.Code);

            // A1: TP KD yêu cầu chỉnh sửa, người phụ trách trình lại → lượt 2 bắt đầu lại từ TP KD.
            await Act("sales", "accept");
            await Act("sales", "revision");
            Assert.Equal(("revision-requested", "revision"), ((await Read()).Status, (await Read()).RoundResult));
            Assert.Equal("RevisionRequested", await PriceStatus());
            await Submit();
            Assert.Equal("Submitted", await PriceStatus());
            document = await Read();
            Assert.Equal(("submitted", 2), (document.Status, document.RoundNo));
            Assert.Equal(["pending-accept", "waiting", "waiting"], document.Steps.Select(s => s.State));

            await Act("sales", "accept");
            await Act("sales", "approve");
            Assert.Equal(["done", "unassigned", "waiting"], (await Read()).Steps.Select(s => s.State));
            Assert.Equal("UnderReview", await PriceStatus());

            Assert.Equal(["legal"], (await assignment.Board(new Actor(legalHead, "LegalManager", Guid.Empty, ""), ct)).Single(i => i.Document.Id == id).ManagedSteps);
            await Assign(legalHead, "legal", legalStaff);
            Assert.Equal("pending-accept", (await Read()).Steps[1].State);
            await Act("legal", "accept");
            await Act("legal", "approve");
            Assert.Equal(["done", "done", "unassigned"], (await Read()).Steps.Select(s => s.State));
            Assert.Equal(["board"], (await assignment.Board(new Actor(boardHead, "BoardChair", Guid.Empty, ""), ct)).Single(i => i.Document.Id == id).ManagedSteps);
            Assert.Equal(1L, await Scalar("SELECT count(*) FROM qtkd.notification WHERE record_id=@id AND recipient_id=@m AND content LIKE 'Cần phân công%'", ("id", id), ("m", boardHead)));
            await Assign(boardHead, "board", boardMember);
            await Act("board", "accept");
            await Act("board", "approve");

            var approved = await Read();
            Assert.Equal(("approved", "completed"), (approved.Status, approved.RoundResult));
            Assert.All(approved.Steps, s => Assert.Equal(("done", "approve"), (s.State, s.Decision)));
            Assert.Equal(approved.SubmittedVersion, approved.Version);
            Assert.Equal("Approved", await PriceStatus());
            Assert.NotNull(await Scalar("SELECT approved_at FROM qtkd.price_list WHERE contract_id=@id", ("id", id)));
            // The same EF publication used by background delivery/manual retry operates on real PostgreSQL enums.
            // It changes only inbox delivery state, preserving approval history and the approved contract version.
            var delivery = new NotificationDeliveryRepository(db);
            var notificationCount = await Scalar("SELECT count(*) FROM qtkd.notification WHERE record_id=@id", ("id", id));
            var auditCount = await Scalar("SELECT count(*) FROM qtkd.audit_log WHERE entity_id=@id", ("id", id));
            Assert.True(await delivery.PublishPendingAsync(1000, id, ct) > 0);
            Assert.Equal(0, await delivery.PublishPendingAsync(1000, id, ct));
            Assert.Equal(notificationCount, await Scalar("SELECT count(*) FROM qtkd.notification WHERE record_id=@id AND send_status='Sent'", ("id", id)));
            Assert.Equal(auditCount, await Scalar("SELECT count(*) FROM qtkd.audit_log WHERE entity_id=@id", ("id", id)));
            var afterDelivery = await Read();
            Assert.Equal((approved.Status, approved.Version, approved.RoundResult), (afterDelivery.Status, afterDelivery.Version, afterDelivery.RoundResult));
            Assert.Equal(approved.Steps, afterDelivery.Steps);
            Assert.Null(afterDelivery.PendingTask);
        }
        finally { await efTransaction.RollbackAsync(); }
        await using var cleanup = new NpgsqlCommand("SELECT count(*) FROM qtkd.user_account WHERE username LIKE @prefix", connection);
        cleanup.Parameters.AddWithValue("prefix", prefix + "%");
        Assert.Equal(0L, await cleanup.ExecuteScalarAsync());
    }

    // The test transaction is already open and always rolls back: run the submission in it, like the API's
    // idempotent transaction would, and delegate everything else to the real repository.
    internal sealed class RollbackContracts(IContractRepository inner) : IContractRepository
    {
        public Task<JsonObject> IdempotentAsync(Actor actor, string operation, string key, object payload, Func<Task<JsonObject>> action, CancellationToken ct) => action();
        public Task<ContractRecord?> FindAsync(Actor actor, string code, CancellationToken ct) => inner.FindAsync(actor, code, ct);
        public Task<IReadOnlyList<CustomerContractRecord>> CustomerContractsAsync(Actor actor, string customerCode, CancellationToken ct) => inner.CustomerContractsAsync(actor, customerCode, ct);
        public Task<bool> HasPendingCancellationAsync(Guid contractId, CancellationToken ct) => inner.HasPendingCancellationAsync(contractId, ct);
        public Task<bool> HasPriceListAsync(Guid contractId, CancellationToken ct) => inner.HasPriceListAsync(contractId, ct);
        public Task<IReadOnlyList<string>> UnconfirmedPriceListsAsync(Guid contractId, CancellationToken ct) => inner.UnconfirmedPriceListsAsync(contractId, ct);
        public Task<IReadOnlyList<string>> InactiveAreaItemsAsync(Guid contractId, CancellationToken ct) => inner.InactiveAreaItemsAsync(contractId, ct);
        public Task<SalesReviewer?> FindSalesReviewerAsync(Guid contractId, CancellationToken ct) => inner.FindSalesReviewerAsync(contractId, ct);
        public Task<bool> TryMarkSubmittedAsync(Guid contractId, string status, int version, CancellationToken ct) => inner.TryMarkSubmittedAsync(contractId, status, version, ct);
        public Task<int> StartRoundAsync(Guid contractId, Guid submittedBy, Guid reviewerId, CancellationToken ct) => inner.StartRoundAsync(contractId, submittedBy, reviewerId, ct);
        public Task NotifyAsync(Guid recipientId, Guid contractId, string content, CancellationToken ct) => inner.NotifyAsync(recipientId, contractId, content, ct);
        public Task AuditAsync(Guid contractId, string action, Guid actorId, string? beforeStatus, string afterStatus,
            JsonObject? before, JsonObject after, string? note, CancellationToken ct) =>
            inner.AuditAsync(contractId, action, actorId, beforeStatus, afterStatus, before, after, note, ct);
    }
}
