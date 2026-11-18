using Microsoft.EntityFrameworkCore;

namespace QTKD.Infrastructure.Persistence.Migrations;

// Frozen model additions for 20261115000200. Kept independent of the live configurations.
internal static class AppendixSigningSnapshot
{
    public static void Add(ModelBuilder model)
    {
        model.Entity("QTKD.Domain.Contracts.AppendixDetails", b =>
        {
            b.Property<Guid>("ContractId").HasColumnType("uuid").HasColumnName("contract_id");
            b.Property<Guid>("CreatedBy").HasColumnType("uuid").HasColumnName("created_by");
            b.Property<string>("AdjustmentTypes").IsRequired().HasColumnType("jsonb").HasColumnName("adjustment_types");
            b.Property<DateOnly>("EffectiveFrom").HasColumnType("date").HasColumnName("effective_from");
            b.Property<DateOnly?>("ApplicableUntil").HasColumnType("date").HasColumnName("applicable_until");
            b.Property<DateOnly?>("OriginalEndDate").HasColumnType("date").HasColumnName("original_end_date");
            b.Property<DateOnly?>("NewContractEndDate").HasColumnType("date").HasColumnName("new_contract_end_date");
            b.Property<string>("ServiceChanges").IsRequired().HasColumnType("jsonb").HasColumnName("service_changes");
            b.Property<string>("TermsBefore").HasColumnType("text").HasColumnName("terms_before");
            b.Property<string>("TermsAfter").HasColumnType("text").HasColumnName("terms_after");
            b.Property<string>("OtherName").HasColumnType("text").HasColumnName("other_name");
            b.Property<string>("OtherBefore").HasColumnType("text").HasColumnName("other_before");
            b.Property<string>("OtherAfter").HasColumnType("text").HasColumnName("other_after");
            b.Property<string>("Reason").IsRequired().HasColumnType("text").HasColumnName("reason");
            b.HasKey("ContractId"); b.ToTable("contract_appendix_detail", "qtkd");
            b.HasOne("QTKD.Infrastructure.Persistence.Schema.Contract", null).WithOne()
                .HasForeignKey("QTKD.Domain.Contracts.AppendixDetails", "ContractId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("QTKD.Infrastructure.Persistence.Schema.UserAccount", null).WithMany()
                .HasForeignKey("CreatedBy").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
        model.Entity("QTKD.Domain.Signatures.SigningEvidence", b =>
        {
            b.Property<Guid>("SigningSessionId").HasColumnType("uuid").HasColumnName("signing_session_id");
            b.Property<int>("DocumentVersion").HasColumnType("integer").HasColumnName("document_version");
            b.Property<string>("RequestFingerprint").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)").HasColumnName("request_fingerprint");
            b.Property<string>("Snapshot").IsRequired().HasColumnType("jsonb").HasColumnName("snapshot");
            b.Property<string>("CustomerTokenHash").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)").HasColumnName("customer_token_hash");
            b.Property<string>("CompanyTokenHash").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)").HasColumnName("company_token_hash");
            b.Property<string>("CompanySignerName").IsRequired().HasMaxLength(200).HasColumnType("character varying(200)").HasColumnName("company_signer_name");
            b.Property<string>("CompanySignerEmail").IsRequired().HasMaxLength(254).HasColumnType("character varying(254)").HasColumnName("company_signer_email");
            b.Property<string>("CustomerCanvas").HasColumnType("text").HasColumnName("customer_canvas");
            b.Property<string>("CompanyCanvas").HasColumnType("text").HasColumnName("company_canvas");
            b.Property<DateTime>("ExpiresAt").HasColumnType("timestamp with time zone").HasColumnName("expires_at");
            b.Property<DateTime>("CreatedAt").HasColumnType("timestamp with time zone").HasColumnName("created_at");
            b.HasKey("SigningSessionId");
            b.HasIndex("CustomerTokenHash").IsUnique(); b.HasIndex("CompanyTokenHash").IsUnique();
            b.ToTable("signing_evidence", "qtkd");
            b.HasOne("QTKD.Infrastructure.Persistence.Schema.SigningSession", null).WithOne()
                .HasForeignKey("QTKD.Domain.Signatures.SigningEvidence", "SigningSessionId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
        model.Entity("QTKD.Domain.Signatures.SigningMail", b =>
        {
            b.Property<Guid>("Id").ValueGeneratedOnAdd().HasColumnType("uuid").HasColumnName("id");
            b.Property<Guid>("SigningSessionId").HasColumnType("uuid").HasColumnName("signing_session_id");
            b.Property<string>("Party").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)").HasColumnName("party");
            b.Property<string>("Recipient").IsRequired().HasMaxLength(254).HasColumnType("character varying(254)").HasColumnName("recipient");
            b.Property<string>("Body").IsRequired().HasColumnType("text").HasColumnName("body");
            b.Property<string>("State").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)").HasColumnName("state");
            b.Property<int>("Attempts").HasColumnType("integer").HasColumnName("attempts");
            b.Property<DateTime>("NextAttemptAt").HasColumnType("timestamp with time zone").HasColumnName("next_attempt_at");
            b.Property<DateTime?>("SentAt").HasColumnType("timestamp with time zone").HasColumnName("sent_at");
            b.HasKey("Id"); b.HasIndex("SigningSessionId", "Party").IsUnique(); b.HasIndex("State", "NextAttemptAt");
            b.ToTable("signing_mail", "qtkd");
            b.HasOne("QTKD.Infrastructure.Persistence.Schema.SigningSession", null).WithMany()
                .HasForeignKey("SigningSessionId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }
}
