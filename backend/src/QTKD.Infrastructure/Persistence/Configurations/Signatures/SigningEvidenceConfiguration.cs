using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Domain.Signatures;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Infrastructure.Persistence.Configurations.Signatures;

public sealed class SigningEvidenceConfiguration : IEntityTypeConfiguration<SigningEvidence>
{
    public void Configure(EntityTypeBuilder<SigningEvidence> b)
    {
        b.ToTable("signing_evidence");
        b.HasKey(e => e.SigningSessionId).HasName("signing_evidence_pkey");
        b.Property(e => e.SigningSessionId).HasColumnName("signing_session_id");
        b.Property(e => e.DocumentVersion).HasColumnName("document_version");
        b.Property(e => e.RequestFingerprint).HasColumnName("request_fingerprint").HasMaxLength(64);
        b.Property(e => e.Snapshot).HasColumnName("snapshot").HasColumnType("jsonb");
        b.Property(e => e.CustomerTokenHash).HasColumnName("customer_token_hash").HasMaxLength(64);
        b.Property(e => e.CompanyTokenHash).HasColumnName("company_token_hash").HasMaxLength(64);
        b.Property(e => e.CompanySignerName).HasColumnName("company_signer_name").HasMaxLength(200);
        b.Property(e => e.CompanySignerEmail).HasColumnName("company_signer_email").HasMaxLength(254);
        b.Property(e => e.CustomerCanvas).HasColumnName("customer_canvas");
        b.Property(e => e.CompanyCanvas).HasColumnName("company_canvas");
        b.Property(e => e.ExpiresAt).HasColumnName("expires_at");
        b.Property(e => e.CreatedAt).HasColumnName("created_at");
        b.HasIndex(e => e.CustomerTokenHash).IsUnique().HasDatabaseName("signing_evidence_customer_token_hash_key");
        b.HasIndex(e => e.CompanyTokenHash).IsUnique().HasDatabaseName("signing_evidence_company_token_hash_key");
        b.HasOne<SigningSession>().WithOne().HasForeignKey<SigningEvidence>(e => e.SigningSessionId)
            .HasConstraintName("signing_evidence_signing_session_id_fkey").OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>qtkd.mail_outbox (was signing_mail). The per-session party key and the official-send key are partial indexes in migration SQL.</summary>
public sealed class MailOutboxConfiguration : IEntityTypeConfiguration<MailOutbox>
{
    public void Configure(EntityTypeBuilder<MailOutbox> b)
    {
        b.ToTable("mail_outbox");
        b.HasKey(m => m.Id).HasName("mail_outbox_pkey");
        b.Property(m => m.Id).HasColumnName("mail_outbox_id");
        b.Property(m => m.RecordType).HasColumnName("record_type");
        b.Property(m => m.ContractId).HasColumnName("contract_id");
        b.Property(m => m.PaymentStatementId).HasColumnName("payment_statement_id");
        b.Property(m => m.PriceListId).HasColumnName("price_list_id");
        b.Property(m => m.SigningSessionId).HasColumnName("signing_session_id");
        b.Property(m => m.Purpose).HasColumnName("purpose").HasMaxLength(40);
        b.Property(m => m.Channel).HasColumnName("channel").HasMaxLength(20).HasDefaultValue("Email");
        b.Property(m => m.Party).HasColumnName("party").HasMaxLength(20);
        b.Property(m => m.Recipient).HasColumnName("recipient").HasMaxLength(254);
        b.Property(m => m.Subject).HasColumnName("subject").HasMaxLength(200);
        b.Property(m => m.Body).HasColumnName("body");
        b.Property(m => m.Payload).HasColumnName("payload").HasColumnType("jsonb");
        b.Property(m => m.SourceId).HasColumnName("source_id");
        b.Property(m => m.ContentVersion).HasColumnName("content_version");
        b.Property(m => m.State).HasColumnName("state").HasMaxLength(20);
        b.Property(m => m.Attempts).HasColumnName("attempts");
        b.Property(m => m.NextAttemptAt).HasColumnName("next_attempt_at");
        b.Property(m => m.SentAt).HasColumnName("sent_at");
        b.Property(m => m.CreatedBy).HasColumnName("created_by");
        b.Property(m => m.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp(6) with time zone").HasDefaultValueSql("CURRENT_TIMESTAMP");
        b.HasIndex(m => new { m.State, m.NextAttemptAt }).HasDatabaseName("mail_outbox_state_next_attempt_at_idx");
        b.HasIndex(m => m.SigningSessionId).HasDatabaseName("mail_outbox_signing_session_id_idx");
        b.HasIndex(m => m.ContractId).HasDatabaseName("mail_outbox_contract_id_idx");
        b.HasIndex(m => m.PaymentStatementId).HasDatabaseName("mail_outbox_payment_statement_id_idx");
        b.HasIndex(m => m.PriceListId).HasDatabaseName("mail_outbox_price_list_id_idx");
        b.HasIndex(m => m.CreatedBy).HasDatabaseName("mail_outbox_created_by_idx");
        b.HasOne<SigningSession>().WithMany().HasForeignKey(m => m.SigningSessionId)
            .HasConstraintName("mail_outbox_signing_session_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Contract>().WithMany().HasForeignKey(m => m.ContractId)
            .HasConstraintName("mail_outbox_contract_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PaymentStatement>().WithMany().HasForeignKey(m => m.PaymentStatementId)
            .HasConstraintName("mail_outbox_payment_statement_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PriceList>().WithMany().HasForeignKey(m => m.PriceListId)
            .HasConstraintName("mail_outbox_price_list_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<QTKD.Domain.Identity.UserAccount>().WithMany().HasForeignKey(m => m.CreatedBy)
            .HasConstraintName("mail_outbox_created_by_fkey").OnDelete(DeleteBehavior.Restrict);
    }
}
