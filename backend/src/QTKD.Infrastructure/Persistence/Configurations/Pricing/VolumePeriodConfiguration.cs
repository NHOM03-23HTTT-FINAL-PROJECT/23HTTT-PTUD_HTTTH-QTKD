using QTKD.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using SessionEndReason = QTKD.Domain.Identity.SessionEndReason;
using RecordType = QTKD.Domain.Notifications.RecordType;
using SendStatus = QTKD.Domain.Notifications.SendStatus;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Infrastructure.Persistence.Configurations.Pricing;

/// <summary>qtkd.volume_period. Names follow the original DDL; CHECKs, triggers and expression indexes live in migration SQL.</summary>
public sealed class VolumePeriodConfiguration : IEntityTypeConfiguration<VolumePeriod>
{
    public void Configure(EntityTypeBuilder<VolumePeriod> b)
    {
        b.ToTable("volume_period");
        b.Property(x => x.ActiveUnlockId).HasColumnName("active_unlock_id");
        b.HasOne<OutputUnlock>().WithMany().HasForeignKey(x => x.ActiveUnlockId)
            .HasConstraintName("volume_period_active_unlock_id_fkey").OnDelete(DeleteBehavior.NoAction);
        b.HasKey(x => x.VolumePeriodId).HasName("volume_period_pkey");
        b.Property(x => x.VolumePeriodId).HasColumnName("volume_period_id").HasColumnType("uuid").HasDefaultValueSql("gen_random_uuid()");
        b.Property(x => x.ContractId).HasColumnName("contract_id").HasColumnType("uuid");
        b.Property(x => x.BillingPeriod).HasColumnName("billing_period").HasColumnType("character varying(7)");
        b.Property(x => x.Status).HasColumnName("status").HasDefaultValue(VolumeStatus.Draft);
        b.Property(x => x.LockedBy).HasColumnName("locked_by").HasColumnType("uuid");
        b.Property(x => x.LockedAt).HasColumnName("locked_at").HasColumnType("timestamp(6) with time zone");
        b.Property(x => x.Revision).HasColumnName("revision").HasDefaultValue(0).IsConcurrencyToken();
        b.Property(x => x.SubmittedRevision).HasColumnName("submitted_revision");
        b.Property(x => x.SubmittedBy).HasColumnName("submitted_by");
        b.Property(x => x.SubmittedAt).HasColumnName("submitted_at");
        b.Property(x => x.ReturnReason).HasColumnName("return_reason").HasMaxLength(1000);
        b.HasIndex(x => x.SubmittedBy).HasDatabaseName("volume_period_submitted_by_idx");
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.SubmittedBy)
            .HasConstraintName("volume_period_submitted_by_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ContractId, x.BillingPeriod }).IsUnique().HasDatabaseName("volume_period_contract_id_billing_period_key");
        b.HasIndex(x => x.ContractId).HasDatabaseName("volume_period_contract_id_idx");
        b.HasIndex(x => x.LockedBy).HasDatabaseName("volume_period_locked_by_idx");
        b.HasOne<Contract>().WithMany().HasForeignKey(x => x.ContractId)
            .HasConstraintName("volume_period_contract_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.LockedBy)
            .HasConstraintName("volume_period_locked_by_fkey").OnDelete(DeleteBehavior.Restrict);
    }
}
