using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Npgsql;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Persistence.Migrations;
using QTKD.Infrastructure.Persistence.Seed;
using QTKD.Infrastructure.Persistence.Tooling;
using Xunit;

namespace QTKD.IntegrationTests;

// Offline checks of the EF-owned schema tooling (ported from DB/tests/*.test.ts when Prisma was removed).
// No connection is opened. PostgreSQL execution is covered by DB/tests/dbtool-pglite.mjs and ef-schema-parity.mjs.
public sealed class DatabaseToolingTests
{
    [Fact]
    public void Migration_snapshot_and_area_enum_query_share_one_postgres_enum_mapping()
    {
        using var db = new QtkdDbContext(QtkdPersistence.Options("Host=offline.invalid"));
        Assert.False(db.Database.HasPendingModelChanges());
        var query = db.Areas.Where(area => area.Status == QTKD.Domain.Enums.ActiveStatus.Active).ToQueryString();
        Assert.Contains("'Active'", query);
        Assert.Contains("active_status", query);
    }

    private static readonly IModel Model = DesignModel();
    private static readonly string Repo = FindRepo();

    private static IModel DesignModel()
    {
        using var db = new QtkdDbContext(QtkdPersistence.Options("Host=offline.invalid"));
        return db.GetService<IDesignTimeModel>().Model;
    }

    private static string FindRepo()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "DB", "data-dictionary"))) return dir.FullName;
        throw new InvalidOperationException("Repository root not found.");
    }

    private static DemoSeedData Fixture() => DemoSeedData.Load();
    private static string Id(DemoSeedData data, string name) => data.Id(name).ToString();
    private static void Rejects(DemoSeedData data, string pattern) =>
        Assert.Matches(pattern, Assert.Throws<InvalidOperationException>(() => DemoSeedValidator.Validate(data, Model)).Message);

    [Fact]
    public void Valid_complete_fixture_passes_without_any_connection()
    {
        var counts = DemoSeedValidator.Validate(Fixture(), Model);
        Assert.Equal(28, counts.Count);
        Assert.Equal(13, counts["user_account"]);
        Assert.Equal(6, counts["department"]);
    }

    [Fact]
    public void Missing_foreign_key_and_duplicate_account_are_rejected()
    {
        var data = Fixture();
        data.Rows("customer")[0]["account_manager_id"] = Guid.NewGuid().ToString();
        Rejects(data, "Broken FK");
        var duplicate = Fixture();
        duplicate.Rows("user_account")[1]["username"] = duplicate.Rows("user_account")[0]["username"]!.GetValue<string>();
        Rejects(duplicate, "Duplicate key");
    }

    [Fact]
    public void Invalid_tax_code_and_empty_customer_contact_are_rejected()
    {
        var data = Fixture();
        data.Rows("customer")[0]["tax_code"] = "123";
        Rejects(data, "tax code");
        var contact = Fixture();
        contact.Rows("customer")[0]["phone"] = "";
        contact.Rows("customer")[0]["email"] = "";
        Rejects(contact, "customer contact");
    }

    [Fact]
    public void Area_cycles_excess_depth_and_stale_hierarchy_path_are_rejected()
    {
        var cycle = Fixture();
        cycle.Rows("area")[1]["parent_area_id"] = Id(cycle, "block");
        Rejects(cycle, "cycle");
        var deep = Fixture();
        var child = deep.Rows("area").Single(a => a["area_id"]!.GetValue<string>() == Id(deep, "suspendedBlock"));
        child["parent_area_id"] = Id(deep, "block");
        child["level"] = 4;
        Rejects(deep, "depth");
        var path = Fixture();
        path.Rows("area")[1]["hierarchy_path"] = "/wrong";
        Rejects(path, "hierarchy path");
    }

    [Fact]
    public void Line_arithmetic_totals_and_source_contract_must_match()
    {
        var line = Fixture();
        line.Rows("payment_statement_line")[0]["amount"] = "1.00";
        Rejects(line, "line amount");
        var total = Fixture();
        total.Rows("payment_statement")[0]["total_amount"] = "1.00";
        Rejects(total, "payment total");
        var volume = Fixture();
        volume.Rows("volume_period")[0]["contract_id"] = Id(volume, "draftContract");
        Rejects(volume, "volume contract");
    }

    [Fact]
    public void Duplicate_running_round_and_wrong_decision_actor_are_rejected()
    {
        var data = Fixture();
        var current = data.Rows("approval_round").First(r => (r["result"]?.GetValue<string>() ?? "Running") == "Running");
        var round = current.DeepClone().AsObject();
        round["approval_round_id"] = "00000000-0000-4000-8000-000000009999";
        round["round_no"] = 2;
        data.Rows("approval_round").Add(round);
        var step = data.Rows("approval_step").First(s => s["approval_round_id"]!.GetValue<string>() == current["approval_round_id"]!.GetValue<string>())
            .DeepClone().AsObject();
        step["approval_round_id"] = "00000000-0000-4000-8000-000000009999";
        step["approval_step_id"] = "00000000-0000-4000-8000-000000009998";
        data.Rows("approval_step").Add(step);
        Rejects(data, "Duplicate running");
        var actor = Fixture();
        actor.Rows("approval_step").First(s => s["decided_by"] is not null)["decided_by"] = Id(actor, "admin");
        Rejects(actor, "not assignee");
    }

    [Fact]
    public void Unrevoked_sessions_unused_otp_unauthorized_signer_and_role_department_mismatch_are_rejected()
    {
        var session = Fixture();
        session.Rows("login_session")[0]["is_revoked"] = false;
        Rejects(session, "live sessions");
        var otp = Fixture();
        otp.Rows("password_otp")[0]["is_used"] = false;
        Rejects(otp, "usable OTP");
        var signer = Fixture();
        signer.Rows("user_account").Single(u => u["user_account_id"]!.GetValue<string>() == Id(signer, "boardMember"))["can_sign"] = false;
        Rejects(signer, "signing authority");
        var department = Fixture();
        department.Rows("user_account")[0]["department_id"] = Id(department, "accounting");
        Rejects(department, "role/department");
    }

    [Fact]
    public void Password_placeholder_is_replaced_without_changing_the_embedded_fixture()
    {
        var seeded = Fixture().WithPasswordHash("$2a$12$hash");
        Assert.All(seeded.Rows("user_account"), u => Assert.Equal("$2a$12$hash", u["password_hash"]!.GetValue<string>()));
        Assert.All(Fixture().Rows("user_account"), u => Assert.Equal("__SEED_PASSWORD_HASH__", u["password_hash"]!.GetValue<string>()));
    }

    [Fact]
    public void Identity_catalog_includes_accounting_manager_without_assign_grant_for_accountant()
    {
        var data = Fixture();
        Assert.Equal(Enum.GetNames<QTKD.Domain.Identity.UserRole>().Order(),
            data.Rows("role_definition").Select(r => r["role"]!.GetValue<string>()).Order());
        var grants = data.Rows("role_permission");
        var permissions = data.Rows("permission").Select(p => p["permission_code"]!.GetValue<string>()).ToHashSet();
        Assert.All(grants, g => Assert.Contains(g["permission_code"]!.GetValue<string>(), permissions));
        string[] Codes(string role) => grants.Where(g => g["role"]!.GetValue<string>() == role)
            .Select(g => g["permission_code"]!.GetValue<string>()).Order().ToArray();
        var accountant = Codes("Accountant");
        Assert.Equal(10, accountant.Length);
        Assert.DoesNotContain("prices.view", accountant);
        Assert.DoesNotContain("approvals.assign", accountant);
        Assert.DoesNotContain("payments.cancel-approve", accountant);
        Assert.DoesNotContain("payments.approve-revision", accountant);
        Assert.Equal(accountant.Append("prices.view").Append("approvals.assign").Order(), Codes("AccountingManager"));
        foreach (var code in new[] { "users.manage", "roles.manage", "departments.manage" })
            Assert.Contains(grants, g => g["role"]!.GetValue<string>() == "SystemAdmin" && g["permission_code"]!.GetValue<string>() == code);
    }

    [Fact]
    public void Accounting_department_manager_must_have_manager_role()
    {
        var data = Fixture();
        var reviewer = data.Rows("user_account").Single(u => u["username"]!.GetValue<string>() == "demo.accountant.reviewer");
        reviewer["role"] = "Accountant";
        Rejects(data, "KTOAN manager must have AccountingManager role");
    }

    [Fact]
    public void Statement_role_is_a_snapshot_independent_of_the_current_account()
    {
        var data = Fixture();
        var row = data.Rows("payment_statement").Single();
        row["created_by_role"] = "AccountingManager";
        DemoSeedValidator.Validate(data, Model);
        row["created_by_role"] = "SalesStaff";
        Rejects(data, "Invalid payment creator role");
    }

    [Fact]
    public void Missing_second_accountant_or_invalid_accounting_grants_are_rejected()
    {
        var data = Fixture();
        data.Rows("user_account").RemoveAll(u => u["username"]!.GetValue<string>() == "demo.accountant.second");
        Rejects(data, "at least two active Accountants");
        foreach (var role in new[] { "Accountant", "AccountingManager" })
        {
            var broken = Fixture();
            broken.Rows("role_permission").RemoveAll(g => g["role"]!.GetValue<string>() == role &&
                g["permission_code"]!.GetValue<string>() == "payments.create");
            Rejects(broken, $"Invalid {role} permissions");
        }
    }

    [Fact]
    public void Accounting_enum_commits_before_permissions_and_creator_role_backfill()
    {
        using var db = new QtkdDbContext(QtkdPersistence.Options("Host=offline.invalid"));
        var assembly = db.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsAssembly>();
        Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation Operation(string id) =>
            Assert.IsType<Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation>(Assert.Single(
                assembly.CreateMigration(assembly.Migrations[id], db.Database.ProviderName!).UpOperations));
        var role = Operation("20261212000300_AccountingManagerRole");
        var grants = Operation("20261212000400_AccountingManagerPermissions");
        var creator = Operation("20261212000500_PaymentStatementCreatorRole");
        Assert.True(role.SuppressTransaction);
        Assert.Contains("ADD VALUE IF NOT EXISTS 'AccountingManager'", role.Sql);
        Assert.False(grants.SuppressTransaction);
        Assert.False(creator.SuppressTransaction);
        Assert.Contains("DEFAULT 'Accountant'", creator.Sql);
        // Full grant parity is checked against the migrated database by dbtool-pglite.mjs.
        var expected = Fixture().Rows("role_permission").Where(g => g["role"]!.GetValue<string>() == "AccountingManager")
            .Select(g => g["permission_code"]!.GetValue<string>()).Order();
        var values = Regex.Match(grants.Sql, @"unnest\(ARRAY\[([^\]]*)\]").Groups[1].Value;
        Assert.Equal(expected, Regex.Matches(values, "'([^']+)'").Select(m => m.Groups[1].Value).Order());
    }

    [Fact]
    public void Dictionary_tables_and_231_columns_are_mapped_with_documented_additions()
    {
        var source = JsonNode.Parse(File.ReadAllText(Path.Combine(Repo, "DB", "data-dictionary", "source-columns.json")))!;
        var tables = source["tables"]!.AsObject().ToDictionary(t => t.Key, t => t.Value!.AsArray().Select(c => c!.GetValue<string>()).ToList());
        var entities = Model.GetEntityTypes().ToDictionary(e => e.GetTableName()!);
        Assert.Equal(231, tables.Values.Sum(c => c.Count));
        Assert.Equal(["area_import", "area_output_source", "billing_line_mark", "contract_appendix_detail", "contract_cancellation_request", "contract_delivery",
            "contract_exit", "contract_exit_file", "contract_exit_task", "contract_non_renewal", "customer_contact", "customer_response", "document_draft", "idempotency_request", "mail_outbox", "output_reconciliation_hold",
            "output_unlock", "output_unlock_evidence", "output_unlock_line", "permission", "renewal_proposal", "role_definition", "role_permission", "signing_evidence",
            "volume_line_version", "volume_period_version"],
            entities.Keys.Where(t => !tables.ContainsKey(t)).Order().ToArray());
        var additions = new Dictionary<string, string[]>
        {
            ["department"] = ["code"],
            ["user_account"] = ["password_changed_at"],
            ["login_session"] = ["last_activity_at", "logout_token_hash", "remember", "revocation_reason"],
            ["attachment"] = ["change_request_id", "content_type", "file_size", "renewal_proposal_id", "volume_line_id"],
            ["change_request"] = ["description", "line_ids", "request_source", "statement_status", "withdrawn_at", "withdrawn_reason"],
            ["volume_line"] = ["area_code_snapshot", "area_name_snapshot", "area_source_id", "area_source_revision", "confirmation_status", "confirmed_at", "confirmed_by",
                "performed_at", "public_code", "record_code", "recorded_at", "recorded_by", "source_key", "source_kind", "unit", "version"],
            ["volume_period"] = ["active_unlock_id", "return_reason", "revision", "submitted_at", "submitted_by", "submitted_revision"],
            ["payment_statement"] = ["created_by_role", "issued_by", "issued_file_id", "issued_file_sha256", "payment_statement_code", "submission_note", "version", "volume_period_version_id", "volume_revision"],
            ["customer"] = ["created_at", "created_by", "customer_code", "flow_revision", "profile_updated_at", "service_groups", "status_basis",
                "status_confirmed_by", "status_decided_at", "status_decision_id", "status_decision_type", "status_follow_up_plan",
                "status_reason", "status_review_metadata", "updated_at"],
            ["notification"] = ["source_event_key"],
            ["service"] = ["requires_area", "service_code"],
            ["contract"] = ["cancellation_reason", "cancelled_at", "cancelled_by", "contract_code", "customer_snapshot",
                "owning_department_id", "source_mode", "template_code", "updated_at"],
            ["price_list"] = ["adjustment_reason", "appendix_contract_id", "applied_at", "applied_from", "applied_to", "approved_at",
                "cancellation_reason", "cancelled_at", "cancelled_by", "created_at", "owner_id", "parent_price_list_id", "price_list_code", "recipient_contact_id",
                "updated_at", "version_no"],
            ["price_list_line"] = ["applied_from", "applied_to", "contract_id", "contract_item_id", "is_open", "tax_rate"],
            ["contract_item"] = ["estimated_quantity"],
            ["approval_round"] = ["end_reason", "price_list_id"],
            ["approval_step"] = ["assigned_by"],
            ["reconciliation"] = ["customer_contact_name", "customer_email", "customer_result_at", "customer_result_by", "discrepancy_line_ids", "price_checked_by",
                "price_mismatch_at", "reconcile_note", "volume_requested_at", "volume_requested_by", "volume_revision", "volume_status"],
        };
        foreach (var (table, columns) in tables)
        {
            var actual = entities[table].GetProperties().Select(p => p.GetColumnName()).ToList();
            Assert.All(columns, c => Assert.Contains(c, actual));
            Assert.Equal(additions.GetValueOrDefault(table, []), actual.Except(columns).Order().ToArray());
        }
        // Dictionary FKs; user_account.role → role_definition and the two raw-SQL contract FKs came later.
         var later = new HashSet<string> { "user_account.role", "contract.owning_department_id", "contract.cancelled_by", "customer.created_by", "customer.status_confirmed_by",
            "price_list.owner_id", "price_list.recipient_contact_id", "price_list.parent_price_list_id", "price_list.appendix_contract_id", "price_list.cancelled_by",
            "price_list_line.contract_item_id", "price_list_line.contract_id", "approval_round.price_list_id", "approval_step.assigned_by",
            "attachment.volume_line_id", "attachment.renewal_proposal_id", "attachment.change_request_id", "volume_line.area_source_id", "volume_line.confirmed_by", "volume_line.recorded_by",
            "volume_period.submitted_by", "volume_period.active_unlock_id", "payment_statement.volume_period_version_id", "payment_statement.issued_by", "payment_statement.issued_file_id",
            "reconciliation.volume_requested_by", "reconciliation.price_checked_by", "reconciliation.customer_result_by" };
        var fks = source["foreignKeys"]!.AsArray().Select(f => $"{f!["table"]}.{f["column"]}->{f["target"]}").Order().ToArray();
        var actualFks = entities.Where(e => tables.ContainsKey(e.Key)).SelectMany(e => e.Value.GetForeignKeys()
                .Select(fk => (Column: $"{e.Key}.{fk.Properties[0].GetColumnName()}", Target: fk.PrincipalEntityType.GetTableName())))
            .Where(fk => !later.Contains(fk.Column)).Select(fk => $"{fk.Column}->{fk.Target}").Order().ToArray();
        Assert.Equal(fks, actualFks);
    }

    [Fact]
    public void Snapshot_matches_the_current_model_before_any_migration_is_applied()
    {
        using var db = new QtkdDbContext(QtkdPersistence.Options("Host=offline.invalid"));
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public void Signing_enum_commits_before_legacy_session_backfill_uses_the_new_value()
    {
        using var db = new QtkdDbContext(QtkdPersistence.Options("Host=offline.invalid"));
        var assembly = db.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsAssembly>();
        const string enumId = "20261127001750_ContractSigningStatus";
        const string backfillId = "20261127001850_BackfillContractSigningStatus";
        var enumMigration = assembly.CreateMigration(assembly.Migrations[enumId], db.Database.ProviderName!);
        var backfillMigration = assembly.CreateMigration(assembly.Migrations[backfillId], db.Database.ProviderName!);
        var enumSql = Assert.IsType<Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation>(Assert.Single(enumMigration.UpOperations));
        var backfillSql = Assert.IsType<Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation>(Assert.Single(backfillMigration.UpOperations));
        Assert.True(enumSql.SuppressTransaction);
        Assert.False(backfillSql.SuppressTransaction);
        Assert.Contains("ADD VALUE IF NOT EXISTS 'Signing'", enumSql.Sql);
        Assert.Contains("SET status='Signing'", backfillSql.Sql);
        Assert.True(StringComparer.Ordinal.Compare(enumId, backfillId) < 0);
    }

    [Fact]
    public void Migration_sql_resources_are_complete_ordered_and_without_their_own_transactions()
    {
        var names = MigrationSql.Names();
        foreach (var name in names)
            Assert.DoesNotMatch(@"(?m)^\s*(BEGIN|COMMIT);\s*$", MigrationSql.Read(name));
        using var db = new QtkdDbContext(QtkdPersistence.Options("Host=offline.invalid"));
        var ids = db.Database.GetMigrations().ToList();
        Assert.Equal(ids.Order(StringComparer.Ordinal), ids);
        Assert.All(ids.Take(9), id => Assert.Contains("_Baseline", id));
        var assembly = db.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsAssembly>();
        var metadataNames = new[] { "_CustomerEfRepositoryAlignment", "_CustomerAreaEnumAlignment" };
        foreach (var name in metadataNames)
        {
            var metadataId = Assert.Single(ids, id => id.EndsWith(name, StringComparison.Ordinal));
            var metadata = assembly.CreateMigration(assembly.Migrations[metadataId], db.Database.ProviderName!);
            Assert.Empty(metadata.UpOperations); Assert.Empty(metadata.DownOperations);
        }
        var migrationSql = ids.Select(id => assembly.CreateMigration(assembly.Migrations[id], db.Database.ProviderName!))
            .SelectMany(migration => migration.UpOperations)
            .OfType<Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation>()
            .Select(operation => operation.Sql)
            .Order(StringComparer.Ordinal);
        Assert.Equal(names.Select(MigrationSql.Read).Order(StringComparer.Ordinal), migrationSql);
    }

    [Fact]
    public void Connection_guard_permits_supabase_direct_and_session_urls_only_without_revealing_secrets()
    {
        const string secret = "private-example-password";
        var direct = $"postgresql://postgres:{secret}@db.abcdefghijkl.supabase.co:5432/postgres?schema=qtkd&sslmode=require";
        var session = $"postgresql://postgres.abcdefghijkl:{secret}@aws-0-ap-southeast-1.pooler.supabase.com:5432/postgres?schema=qtkd&sslmode=verify-full&sslrootcert=./ca.crt";
        var d = DatabaseUrl.Require(direct);
        Assert.Equal(("db.abcdefghijkl.supabase.co", 5432, "postgres", secret, "qtkd", SslMode.Require), (d.Host, d.Port, d.Username, d.Password, d.SearchPath, d.SslMode));
        var s = DatabaseUrl.Require(session, baseDirectory: Path.GetTempPath());
        Assert.Equal(("postgres.abcdefghijkl", SslMode.VerifyFull, Path.Combine(Path.GetTempPath(), "ca.crt")), (s.Username, s.SslMode, s.RootCertificate));
        foreach (var value in new[] { "", "not-a-url", direct.Replace("db.abcdefghijkl.supabase.co", "localhost"), session.Replace(":5432", ":6543"),
                     direct.Replace("schema=qtkd", "schema=public"), direct.Replace("&sslmode=require", "") })
        {
            var error = Assert.Throws<InvalidOperationException>(() => DatabaseUrl.Require(value));
            Assert.DoesNotContain(secret, error.Message);
        }
        var local = DatabaseUrl.Require("postgresql://postgres@127.0.0.1:55432/postgres?schema=qtkd&sslmode=disable", allowDisposableLocal: true);
        Assert.Equal((55432, SslMode.Disable, false), (local.Port, local.SslMode, local.Pooling));
    }

    [Fact]
    public void Connection_failures_are_explained_without_raw_messages()
    {
        const string secret = "host-and-password-secret";
        Assert.StartsWith("FAIL [TLS]", ConnectionDiagnostics.Describe(new NpgsqlException(secret, new System.Security.Authentication.AuthenticationException(secret))));
        Assert.StartsWith("FAIL [ENOTFOUND]", ConnectionDiagnostics.Describe(
            new AggregateException(new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.HostNotFound))));
        Assert.StartsWith("FAIL [ETIMEDOUT]", ConnectionDiagnostics.Describe(new NpgsqlException(secret, new TimeoutException(secret))));
        var unknown = ConnectionDiagnostics.Describe(new InvalidOperationException(secret, new Exception(secret)));
        Assert.StartsWith("FAIL [UNKNOWN]", unknown);
        Assert.DoesNotContain(secret, unknown);
    }
}
