using Microsoft.EntityFrameworkCore;
using Npgsql;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using QTKD.Infrastructure.Repositories.Contracts;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class LocalLifecyclePostgresFactAttribute : FactAttribute
{
    public LocalLifecyclePostgresFactAttribute()
    {
        var raw = Environment.GetEnvironmentVariable("QTKD_LIFECYCLE_PG_CONNECTION");
        if (string.IsNullOrWhiteSpace(raw) || new NpgsqlConnectionStringBuilder(raw).Host != "127.0.0.1")
            Skip = "Opt-in: needs a disposable local PostgreSQL (127.0.0.1) with all migrations applied; rows are committed.";
    }
}

// Runs the lifecycle worker against the real triggers and constraints, which SQLite does not have.
public sealed class ContractLifecyclePostgresTests
{
    private static readonly string Connection = Environment.GetEnvironmentVariable("QTKD_LIFECYCLE_PG_CONNECTION") ?? "";

    [LocalLifecyclePostgresFact]
    public Task Cancellation_agreement_ends_the_contract_and_its_draft_price_list() => Ends("cancellation", ContractStatus.Cancelled);

    [LocalLifecyclePostgresFact]
    public Task Termination_record_ends_the_contract_and_its_draft_price_list() => Ends("termination", ContractStatus.Terminated);

    private static async Task Ends(string kind, ContractStatus expected)
    {
        var today = ContractCalendar.Today(TimeProvider.System);
        var (owner, customer, parent, document, exit, price) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var tag = Guid.NewGuid().ToString("N")[..10];
        await using (var seed = new NpgsqlConnection(Connection))
        {
            await seed.OpenAsync();
            await using var command = seed.CreateCommand();
            // Fixture rows only: skip foreign keys and triggers while seeding, then the worker runs with them on.
            command.CommandText = $"""
                SET session_replication_role = replica;
                INSERT INTO qtkd.user_account(user_account_id,username,company_email,password_hash,full_name,department_id,role)
                  VALUES(@owner,'lc.{tag}','lc.{tag}@example.invalid','x','Owner',gen_random_uuid(),'SalesStaff');
                INSERT INTO qtkd.customer(customer_id,customer_name,tax_code,address,legal_representative,account_manager_id)
                  VALUES(@customer,'Customer','{Random.Shared.NextInt64(1_000_000_000, 9_999_999_999)}','Address','Rep',@owner);
                INSERT INTO qtkd.contract(contract_id,contract_code,customer_id,title,contract_type,start_date,end_date,contract_value,payment_terms,content,status,owner_id,document_type,parent_contract_id)
                  VALUES(@parent,'LC-{tag}',@customer,'Parent','Test',@start,@end,1000,'Terms','Content','Active',@owner,'Contract',NULL),
                        (@document,'LCD-{tag}',@customer,'End','Test',@today,@end,0,'Terms','Content','Signed',@owner,@type::qtkd.contract_document_type,@parent);
                INSERT INTO qtkd.contract_exit(case_id,code,contract_id,owner_id,kind,title,requesting_party,requested_on,effective_on,reason,status,version,document_id)
                  VALUES(@exit,'LCX-{tag}',@parent,@owner,@kind,'Exit','customer',@today,@today,'Reason','ready',1,@document);
                INSERT INTO qtkd.price_list(price_list_id,price_list_code,contract_id,effective_from,effective_to,created_by,owner_id,status)
                  VALUES(@price,'LCP-{tag}',@parent,@today,@end,@owner,@owner,'Draft');
                INSERT INTO qtkd.signing_session(signing_session_id,record_type,provider_session_id,contract_id,status,company_signer_id,customer_signer_name,customer_signer_email,sent_by,company_signed_at,customer_signed_at,signed_file_id,result_at)
                  VALUES(gen_random_uuid(),'Contract','lc-{tag}',@document,'Succeeded',@owner,'Customer','c@example.invalid',@owner,now(),now(),gen_random_uuid(),now());
                SET session_replication_role = origin;
                """;
            command.Parameters.AddWithValue("owner", owner);
            command.Parameters.AddWithValue("customer", customer);
            command.Parameters.AddWithValue("parent", parent);
            command.Parameters.AddWithValue("document", document);
            command.Parameters.AddWithValue("exit", exit);
            command.Parameters.AddWithValue("price", price);
            command.Parameters.AddWithValue("kind", kind);
            command.Parameters.AddWithValue("type", kind == "cancellation" ? "CancellationAgreement" : "TerminationRecord");
            command.Parameters.AddWithValue("today", today);
            command.Parameters.AddWithValue("start", today.AddDays(-30));
            command.Parameters.AddWithValue("end", today.AddDays(60));
            await command.ExecuteNonQueryAsync();
        }

        await using var db = new QtkdDbContext(QtkdPersistence.Options(Connection));
        var effectivity = new AppendixEffectivity(db, TimeProvider.System);
        await new ContractLifecycle(db, effectivity, new ContractRenewalRepository(db, effectivity, TimeProvider.System), TimeProvider.System)
            .Run(default);

        Assert.Equal(expected, (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == parent)).Status);
        var list = await db.Set<PriceList>().AsNoTracking().SingleAsync(p => p.PriceListId == price);
        Assert.Equal(PriceListStatus.Cancelled, list.Status);
        Assert.NotNull(list.CancelledBy);
    }
}
