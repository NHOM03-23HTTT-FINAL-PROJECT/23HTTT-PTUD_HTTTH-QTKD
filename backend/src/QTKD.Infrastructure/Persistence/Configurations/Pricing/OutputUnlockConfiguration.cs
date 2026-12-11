using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;

namespace QTKD.Infrastructure.Persistence.Configurations.Pricing;

public sealed class OutputUnlockConfiguration :
    IEntityTypeConfiguration<OutputUnlock>,
    IEntityTypeConfiguration<OutputUnlockLine>,
    IEntityTypeConfiguration<OutputUnlockEvidence>,
    IEntityTypeConfiguration<OutputReconciliationHold>
{
    public void Configure(EntityTypeBuilder<OutputUnlock> b)
    {
        b.Property(x => x.PublicCode).HasColumnName("public_code").HasMaxLength(27).ValueGeneratedOnAdd();
        b.HasIndex(x => x.PublicCode).IsUnique().HasDatabaseName("output_unlock_public_code_key");
        b.ToTable("output_unlock");
        b.HasKey(x => x.Id).HasName("output_unlock_pkey");
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.PeriodId).HasColumnName("period_id");
        b.Property(x => x.BaseVersionId).HasColumnName("base_version_id");
        b.Property(x => x.ResultVersionId).HasColumnName("result_version_id");
        b.Property(x => x.Status).HasColumnName("status");
        b.Property(x => x.Discrepancy).HasColumnName("discrepancy");
        b.Property(x => x.Reason).HasColumnName("reason");
        b.Property(x => x.Basis).HasColumnName("basis");
        b.Property(x => x.Scope).HasColumnName("scope");
        b.Property(x => x.Impact).HasColumnName("impact");
        b.Property(x => x.PaymentReferences).HasColumnName("payment_references").HasColumnType("jsonb");
        b.Property(x => x.SubmittedBy).HasColumnName("submitted_by");
        b.Property(x => x.SubmittedAt).HasColumnName("submitted_at");
        b.Property(x => x.DecidedBy).HasColumnName("decided_by");
        b.Property(x => x.DecidedAt).HasColumnName("decided_at");
        b.Property(x => x.DecisionNote).HasColumnName("decision_note");
        b.Property(x => x.OpenedBy).HasColumnName("opened_by");
        b.Property(x => x.OpenedAt).HasColumnName("opened_at");
        b.HasIndex(x => x.PeriodId).HasDatabaseName("output_unlock_period_idx");
        b.HasIndex(x => x.ResultVersionId).IsUnique().HasDatabaseName("output_unlock_result_version_id_key");
        b.HasOne<VolumePeriod>().WithMany().HasForeignKey(x => x.PeriodId)
            .HasConstraintName("output_unlock_period_id_fkey").OnDelete(DeleteBehavior.NoAction);
        b.HasOne<VolumePeriodVersion>().WithMany().HasForeignKey(x => x.BaseVersionId)
            .HasConstraintName("output_unlock_base_version_id_fkey").OnDelete(DeleteBehavior.NoAction);
        b.HasOne<VolumePeriodVersion>().WithMany().HasForeignKey(x => x.ResultVersionId)
            .HasConstraintName("output_unlock_result_version_id_fkey").OnDelete(DeleteBehavior.NoAction);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.SubmittedBy)
            .HasConstraintName("output_unlock_submitted_by_fkey").OnDelete(DeleteBehavior.NoAction);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.DecidedBy)
            .HasConstraintName("output_unlock_decided_by_fkey").OnDelete(DeleteBehavior.NoAction);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.OpenedBy)
            .HasConstraintName("output_unlock_opened_by_fkey").OnDelete(DeleteBehavior.NoAction);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.UnlockId)
            .HasConstraintName("output_unlock_line_unlock_id_fkey").OnDelete(DeleteBehavior.NoAction);
        b.HasMany(x => x.Evidence).WithOne().HasForeignKey(x => x.UnlockId)
            .HasConstraintName("output_unlock_evidence_unlock_id_fkey").OnDelete(DeleteBehavior.NoAction);
    }

    public void Configure(EntityTypeBuilder<OutputUnlockLine> b)
    {
        b.ToTable("output_unlock_line");
        b.HasKey(x => new { x.UnlockId, x.LineId }).HasName("output_unlock_line_pkey");
        b.Property(x => x.UnlockId).HasColumnName("unlock_id");
        b.Property(x => x.LineId).HasColumnName("line_id");
        b.HasOne<VolumeLine>().WithMany().HasForeignKey(x => x.LineId)
            .HasConstraintName("output_unlock_line_line_id_fkey").OnDelete(DeleteBehavior.NoAction);
    }

    public void Configure(EntityTypeBuilder<OutputUnlockEvidence> b)
    {
        b.ToTable("output_unlock_evidence");
        b.HasKey(x => x.Id).HasName("output_unlock_evidence_pkey");
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.UnlockId).HasColumnName("unlock_id");
        b.Property(x => x.Name).HasColumnName("name");
        b.Property(x => x.StorageKey).HasColumnName("storage_key");
        b.Property(x => x.Size).HasColumnName("size");
    }

    public void Configure(EntityTypeBuilder<OutputReconciliationHold> b)
    {
        b.ToTable("output_reconciliation_hold");
        b.HasKey(x => x.Id).HasName("output_reconciliation_hold_pkey");
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.LineId).HasColumnName("line_id");
        b.Property(x => x.OpenedVersion).HasColumnName("opened_version");
        b.Property(x => x.Reason).HasColumnName("reason");
        b.Property(x => x.ReportedBy).HasColumnName("reported_by");
        b.Property(x => x.EvidenceId).HasColumnName("evidence_id");
        b.Property(x => x.OpenedBy).HasColumnName("opened_by");
        b.Property(x => x.OpenedAt).HasColumnName("opened_at");
        b.Property(x => x.ClosedBy).HasColumnName("closed_by");
        b.Property(x => x.ClosedAt).HasColumnName("closed_at");
        b.Property(x => x.ClosedVersion).HasColumnName("closed_version");
        b.Property(x => x.Conclusion).HasColumnName("conclusion");
        b.Property(x => x.Basis).HasColumnName("basis");
        b.HasOne<VolumeLine>().WithMany().HasForeignKey(x => x.LineId)
            .HasConstraintName("output_reconciliation_hold_line_id_fkey").OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Attachment>().WithMany().HasForeignKey(x => x.EvidenceId)
            .HasConstraintName("output_reconciliation_hold_evidence_id_fkey").OnDelete(DeleteBehavior.NoAction);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.OpenedBy)
            .HasConstraintName("output_reconciliation_hold_opened_by_fkey").OnDelete(DeleteBehavior.NoAction);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ClosedBy)
            .HasConstraintName("output_reconciliation_hold_closed_by_fkey").OnDelete(DeleteBehavior.NoAction);
    }
}
