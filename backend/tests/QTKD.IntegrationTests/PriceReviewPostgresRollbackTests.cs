using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.ContractApprovals;
using QTKD.Application.Features.Pricing;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using Xunit;

namespace QTKD.IntegrationTests;

// Opt-in (QTKD_APPROVAL_ROLLBACK_CONNECTION). A price list version goes through the shared approval engine on real PostgreSQL;
// every change stays in one transaction that always rolls back.
public sealed class PriceReviewPostgresRollbackTests
{
    private const string Snapshot = """
        {"workflow":{"version":1,"stages":["SalesManager","LegalStaff","BoardMember"]},
         "priceLists":[{"code":"BG-TEST","version":1,"effectiveFrom":"2026-01-01","effectiveTo":"2026-12-31",
           "lines":[{"service":"Lưu kho","area":null,"unit":"container","unitPrice":85000,"taxRate":8}]}]}
        """;

    [ApprovalPostgresRollbackFact]
    public async Task Price_list_runs_sales_legal_board_in_the_shared_engine_then_rollback()
    {
        await using var db = new QtkdDbContext(QtkdPersistence.Options(Environment.GetEnvironmentVariable("QTKD_APPROVAL_ROLLBACK_CONNECTION")!));
        await db.Database.OpenConnectionAsync();
        await using var efTransaction = await db.Database.BeginTransactionAsync();
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var transaction = (NpgsqlTransaction)efTransaction.GetDbTransaction();
        var ct = CancellationToken.None;
        var prefix = "price.rollback." + Guid.NewGuid().ToString("N")[..12];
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

            var contractId = Guid.NewGuid();
            await Exec("""
                INSERT INTO qtkd.contract(contract_id,customer_id,title,contract_type,start_date,end_date,contract_value,payment_terms,content,status,owner_id,owning_department_id)
                SELECT @id,customer_id,@title,'Test',CURRENT_DATE,CURRENT_DATE+30,1000,'Payment','Content','Draft',@owner,@dept
                FROM qtkd.customer WHERE status='Active' ORDER BY customer_id LIMIT 1
                """, ("id", contractId), ("title", prefix), ("owner", owner), ("dept", sales));
            var listId = (Guid)(await Scalar("""
                INSERT INTO qtkd.price_list(contract_id,effective_from,effective_to,status,created_by,owner_id)
                VALUES(@id,CURRENT_DATE,CURRENT_DATE+30,'Draft',@owner,@owner) RETURNING price_list_id
                """, ("id", contractId), ("owner", owner)))!;
            await Exec("UPDATE qtkd.price_list SET status='Submitted' WHERE price_list_id=@id", ("id", listId));
            var roundId = Guid.NewGuid();
            var version = (int)(await Scalar("SELECT version FROM qtkd.price_list WHERE price_list_id=@id", ("id", listId)))!;
            db.Add(new ApprovalRound { RoundId = roundId, RecordType = DocumentRecordType.PriceList, PriceListId = listId, RecordVersion = version,
                RoundNo = 1, SubmittedBy = owner, RecordSnapshot = Snapshot });
            db.AddRange(
                new ApprovalStep { RoundId = roundId, StepName = "Rà soát kinh doanh", StepOrder = 1, AssigneeId = salesHead, AssignedAt = DateTime.UtcNow, StepStatus = ApprovalStepStatus.Pending },
                new ApprovalStep { RoundId = roundId, StepName = "Rà soát pháp lý", StepOrder = 2, StepStatus = ApprovalStepStatus.NotStarted },
                new ApprovalStep { RoundId = roundId, StepName = "Phê duyệt", StepOrder = 3, StepStatus = ApprovalStepStatus.NotStarted });
            await db.SaveChangesAsync(ct);

            async Task<string> PriceStatus() => (string)(await Scalar("SELECT status::text FROM qtkd.price_list WHERE price_list_id=@id", ("id", listId)))!;
            var store = new ContractApprovalRepository(db, new NotificationDeliveryRepository(db));
            var engine = new ContractApprovalEngine(store, new(), TimeProvider.System);
            var assignment = new ApprovalAssignmentService(new ApprovalAssignmentRepository(db));
            async Task<ReviewDocument> Read() => (await store.Read(listId, ct))!;
            async Task Act(string step, string action) => await engine.Execute(WorkflowEngineTests.Command(await Read(), step, action), ct);
            async Task Assign(Guid head, string step, Guid assignee)
            {
                var document = await Read();
                await assignment.Assign(new Actor(head, "", Guid.Empty, ""), listId, new(document.RoundId, document.Steps.Single(s => s.Key == step).Id, document.Version, assignee), ct);
            }

            var document = await Read();
            Assert.Equal(("price", "submitted", 1), (document.DocumentType, document.Status, document.RoundNo));
            Assert.Equal(["pending-accept", "waiting", "waiting"], document.Steps.Select(s => s.State));
            Assert.Equal("BG-TEST", Assert.Single(document.PriceLists!).Code);
            var inbox = await store.Inbox(new ReviewActor(salesHead, "TP_KD", "KD", "approvals.approve"), "sales", false, ct);
            Assert.Equal(listId, Assert.Single(inbox, d => d.Id == listId).Id);

            // Trả sửa rồi trình lại là việc của luồng trình giá; ở đây kiểm tra kết quả trả sửa của engine.
            await Act("sales", "accept");
            Assert.Equal("UnderReview", await PriceStatus());
            await Act("sales", "revision");
            Assert.Equal("RevisionRequested", await PriceStatus());
            Assert.Equal(("revision-requested", "revision"), ((await Read()).Status, (await Read()).RoundResult));

            // Vòng mới: đưa bảng giá về Submitted với một lượt mới, rồi duyệt hết ba bước.
            await Exec("UPDATE qtkd.price_list SET status='Submitted' WHERE price_list_id=@id", ("id", listId));
            var round2 = Guid.NewGuid();
            db.Add(new ApprovalRound { RoundId = round2, RecordType = DocumentRecordType.PriceList, PriceListId = listId, RecordVersion = version,
                RoundNo = 2, SubmittedBy = owner, RecordSnapshot = Snapshot });
            db.AddRange(
                new ApprovalStep { RoundId = round2, StepName = "Rà soát kinh doanh", StepOrder = 1, AssigneeId = salesHead, AssignedAt = DateTime.UtcNow, StepStatus = ApprovalStepStatus.Pending },
                new ApprovalStep { RoundId = round2, StepName = "Rà soát pháp lý", StepOrder = 2, StepStatus = ApprovalStepStatus.NotStarted },
                new ApprovalStep { RoundId = round2, StepName = "Phê duyệt", StepOrder = 3, StepStatus = ApprovalStepStatus.NotStarted });
            await db.SaveChangesAsync(ct);
            Assert.Equal(2, (await Read()).RoundNo);

            await Act("sales", "accept");
            await Act("sales", "approve");
            Assert.Equal(["done", "unassigned", "waiting"], (await Read()).Steps.Select(s => s.State));
            Assert.Equal("UnderReview", await PriceStatus());
            await Assign(legalHead, "legal", legalStaff);
            await Act("legal", "accept");
            await Act("legal", "approve");
            await Assign(boardHead, "board", boardMember);
            await Act("board", "accept");
            await Act("board", "approve");

            var approved = await Read();
            Assert.Equal(("approved", "completed"), (approved.Status, approved.RoundResult));
            Assert.Equal("Approved", await PriceStatus());
            Assert.NotNull(await Scalar("SELECT approved_at FROM qtkd.price_list WHERE price_list_id=@id", ("id", listId)));
            Assert.True((long)(await Scalar("SELECT count(*) FROM qtkd.notification WHERE record_id=@id AND record_type='PriceList'", ("id", listId)))! > 0);
            Assert.Equal(0L, await Scalar("SELECT count(*) FROM qtkd.notification WHERE record_id=@id AND record_type='Contract'", ("id", listId)));
        }
        finally { await efTransaction.RollbackAsync(); }
        await using var cleanup = new NpgsqlCommand("SELECT count(*) FROM qtkd.user_account WHERE username LIKE @prefix", connection);
        cleanup.Parameters.AddWithValue("prefix", prefix + "%");
        Assert.Equal(0L, await cleanup.ExecuteScalarAsync());
    }

    [ApprovalPostgresRollbackFact]
    public async Task Reviewers_of_a_contract_round_see_the_price_lists_that_travel_with_it_then_rollback()
    {
        await using var db = new QtkdDbContext(QtkdPersistence.Options(Environment.GetEnvironmentVariable("QTKD_APPROVAL_ROLLBACK_CONNECTION")!));
        await db.Database.OpenConnectionAsync();
        await using var efTransaction = await db.Database.BeginTransactionAsync();
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var transaction = (NpgsqlTransaction)efTransaction.GetDbTransaction();
        var ct = CancellationToken.None;
        var prefix = "price.visible." + Guid.NewGuid().ToString("N")[..12];
        async Task Exec(string sql, params (string Name, object? Value)[] args)
        {
            await using var cmd = ApprovalPostgresRollbackTests.Command(connection, transaction, sql, args);
            await cmd.ExecuteNonQueryAsync();
        }
        try
        {
            var people = new (string Role, string Dept)[] { ("SalesStaff", "KD"), ("BoardChair", "BGD"), ("BoardMember", "BGD") };
            var ids = people.Select(_ => Guid.NewGuid()).ToArray();
            for (var i = 0; i < people.Length; i++)
                await Exec("""
                    INSERT INTO qtkd.user_account(user_account_id,username,company_email,password_hash,full_name,department_id,role,status,failed_login_count,must_change_password,can_sign)
                    SELECT @id,@name,@email,'unused-test-hash',@name,department_id,@role::qtkd.user_role,'Active',0,false,false FROM qtkd.department WHERE code=@dept
                    """, ("id", ids[i]), ("name", prefix + "." + i), ("email", prefix + "." + i + "@example.invalid"), ("role", people[i].Role), ("dept", people[i].Dept));
            var (owner, boardHead, outsider) = (ids[0], ids[1], ids[2]);
            await Exec("UPDATE qtkd.department SET manager_id=@m WHERE code='BGD'", ("m", boardHead));
            var contractId = Guid.NewGuid();
            await Exec("""
                INSERT INTO qtkd.contract(contract_id,customer_id,title,contract_type,start_date,end_date,contract_value,payment_terms,content,status,owner_id,owning_department_id)
                SELECT @id,customer_id,@title,'Test',CURRENT_DATE,CURRENT_DATE+30,1000,'Payment','Content','Draft',@owner,(SELECT department_id FROM qtkd.department WHERE code='KD')
                FROM qtkd.customer WHERE status='Active' ORDER BY customer_id LIMIT 1
                """, ("id", contractId), ("title", prefix), ("owner", owner));
            var listId = (Guid)(await new NpgsqlCommand("""
                INSERT INTO qtkd.price_list(contract_id,effective_from,effective_to,status,created_by,owner_id)
                VALUES(@id,CURRENT_DATE,CURRENT_DATE+30,'Draft',@owner,@owner) RETURNING price_list_id
                """, connection, transaction) { Parameters = { new("id", contractId), new("owner", owner) } }.ExecuteScalarAsync())!;
            var roundId = Guid.NewGuid();
            db.Add(new ApprovalRound { RoundId = roundId, RecordType = DocumentRecordType.Contract, ContractId = contractId, RecordVersion = 1,
                RoundNo = 1, SubmittedBy = owner, RecordSnapshot = Snapshot });
            db.Add(new ApprovalStep { RoundId = roundId, StepName = "Phê duyệt", StepOrder = 1, AssigneeId = boardHead, AssignedAt = DateTime.UtcNow, StepStatus = ApprovalStepStatus.Pending });
            await db.SaveChangesAsync(ct);

            var repository = new PriceListRepository(db, TimeProvider.System);
            var board = await repository.ListAsync(new Actor(boardHead, "BoardChair", Guid.Empty, ""), ct);
            Assert.Contains(board, p => p.Id == listId);
            var other = await repository.ListAsync(new Actor(outsider, "BoardMember", Guid.Empty, ""), ct);
            Assert.DoesNotContain(other, p => p.Id == listId);
        }
        finally { await efTransaction.RollbackAsync(); }
    }

    [ApprovalPostgresRollbackFact]
    public async Task Customer_agreement_sets_the_contract_value_from_the_open_price_list_then_rollback()
    {
        await using var db = new QtkdDbContext(QtkdPersistence.Options(Environment.GetEnvironmentVariable("QTKD_APPROVAL_ROLLBACK_CONNECTION")!));
        await db.Database.OpenConnectionAsync();
        await using var efTransaction = await db.Database.BeginTransactionAsync();
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var transaction = (NpgsqlTransaction)efTransaction.GetDbTransaction();
        var ct = CancellationToken.None;
        var prefix = "price.value." + Guid.NewGuid().ToString("N")[..12];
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
            var owner = Guid.NewGuid();
            await Exec("""
                INSERT INTO qtkd.user_account(user_account_id,username,company_email,password_hash,full_name,department_id,role,status,failed_login_count,must_change_password,can_sign)
                SELECT @id,@name,@email,'unused-test-hash',@name,department_id,'SalesStaff','Active',0,false,false FROM qtkd.department WHERE code='KD'
                """, ("id", owner), ("name", prefix), ("email", prefix + "@example.invalid"));
            var contractId = Guid.NewGuid();
            await Exec("""
                INSERT INTO qtkd.contract(contract_id,customer_id,title,contract_type,start_date,end_date,contract_value,payment_terms,content,status,owner_id,owning_department_id)
                SELECT @id,customer_id,@title,'Test',CURRENT_DATE,CURRENT_DATE+30,0,'Payment','Content','Draft',@owner,(SELECT department_id FROM qtkd.department WHERE code='KD')
                FROM qtkd.customer WHERE status='Active' ORDER BY customer_id LIMIT 1
                """, ("id", contractId), ("title", prefix), ("owner", owner));
            var itemId = Guid.NewGuid();
            var serviceId = (Guid)(await Scalar("SELECT service_id FROM qtkd.service ORDER BY service_id LIMIT 1"))!;
            await Exec("""
                INSERT INTO qtkd.contract_item(contract_item_id,contract_id,service_id,area_id,area_name_snapshot,estimated_quantity)
                VALUES(@item,@id,@service,NULL,'',60)
                """, ("item", itemId), ("id", contractId), ("service", serviceId));
            var listId = (Guid)(await Scalar("""
                INSERT INTO qtkd.price_list(contract_id,effective_from,effective_to,status,created_by,owner_id)
                VALUES(@id,CURRENT_DATE,CURRENT_DATE+30,'Draft',@owner,@owner) RETURNING price_list_id
                """, ("id", contractId), ("owner", owner)))!;
            await Exec("""
                INSERT INTO qtkd.price_list_line(price_list_id,contract_item_id,contract_id,service_id,unit,unit_price,tax_rate)
                VALUES(@list,@item,@id,@service,'TEU',50000,8)
                """, ("list", listId), ("item", itemId), ("id", contractId), ("service", serviceId));
            var version = (int)(await Scalar("SELECT version FROM qtkd.price_list WHERE price_list_id=@id", ("id", listId)))!;
            var now = DateTime.UtcNow;
            db.Add(new MailOutbox { Id = Guid.NewGuid(), RecordType = DocumentRecordType.PriceList, PriceListId = listId, Purpose = PriceConfirmationService.SendPurpose,
                Channel = "ExportFile", Recipient = "khach", Body = "", ContentVersion = version, State = "Sent", NextAttemptAt = now, SentAt = now, CreatedBy = owner, CreatedAt = now });
            await db.SaveChangesAsync(ct);
            Assert.Equal(0m, await Scalar("SELECT contract_value FROM qtkd.contract WHERE contract_id=@id", ("id", contractId)));

            var repository = new PriceListRepository(db, TimeProvider.System);
            await repository.RecordResponseAsync(listId, version, new CustomerResponse
            {
                CustomerResponseId = Guid.NewGuid(), PriceListId = listId, Version = version, Result = CustomerResult.Agreed, DocumentName = "dong-y.pdf",
                DocumentPath = "k", DocumentContentType = "application/pdf", DocumentSize = 1, RecordedBy = owner, RecordedAt = now
            }, ct);

            Assert.Equal(3_240_000m, await Scalar("SELECT contract_value FROM qtkd.contract WHERE contract_id=@id", ("id", contractId)));
        }
        finally { await efTransaction.RollbackAsync(); }
    }

    [ApprovalPostgresRollbackFact]
    public async Task Submitted_price_version_is_approved_through_the_shared_engine_and_price_rules_still_apply_then_rollback()
    {
        await using var db = new QtkdDbContext(QtkdPersistence.Options(Environment.GetEnvironmentVariable("QTKD_APPROVAL_ROLLBACK_CONNECTION")!));
        await db.Database.OpenConnectionAsync();
        await using var efTransaction = await db.Database.BeginTransactionAsync();
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var transaction = (NpgsqlTransaction)efTransaction.GetDbTransaction();
        var ct = CancellationToken.None;
        var prefix = "price.e2e." + Guid.NewGuid().ToString("N")[..12];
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

            var contractId = Guid.NewGuid();
            await Exec("""
                INSERT INTO qtkd.contract(contract_id,customer_id,title,contract_type,start_date,end_date,contract_value,payment_terms,content,status,owner_id,owning_department_id)
                SELECT @id,customer_id,@title,'Test',CURRENT_DATE,CURRENT_DATE+30,1000,'Payment','Content','Draft',@owner,@dept
                FROM qtkd.customer WHERE status='Active' ORDER BY customer_id LIMIT 1
                """, ("id", contractId), ("title", prefix), ("owner", owner), ("dept", sales));
            await Exec("""
                INSERT INTO qtkd.contract_item(contract_id,service_id,area_id,area_name_snapshot)
                SELECT @id,s.service_id,a.area_id,a.area_name FROM qtkd.service s, qtkd.area a
                WHERE a.status='Active' AND a.parent_area_id IS NULL ORDER BY s.service_id,a.area_id LIMIT 1
                """, ("id", contractId));
            // The contract is already in force: only the status is set here, the rest of its life cycle is not under test.
            await Exec("SET LOCAL session_replication_role = replica");
            await Exec("UPDATE qtkd.contract SET status='Active' WHERE contract_id=@id", ("id", contractId));
            await Exec("SET LOCAL session_replication_role = origin");
            var code = (string)(await Scalar("""
                INSERT INTO qtkd.price_list(contract_id,effective_from,effective_to,status,created_by,owner_id)
                VALUES(@id,CURRENT_DATE,CURRENT_DATE+30,'Draft',@owner,@owner) RETURNING price_list_code
                """, ("id", contractId), ("owner", owner)))!;
            var listId = (Guid)(await Scalar("SELECT price_list_id FROM qtkd.price_list WHERE price_list_code=@c", ("c", code)))!;
            var version = (int)(await Scalar("SELECT version FROM qtkd.price_list WHERE price_list_id=@id", ("id", listId)))!;
            await Exec("""
                INSERT INTO qtkd.price_list_line(price_list_id,service_id,area_id,unit_price,unit,contract_item_id,contract_id,tax_rate)
                SELECT @list,service_id,area_id,85000,'container',contract_item_id,contract_id,8 FROM qtkd.contract_item WHERE contract_id=@id
                """, ("list", listId), ("id", contractId));
            var sendId = Guid.NewGuid();
            await Exec("""
                INSERT INTO qtkd.mail_outbox(mail_outbox_id,party,recipient,body,state,attempts,next_attempt_at,record_type,price_list_id,purpose,channel,content_version,subject,created_by)
                VALUES(@send,'customer','khach@example.invalid','Bảng giá','Sent',0,now(),'PriceList',@list,'PriceListDraft','Email',@v,'Bảng giá',@owner)
                """, ("send", sendId), ("list", listId), ("v", version), ("owner", owner));
            await Exec("""
                INSERT INTO qtkd.customer_response(price_list_id,mail_outbox_id,version,result,document_name,document_path,document_content_type,document_size,snapshot,recorded_by)
                VALUES(@list,@send,@v,'Agreed','dong-y.pdf','rollback/none','application/pdf',1,'{}',@owner)
                """, ("list", listId), ("send", sendId), ("v", version), ("owner", owner));

            var clock = TimeProvider.System;
            // The whole test is one transaction, so database time stands still: the submission is stamped with it.
            var databaseClock = new FixedClock(new DateTimeOffset((DateTime)(await Scalar("SELECT now() AT TIME ZONE 'utc'"))!, TimeSpan.Zero));
            var prices = new PriceApprovalService(new PriceApprovalRepository(db, clock), new PriceListRepository(db, clock),
                new SubmissionApprovalPostgresRollbackTests.RollbackContracts(new ContractRepository(db)), new AppendixEffectivity(db, clock), databaseClock, null!);
            var store = new ContractApprovalRepository(db, new NotificationDeliveryRepository(db));
            var engine = new ContractApprovalEngine(store, new(), clock, [new PriceApprovalGuard(prices)]);
            var assignment = new ApprovalAssignmentService(new ApprovalAssignmentRepository(db));
            async Task<string> PriceStatus() => (string)(await Scalar("SELECT status::text FROM qtkd.price_list WHERE price_list_id=@id", ("id", listId)))!;
            async Task<ReviewDocument> Read() => (await store.Read(listId, ct))!;
            async Task Act(string step, string action) => await engine.Execute(WorkflowEngineTests.Command(await Read(), step, action), ct);
            async Task Assign(Guid head, string step, Guid assignee)
            {
                var document = await Read();
                await assignment.Assign(new Actor(head, "", Guid.Empty, ""), listId, new(document.RoundId, document.Steps.Single(s => s.Key == step).Id, document.Version, assignee), ct);
            }

            await prices.Submit(new Actor(owner, "SalesStaff", sales, prefix), code, new PriceSubmitRequest(version), Guid.NewGuid().ToString(), ct);
            var submitted = await Read();
            Assert.Equal(("price", "submitted", 1), (submitted.DocumentType, submitted.Status, submitted.RoundNo));
            Assert.Equal(["pending-accept", "waiting", "waiting"], submitted.Steps.Select(s => s.State));
            Assert.Equal(salesHead, submitted.Steps[0].AssigneeId);
            var pinned = Assert.Single(submitted.PriceLists!);
            Assert.Equal(code, pinned.Code);
            Assert.Equal(85000m, Assert.Single(pinned.Lines).UnitPrice);
            Assert.Equal("Submitted", await PriceStatus());

            await Act("sales", "accept");
            await Act("sales", "approve");
            await Assign(legalHead, "legal", legalStaff);
            // The assigned reviewers open the price list from the shared inbox, so they must be able to read it.
            var legalActor = new Actor(legalStaff, "LegalStaff", Guid.Empty, prefix);
            Assert.NotNull(await new PriceListRepository(db, clock).GetAsync(legalActor, code, ct));
            Assert.NotNull(await new PriceApprovalRepository(db, clock).ReadAsync(legalActor, code, ct));
            var legalDashboard = new LegalDashboardRepository(db);
            Assert.Contains(await legalDashboard.AssignedAsync(legalStaff, ct), r => r.DocumentType == "PriceList" && r.Code == code);
            Assert.DoesNotContain(await legalDashboard.WaitingAsync(legalStaff, false, ct), r => r.Code == code);
            await Act("legal", "accept");

            // The contract now ends before the list does: the price rules reject the approval and nothing changes.
            await Exec("SET LOCAL session_replication_role = replica");
            await Exec("UPDATE qtkd.contract SET end_date = CURRENT_DATE + 5 WHERE contract_id=@id", ("id", contractId));
            await Exec("SET LOCAL session_replication_role = origin");
            var blocked = await Assert.ThrowsAsync<ReviewFailure>(() => Act("legal", "approve"));
            Assert.Equal("PRICE_DATES_INVALID", blocked.Code);
            Assert.Equal("reviewing", (await Read()).Steps[1].State);
            await Exec("SET LOCAL session_replication_role = replica");
            await Exec("UPDATE qtkd.contract SET end_date = CURRENT_DATE + 30 WHERE contract_id=@id", ("id", contractId));
            await Exec("SET LOCAL session_replication_role = origin");

            await Act("legal", "approve");
            await Assign(boardHead, "board", boardMember);
            await Act("board", "accept");
            await Act("board", "approve");
            Assert.Equal(("approved", "completed"), ((await Read()).Status, (await Read()).RoundResult));
            Assert.Equal("Approved", await PriceStatus());
            Assert.NotNull(await Scalar("SELECT approved_at FROM qtkd.price_list WHERE price_list_id=@id", ("id", listId)));
        }
        finally { await efTransaction.RollbackAsync(); }
        await using var cleanup = new NpgsqlCommand("SELECT count(*) FROM qtkd.user_account WHERE username LIKE @prefix", connection);
        cleanup.Parameters.AddWithValue("prefix", prefix + "%");
        Assert.Equal(0L, await cleanup.ExecuteScalarAsync());
    }

    private sealed class FixedClock(DateTimeOffset at) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => at;
    }
}
