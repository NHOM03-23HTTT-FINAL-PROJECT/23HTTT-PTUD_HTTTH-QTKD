using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;

namespace QTKD.Infrastructure.Persistence.Configurations.Areas;

public sealed class AreaOutputSourceConfiguration : IEntityTypeConfiguration<AreaOutputSource>
{
    public void Configure(EntityTypeBuilder<AreaOutputSource> b)
    {
        b.ToTable("area_output_source");
        b.HasKey(x => new { x.SourceId, x.Revision }).HasName("area_output_source_pkey");
        b.Property(x => x.AreaCode).HasColumnName("area_code").HasMaxLength(50);
        b.Property(x => x.AreaId).HasColumnName("area_id");
        b.Property(x => x.AreaName).HasColumnName("area_name").HasMaxLength(200);
        b.Property(x => x.BillingPeriod).HasColumnName("billing_period").HasMaxLength(7);
        b.Property(x => x.ConfirmedAt).HasColumnName("confirmed_at");
        b.Property(x => x.ConfirmedBy).HasColumnName("confirmed_by");
        b.Property(x => x.ContractId).HasColumnName("contract_id");
        b.Property(x => x.EvidenceKey).HasColumnName("evidence_key").HasMaxLength(32);
        b.Property(x => x.EvidenceName).HasColumnName("evidence_name").HasMaxLength(255);
        b.Property(x => x.EvidenceSize).HasColumnName("evidence_size");
        b.Property(x => x.PerformedAt).HasColumnName("performed_at");
        b.Property(x => x.Quantity).HasColumnName("quantity").HasColumnType("numeric(19,4)");
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(1000);
        b.Property(x => x.Reference).HasColumnName("reference").HasMaxLength(120);
        b.Property(x => x.Revision).HasColumnName("revision");
        b.Property(x => x.ServiceId).HasColumnName("service_id");
        b.Property(x => x.SourceId).HasColumnName("source_id");
        b.Property(x => x.Unit).HasColumnName("unit").HasMaxLength(50);
        b.HasIndex(x => new { x.AreaId, x.ContractId, x.Reference }).IsUnique()
            .HasDatabaseName("area_output_source_reference_key").HasFilter("revision = 1");
        b.HasOne<Area>().WithMany().HasForeignKey(x => x.AreaId)
            .HasConstraintName("area_output_source_area_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Contract>().WithMany().HasForeignKey(x => x.ContractId)
            .HasConstraintName("area_output_source_contract_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Service>().WithMany().HasForeignKey(x => x.ServiceId)
            .HasConstraintName("area_output_source_service_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ConfirmedBy)
            .HasConstraintName("area_output_source_confirmed_by_fkey").OnDelete(DeleteBehavior.Restrict);
    }
}
