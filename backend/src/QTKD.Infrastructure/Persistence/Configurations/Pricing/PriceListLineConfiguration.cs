using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Domain.Entities;

namespace QTKD.Infrastructure.Persistence.Configurations.Pricing;

/// <summary>qtkd.price_list_line. Triggers keep ContractId/IsOpen/AppliedFrom/AppliedTo in sync; CHECKs and partial indexes live in migration SQL.</summary>
public sealed class PriceListLineConfiguration : IEntityTypeConfiguration<PriceListLine>
{
    public void Configure(EntityTypeBuilder<PriceListLine> b)
    {
        b.ToTable("price_list_line");
        b.HasKey(x => x.LineId).HasName("price_list_line_pkey");
        b.Property(x => x.LineId).HasColumnName("price_list_line_id").HasColumnType("uuid").HasDefaultValueSql("gen_random_uuid()");
        b.Property(x => x.PriceListId).HasColumnName("price_list_id").HasColumnType("uuid");
        b.Property(x => x.ContractItemId).HasColumnName("contract_item_id").HasColumnType("uuid");
        b.Property(x => x.ContractId).HasColumnName("contract_id").HasColumnType("uuid");
        b.Property(x => x.ServiceId).HasColumnName("service_id").HasColumnType("uuid");
        b.Property(x => x.AreaId).HasColumnName("area_id").HasColumnType("uuid");
        b.Property(x => x.UnitPrice).HasColumnName("unit_price").HasColumnType("numeric(19,2)");
        b.Property(x => x.Unit).HasColumnName("unit").HasColumnType("character varying(50)");
        b.Property(x => x.TaxRate).HasColumnName("tax_rate").HasColumnType("numeric(5,2)").HasDefaultValue(0m);
        b.Property(x => x.IsOpen).HasColumnName("is_open").HasDefaultValue(true);
        b.Property(x => x.AppliedFrom).HasColumnName("applied_from").HasColumnType("date");
        b.Property(x => x.AppliedTo).HasColumnName("applied_to").HasColumnType("date");
        b.HasIndex(x => new { x.PriceListId, x.ServiceId, x.AreaId }).IsUnique().AreNullsDistinct(false).HasDatabaseName("price_list_line_price_list_id_service_id_area_id_key");
        b.HasIndex(x => x.PriceListId).HasDatabaseName("price_list_line_price_list_id_idx");
        b.HasIndex(x => x.ServiceId).HasDatabaseName("price_list_line_service_id_idx");
        b.HasIndex(x => x.AreaId).HasDatabaseName("price_list_line_area_id_idx");
        b.HasIndex(x => x.ContractItemId).HasDatabaseName("price_list_line_contract_item_id_idx");
        b.HasIndex(x => x.ContractId).HasDatabaseName("price_list_line_contract_id_idx");
        b.HasOne<PriceList>().WithMany().HasForeignKey(x => x.PriceListId)
            .HasConstraintName("price_list_line_price_list_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Service>().WithMany().HasForeignKey(x => x.ServiceId)
            .HasConstraintName("price_list_line_service_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Area>().WithMany().HasForeignKey(x => x.AreaId)
            .HasConstraintName("price_list_line_area_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ContractItem>().WithMany().HasForeignKey(x => x.ContractItemId)
            .HasConstraintName("price_list_line_contract_item_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Contract>().WithMany().HasForeignKey(x => x.ContractId)
            .HasConstraintName("price_list_line_contract_id_fkey").OnDelete(DeleteBehavior.Restrict);
    }
}
