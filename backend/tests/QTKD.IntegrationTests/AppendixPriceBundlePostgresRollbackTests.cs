using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.ContractApprovals;
using QTKD.Domain.Contracts;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using Xunit;

namespace QTKD.IntegrationTests;

// Opt-in (QTKD_APPROVAL_ROLLBACK_CONNECTION). A price version drafted with an appendix is reviewed with it and applied only
// after the appendix is signed; every change stays in one transaction that always rolls back.
public sealed class AppendixPriceBundlePostgresRollbackTests
{
    private sealed record Fixture(Guid Owner, Guid SalesHead, Guid LegalStaff, Guid LegalHead, Guid BoardMember, Guid BoardHead,
        Guid Parent, Guid Appendix, Guid Version, string VersionCode);

    private static async Task<Fixture> Arrange(Func<string, (string, object?)[], Task> exec, Func<string, (string, object?)[], Task<object?>> scalar,
        string prefix, DateOnly versionEnd)
    {
        var people = new (string Role, string Dept)[] { ("SalesStaff", "KD"), ("SalesManager", "KD"), ("LegalStaff", "PC"),
            ("LegalManager", "PC"), ("BoardMember", "BGD"), ("BoardChair", "BGD") };
        var ids = people.Select(_ => Guid.NewGuid()).ToArray();
        for (var i = 0; i < people.Length; i++)
            await exec("""
                INSERT INTO qtkd.user_account(user_account_id,username,company_email,password_hash,full_name,department_id,role,status,failed_login_count,must_change_password,can_sign)
                SELECT @id,@name,@email,'unused-test-hash',@name,department_id,@role::qtkd.user_role,'Active',0,false,false FROM qtkd.department WHERE code=@dept
                """, [("id", ids[i]), ("name", prefix + "." + i), ("email", prefix + "." + i + "@example.invalid"), ("role", people[i].Role), ("dept", people[i].Dept)]);
        var (owner, salesHead, legalStaff, legalHead, boardMember, boardHead) = (ids[0], ids[1], ids[2], ids[3], ids[4], ids[5]);
        await exec("UPDATE qtkd.department SET manager_id=@m WHERE code='KD'", [("m", salesHead)]);
        await exec("UPDATE qtkd.department SET manager_id=@m WHERE code='PC'", [("m", legalHead)]);
        await exec("UPDATE qtkd.department SET manager_id=@m WHERE code='BGD'", [("m", boardHead)]);
        var sales = (Guid)(await scalar("SELECT department_id FROM qtkd.department WHERE code='KD'", []))!;

        var parent = Guid.NewGuid();
        await exec("""
            INSERT INTO qtkd.contract(contract_id,customer_id,title,contract_type,start_date,end_date,contract_value,payment_terms,content,status,owner_id,owning_department_id)
            SELECT @id,customer_id,@title,'Test',CURRENT_DATE-10,CURRENT_DATE+60,1000,'Payment','Content','Draft',@owner,@dept
            FROM qtkd.customer WHERE status='Active' ORDER BY customer_id LIMIT 1
            """, [("id", parent), ("title", prefix), ("owner", owner), ("dept", sales)]);
        await exec("""
            INSERT INTO qtkd.contract_item(contract_id,service_id,area_id,area_name_snapshot)
            SELECT @id,s.service_id,a.area_id,a.area_name FROM qtkd.service s, qtkd.area a
            WHERE a.status='Active' AND a.parent_area_id IS NULL ORDER BY s.service_id,a.area_id LIMIT 1
            """, [("id", parent)]);
        // The contract and its first price list are already in force: only their status is set, their life cycle is not under test.
        await exec("SET LOCAL session_replication_role = replica", []);
        await exec("UPDATE qtkd.contract SET status='Active' WHERE contract_id=@id", [("id", parent)]);
        var source = Guid.NewGuid();
        await exec("""
            INSERT INTO qtkd.price_list(price_list_id,contract_id,version_no,effective_from,effective_to,status,created_by,owner_id,approved_at,applied_at,applied_from,applied_to)
            VALUES(@id,@parent,1,CURRENT_DATE-10,CURRENT_DATE+60,'Effective',@owner,@owner,now(),now(),CURRENT_DATE-10,CURRENT_DATE+60)
            """, [("id", source), ("parent", parent), ("owner", owner)]);
        await exec("""
            INSERT INTO qtkd.price_list_line(price_list_id,service_id,area_id,unit_price,unit,contract_item_id,contract_id,tax_rate,is_open,applied_from,applied_to)
            SELECT @id,service_id,area_id,80000,'container',contract_item_id,contract_id,8,false,CURRENT_DATE-10,CURRENT_DATE+60 FROM qtkd.contract_item WHERE contract_id=@parent
            """, [("id", source), ("parent", parent)]);
        await exec("SET LOCAL session_replication_role = origin", []);

        var appendix = Guid.NewGuid();
        await exec("""
            INSERT INTO qtkd.contract(contract_id,customer_id,title,contract_type,start_date,end_date,contract_value,payment_terms,content,status,owner_id,owning_department_id,document_type,parent_contract_id)
            SELECT @id,customer_id,@title,'Test',CURRENT_DATE+1,CURRENT_DATE+60,0,'Payment','Content','Draft',@owner,@dept,'Appendix',@parent
            FROM qtkd.contract WHERE contract_id=@parent
            """, [("id", appendix), ("title", prefix + " appendix"), ("owner", owner), ("dept", sales), ("parent", parent)]);
        await exec("""
            INSERT INTO qtkd.contract_appendix_detail(contract_id,created_by,adjustment_types,effective_from,service_changes,reason)
            VALUES(@id,@owner,'["price"]'::jsonb,CURRENT_DATE+1,'[]'::jsonb,'Điều chỉnh giá')
            """, [("id", appendix), ("owner", owner)]);

        var version = Guid.NewGuid();
        var versionCode = (string)(await scalar("""
            INSERT INTO qtkd.price_list(price_list_id,contract_id,version_no,parent_price_list_id,appendix_contract_id,adjustment_reason,effective_from,effective_to,status,created_by,owner_id)
            VALUES(@id,@parent,2,@source,@appendix,'Điều chỉnh theo phụ lục',CURRENT_DATE+1,@end,'Draft',@owner,@owner) RETURNING price_list_code
            """, [("id", version), ("parent", parent), ("source", source), ("appendix", appendix), ("end", versionEnd), ("owner", owner)]))!;
        await exec("""
            INSERT INTO qtkd.price_list_line(price_list_id,service_id,area_id,unit_price,unit,contract_item_id,contract_id,tax_rate)
            SELECT @id,service_id,area_id,90000,unit,contract_item_id,contract_id,tax_rate FROM qtkd.price_list_line WHERE price_list_id=@source
            """, [("id", version), ("source", source)]);
        await exec("""
            INSERT INTO qtkd.customer_response(price_list_id,version,result,document_name,document_path,document_content_type,document_size,snapshot,recorded_by)
            SELECT price_list_id,version,'Agreed','dong-y.pdf','rollback/none','application/pdf',1,'{}',@owner FROM qtkd.price_list WHERE price_list_id=@id
            """, [("id", version), ("owner", owner)]);
        return new(owner, salesHead, legalStaff, legalHead, boardMember, boardHead, parent, appendix, version, versionCode);
    }

    [ApprovalPostgresRollbackFact]
    public async Task Price_version_drafted_with_an_appendix_is_reviewed_with_it_and_applies_only_after_the_signature_then_rollback()
    {
        await using var db = new QtkdDbContext(QtkdPersistence.Options(Environment.GetEnvironmentVariable("QTKD_APPROVAL_ROLLBACK_CONNECTION")!));
        await db.Database.OpenConnectionAsync();
        await using var efTransaction = await db.Database.BeginTransactionAsync();
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var transaction = (NpgsqlTransaction)efTransaction.GetDbTransaction();
        var ct = CancellationToken.None;
        var prefix = "appendix.bundle." + Guid.NewGuid().ToString("N")[..12];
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
            var f = await Arrange((sql, args) => Exec(sql, args), (sql, args) => Scalar(sql, args), prefix, DateOnly.FromDateTime(DateTime.Today.AddDays(60)));
            async Task<string> PriceStatus() => (string)(await Scalar("SELECT status::text FROM qtkd.price_list WHERE price_list_id=@id", ("id", f.Version)))!;
            async Task<string> Readiness() => (string)(await Scalar("SELECT qtkd.price_readiness(@id, CURRENT_DATE+1)->>'code'", ("id", f.Version)))!;

            var contracts = new ContractRepository(db);
            var store = new ContractApprovalRepository(db, new NotificationDeliveryRepository(db));
            var engine = new ContractApprovalEngine(store, new(), TimeProvider.System);
            var assignment = new ApprovalAssignmentService(new ApprovalAssignmentRepository(db));
            async Task<ReviewDocument> Read() => (await store.Read(f.Appendix, ct))!;
            async Task Act(string step, string action) => await engine.Execute(WorkflowEngineTests.Command(await Read(), step, action), ct);
            async Task Assign(Guid head, string step, Guid assignee)
            {
                var document = await Read();
                await assignment.Assign(new Actor(head, "", Guid.Empty, ""), f.Appendix, new(document.RoundId, document.Steps.Single(s => s.Key == step).Id, document.Version, assignee), ct);
            }
            async Task Submit(string from)
            {
                var current = (int)(await Scalar("SELECT version FROM qtkd.contract WHERE contract_id=@id", ("id", f.Appendix)))!;
                Assert.True(await contracts.TryMarkSubmittedAsync(f.Appendix, from, current, ct));
                await contracts.StartRoundAsync(f.Appendix, f.Owner, f.SalesHead, ct);
            }

            // Trình phụ lục kéo bảng giá cùng đi: bảng giá sang Submitted và được ghim vào lượt duyệt của phụ lục.
            await Submit("Draft");
            var submitted = await Read();
            Assert.Equal(("appendix", "submitted", 1), (submitted.DocumentType, submitted.Status, submitted.RoundNo));
            Assert.Equal(f.VersionCode, Assert.Single(submitted.PriceLists!).Code);
            Assert.Equal(90000m, Assert.Single(submitted.PriceLists![0].Lines).UnitPrice);
            Assert.Equal("Submitted", await PriceStatus());

            // Trả sửa phụ lục thì bảng giá cũng được trả sửa, rồi cùng trình lại ở lượt 2.
            await Act("sales", "accept");
            Assert.Equal("UnderReview", await PriceStatus());
            await Act("sales", "revision");
            Assert.Equal("RevisionRequested", await PriceStatus());
            await Submit("RevisionRequested");
            Assert.Equal(("submitted", 2), ((await Read()).Status, (await Read()).RoundNo));
            Assert.Equal("Submitted", await PriceStatus());

            await Act("sales", "accept");
            await Act("sales", "approve");
            Assert.Equal("UnderReview", await PriceStatus());
            await Assign(f.LegalHead, "legal", f.LegalStaff);
            await Act("legal", "accept");
            await Act("legal", "approve");
            await Assign(f.BoardHead, "board", f.BoardMember);
            await Act("board", "accept");
            Assert.Equal("UnderReview", await PriceStatus());
            await Act("board", "approve");
            Assert.Equal(("approved", "completed"), ((await Read()).Status, (await Read()).RoundResult));
            Assert.Equal("Approved", await PriceStatus());
            Assert.NotNull(await Scalar("SELECT approved_at FROM qtkd.price_list WHERE price_list_id=@id", ("id", f.Version)));

            // Đã gửi khách và kế toán, đến ngày hiệu lực, nhưng phụ lục mới được duyệt: chờ chữ ký phụ lục.
            foreach (var party in new[] { "customer", "accounting" })
                await Exec("""
                    INSERT INTO qtkd.mail_outbox(mail_outbox_id,party,recipient,body,state,attempts,next_attempt_at,sent_at,record_type,price_list_id,purpose,channel,content_version,subject,created_by)
                    SELECT gen_random_uuid(),@party,'nhan@example.invalid','Bảng giá','Sent',0,now(),now(),'PriceList',price_list_id,'PriceListOfficial','Email',version,'Bảng giá',@owner
                    FROM qtkd.price_list WHERE price_list_id=@id
                    """, ("party", party), ("id", f.Version), ("owner", f.Owner));
            Assert.Equal("WAIT_APPENDIX", await Readiness());

            await Exec("SET LOCAL session_replication_role = replica");
            await Exec("UPDATE qtkd.contract SET status='Signed' WHERE contract_id=@id", ("id", f.Appendix));
            await Exec("SET LOCAL session_replication_role = origin");
            Assert.Equal("READY", await Readiness());
        }
        finally { await efTransaction.RollbackAsync(); }
        await using var cleanup = new NpgsqlCommand("SELECT count(*) FROM qtkd.user_account WHERE username LIKE @prefix", connection);
        cleanup.Parameters.AddWithValue("prefix", prefix + "%");
        Assert.Equal(0L, await cleanup.ExecuteScalarAsync());
    }

    [ApprovalPostgresRollbackFact]
    public async Task Price_version_may_end_after_the_contract_only_while_its_appendix_is_unsigned_then_rollback()
    {
        await using var db = new QtkdDbContext(QtkdPersistence.Options(Environment.GetEnvironmentVariable("QTKD_APPROVAL_ROLLBACK_CONNECTION")!));
        await db.Database.OpenConnectionAsync();
        await using var efTransaction = await db.Database.BeginTransactionAsync();
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var transaction = (NpgsqlTransaction)efTransaction.GetDbTransaction();
        var prefix = "appendix.dates." + Guid.NewGuid().ToString("N")[..12];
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
            // The contract ends in 60 days; the price version ends 30 days later, which only an extension could allow.
            var f = await Arrange((sql, args) => Exec(sql, args), (sql, args) => Scalar(sql, args), prefix, DateOnly.FromDateTime(DateTime.Today.AddDays(90)));
            async Task<string> PriceStatus() => (string)(await Scalar("SELECT status::text FROM qtkd.price_list WHERE price_list_id=@id", ("id", f.Version)))!;
            Task Submit() => Exec("UPDATE qtkd.price_list SET status='Submitted' WHERE price_list_id=@id", ("id", f.Version));
            async Task Sign(string status)
            {
                await Exec("SET LOCAL session_replication_role = replica");
                await Exec("UPDATE qtkd.contract SET status=@s::qtkd.contract_status WHERE contract_id=@id", ("s", status), ("id", f.Appendix));
                await Exec("SET LOCAL session_replication_role = origin");
            }

            // The appendix is unsigned, so the contract has not been extended yet and the period is bounded by the application.
            await Exec("SAVEPOINT unsigned");
            await Submit();
            Assert.Equal("Submitted", await PriceStatus());
            await Exec("ROLLBACK TO SAVEPOINT unsigned");

            // Once the appendix is signed the contract end is final and the same period is rejected.
            await Sign("Signed");
            var rejected = await Assert.ThrowsAsync<PostgresException>(Submit);
            Assert.Contains("PRICE_DATE_OUTSIDE_RANGE", rejected.MessageText);
        }
        finally { await efTransaction.RollbackAsync(); }
    }
}
