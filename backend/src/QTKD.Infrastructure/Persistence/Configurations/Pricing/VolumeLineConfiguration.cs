using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using SessionEndReason = QTKD.Domain.Identity.SessionEndReason;
using RecordType = QTKD.Domain.Notifications.RecordType;
using SendStatus = QTKD.Domain.Notifications.SendStatus;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;

namespace QTKD.Infrastructure.Persistence.Configurations.Pricing;

/// <summary>qtkd.volume_line. Names follow the original DDL; CHECKs, triggers and expression indexes live in migration SQL.</summary>
public sealed class VolumeLineConfiguration : IEntityTypeConfiguration<VolumeLine>
{
    public void Configure(EntityTypeBuilder<VolumeLine> b)
    {
        b.ToTable("volume_line");
        b.HasKey(x => x.VolumeLineId).HasName("volume_line_pkey");
        b.Property(x => x.VolumeLineId).HasColumnName("volume_line_id").HasColumnType("uuid").HasDefaultValueSql("gen_random_uuid()");
        b.Property(x => x.VolumePeriodId).HasColumnName("volume_period_id").HasColumnType("uuid");
        b.Property(x => x.ServiceId).HasColumnName("service_id").HasColumnType("uuid");
        b.Property(x => x.AreaId).HasColumnName("area_id").HasColumnType("uuid");
        b.Property(x => x.Quantity).HasColumnName("quantity").HasColumnType("numeric(19,4)");
        b.Property(x => x.RecordCode).HasColumnName("record_code").HasMaxLength(40);
        b.Property(x => x.PublicCode).HasColumnName("public_code").HasMaxLength(27).ValueGeneratedOnAdd();
        b.Property(x => x.Unit).HasColumnName("unit").HasMaxLength(50);
        b.Property(x => x.PerformedAt).HasColumnName("performed_at");
        b.Property(x => x.SourceKind).HasColumnName("source_kind").HasMaxLength(20);
        b.Property(x => x.SourceKey).HasColumnName("source_key").HasMaxLength(120);
        b.Property(x => x.AreaSourceId).HasColumnName("area_source_id");
        b.Property(x => x.AreaSourceRevision).HasColumnName("area_source_revision");
        b.Property(x => x.RecordedBy).HasColumnName("recorded_by");
        b.Property(x => x.RecordedAt).HasColumnName("recorded_at");
        b.Property(x => x.ConfirmationStatus).HasColumnName("confirmation_status").HasMaxLength(20);
        b.Property(x => x.ConfirmedBy).HasColumnName("confirmed_by");
        b.Property(x => x.ConfirmedAt).HasColumnName("confirmed_at");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.AreaCodeSnapshot).HasColumnName("area_code_snapshot");
        b.Property(x => x.AreaNameSnapshot).HasColumnName("area_name_snapshot");
        b.HasIndex(x => x.RecordCode).IsUnique().HasDatabaseName("volume_line_record_code_key");
        b.HasIndex(x => x.PublicCode).IsUnique().HasDatabaseName("volume_line_public_code_key");
        b.HasIndex(x => new { x.SourceKind, x.SourceKey }).IsUnique().HasDatabaseName("volume_line_source_key");
        b.HasIndex(x => x.AreaSourceId).IsUnique().HasDatabaseName("volume_line_area_source_key");
        b.HasOne<AreaOutputSource>().WithMany().HasForeignKey(x => new { x.AreaSourceId, x.AreaSourceRevision })
            .HasConstraintName("volume_line_area_source_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.RecordedBy).HasDatabaseName("volume_line_recorded_by_idx");
        b.HasIndex(x => x.ConfirmedBy).HasDatabaseName("volume_line_confirmed_by_idx");
        b.HasIndex(x => x.PerformedAt).HasDatabaseName("volume_line_performed_at_idx");
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.RecordedBy)
            .HasConstraintName("volume_line_recorded_by_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ConfirmedBy)
            .HasConstraintName("volume_line_confirmed_by_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.VolumePeriodId).HasDatabaseName("volume_line_volume_period_id_idx");
        b.HasIndex(x => x.ServiceId).HasDatabaseName("volume_line_service_id_idx");
        b.HasIndex(x => x.AreaId).HasDatabaseName("volume_line_area_id_idx");
        b.HasOne<VolumePeriod>().WithMany().HasForeignKey(x => x.VolumePeriodId)
            .HasConstraintName("volume_line_volume_period_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<QTKD.Domain.Entities.Service>().WithMany().HasForeignKey(x => x.ServiceId)
            .HasConstraintName("volume_line_service_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<QTKD.Domain.Entities.Area>().WithMany().HasForeignKey(x => x.AreaId)
            .HasConstraintName("volume_line_area_id_fkey").OnDelete(DeleteBehavior.Restrict);
    }
}
