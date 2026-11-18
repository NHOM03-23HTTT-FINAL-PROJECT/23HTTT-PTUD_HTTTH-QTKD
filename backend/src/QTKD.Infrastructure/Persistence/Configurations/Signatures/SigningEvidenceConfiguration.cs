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

public sealed class SigningMailConfiguration : IEntityTypeConfiguration<SigningMail>
{
    public void Configure(EntityTypeBuilder<SigningMail> b)
    {
        b.ToTable("signing_mail");
        b.HasKey(m => m.Id).HasName("signing_mail_pkey");
        b.Property(m => m.Id).HasColumnName("signing_mail_id");
        b.Property(m => m.SigningSessionId).HasColumnName("signing_session_id");
        b.Property(m => m.Party).HasColumnName("party").HasMaxLength(20);
        b.Property(m => m.Recipient).HasColumnName("recipient").HasMaxLength(254);
        b.Property(m => m.Body).HasColumnName("body");
        b.Property(m => m.State).HasColumnName("state").HasMaxLength(20);
        b.Property(m => m.Attempts).HasColumnName("attempts");
        b.Property(m => m.NextAttemptAt).HasColumnName("next_attempt_at");
        b.Property(m => m.SentAt).HasColumnName("sent_at");
        b.HasIndex(m => new { m.SigningSessionId, m.Party }).IsUnique().HasDatabaseName("signing_mail_signing_session_id_party_key");
        b.HasIndex(m => new { m.State, m.NextAttemptAt }).HasDatabaseName("signing_mail_state_next_attempt_at_idx");
        b.HasOne<SigningSession>().WithMany().HasForeignKey(m => m.SigningSessionId)
            .HasConstraintName("signing_mail_signing_session_id_fkey").OnDelete(DeleteBehavior.Restrict);
    }
}
