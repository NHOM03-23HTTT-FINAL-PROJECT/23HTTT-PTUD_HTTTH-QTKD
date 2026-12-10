using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;

namespace QTKD.Infrastructure.Persistence.Configurations.Pricing;

public sealed class VolumeLineVersionConfiguration : IEntityTypeConfiguration<VolumeLineVersion>
{
    public void Configure(EntityTypeBuilder<VolumeLineVersion> b)
    {
        b.ToTable("volume_line_version");
        b.HasKey(x => new { x.VolumeLineId, x.Version }).HasName("volume_line_version_pkey");
        b.Property(x => x.VolumeLineId).HasColumnName("volume_line_id");
        b.Property(x => x.Version).HasColumnName("version");
        b.Property(x => x.BeforeData).HasColumnName("before_data").HasColumnType("jsonb");
        b.Property(x => x.AfterData).HasColumnName("after_data").HasColumnType("jsonb");
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(1000);
        b.Property(x => x.AttachmentId).HasColumnName("attachment_id");
        b.Property(x => x.ChangedBy).HasColumnName("changed_by");
        b.Property(x => x.ChangedAt).HasColumnName("changed_at");
        b.Property(x => x.UnlockId).HasColumnName("unlock_id");
        b.HasOne<OutputUnlock>().WithMany().HasForeignKey(x => x.UnlockId)
            .HasConstraintName("volume_line_version_unlock_id_fkey").OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x => x.AttachmentId).HasDatabaseName("volume_line_version_attachment_id_idx");
        b.HasIndex(x => x.ChangedBy).HasDatabaseName("volume_line_version_changed_by_idx");
        b.HasOne<VolumeLine>().WithMany().HasForeignKey(x => x.VolumeLineId)
            .HasConstraintName("volume_line_version_volume_line_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Attachment>().WithMany().HasForeignKey(x => x.AttachmentId)
            .HasConstraintName("volume_line_version_attachment_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ChangedBy)
            .HasConstraintName("volume_line_version_changed_by_fkey").OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class VolumePeriodVersionConfiguration : IEntityTypeConfiguration<VolumePeriodVersion>
{
    public void Configure(EntityTypeBuilder<VolumePeriodVersion> b)
    {
        b.ToTable("volume_period_version");
        b.HasKey(x => x.VolumePeriodVersionId).HasName("volume_period_version_pkey");
        b.Property(x => x.VolumePeriodVersionId).HasColumnName("volume_period_version_id");
        b.Property(x => x.VolumePeriodId).HasColumnName("volume_period_id");
        b.Property(x => x.Revision).HasColumnName("revision");
        b.Property(x => x.Snapshot).HasColumnName("snapshot").HasColumnType("jsonb");
        b.Property(x => x.LockedBy).HasColumnName("locked_by");
        b.Property(x => x.LockedAt).HasColumnName("locked_at");
        b.HasIndex(x => new { x.VolumePeriodId, x.Revision }).IsUnique().HasDatabaseName("volume_period_version_revision_key");
        b.HasIndex(x => x.LockedBy).HasDatabaseName("volume_period_version_locked_by_idx");
        b.HasOne<VolumePeriod>().WithMany().HasForeignKey(x => x.VolumePeriodId)
            .HasConstraintName("volume_period_version_volume_period_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.LockedBy)
            .HasConstraintName("volume_period_version_locked_by_fkey").OnDelete(DeleteBehavior.Restrict);
    }
}
