using QTKD.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Infrastructure.Persistence.Configurations.Pricing;

/// <summary>qtkd.price_list. Mirrors contract naming; CHECKs, triggers and partial indexes live in migration SQL.</summary>
public sealed class PriceListConfiguration : IEntityTypeConfiguration<PriceList>
{
    public void Configure(EntityTypeBuilder<PriceList> b)
    {
        b.ToTable("price_list");
        b.HasKey(x => x.PriceListId).HasName("price_list_pkey");
        b.Property(x => x.PriceListId).HasColumnName("price_list_id").HasColumnType("uuid").HasDefaultValueSql("gen_random_uuid()");
        b.Property(x => x.PriceListCode).HasColumnName("price_list_code").HasColumnType("character varying(50)").HasDefaultValueSql("('BG-'::text || lpad((nextval('qtkd.price_list_code_seq'::regclass))::text, 6, '0'::text))");
        b.Property(x => x.ContractId).HasColumnName("contract_id").HasColumnType("uuid");
        b.Property(x => x.VersionNo).HasColumnName("version_no").HasDefaultValue(1);
        b.Property(x => x.Version).HasColumnName("version").HasDefaultValue(1);
        b.Property(x => x.RecipientContactId).HasColumnName("recipient_contact_id");
        b.HasIndex(x => x.RecipientContactId).HasDatabaseName("price_list_recipient_contact_id_idx");
        b.HasOne<QTKD.Domain.Entities.CustomerContactPerson>().WithMany().HasForeignKey(x => x.RecipientContactId).HasConstraintName("price_list_recipient_contact_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.ParentPriceListId).HasColumnName("parent_price_list_id").HasColumnType("uuid");
        b.Property(x => x.AdjustmentReason).HasColumnName("adjustment_reason").HasColumnType("text");
        b.Property(x => x.AppendixContractId).HasColumnName("appendix_contract_id").HasColumnType("uuid");
        b.Property(x => x.EffectiveFrom).HasColumnName("effective_from").HasColumnType("date");
        b.Property(x => x.EffectiveTo).HasColumnName("effective_to").HasColumnType("date");
        b.Property(x => x.Status).HasColumnName("status").HasDefaultValue(PriceListStatus.Draft);
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasColumnType("uuid");
        b.Property(x => x.OwnerId).HasColumnName("owner_id").HasColumnType("uuid");
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp(6) with time zone").HasDefaultValueSql("CURRENT_TIMESTAMP");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp(6) with time zone").HasDefaultValueSql("CURRENT_TIMESTAMP");
        b.Property(x => x.CancelledBy).HasColumnName("cancelled_by").HasColumnType("uuid");
        b.Property(x => x.CancelledAt).HasColumnName("cancelled_at").HasColumnType("timestamp(6) with time zone");
        b.Property(x => x.CancellationReason).HasColumnName("cancellation_reason").HasColumnType("text");
        b.Property(x => x.ApprovedAt).HasColumnName("approved_at").HasColumnType("timestamp(6) with time zone");
        b.Property(x => x.AppliedAt).HasColumnName("applied_at").HasColumnType("timestamp(6) with time zone");
        b.Property(x => x.AppliedFrom).HasColumnName("applied_from").HasColumnType("date");
        b.Property(x => x.AppliedTo).HasColumnName("applied_to").HasColumnType("date");
        b.HasIndex(x => x.PriceListCode).IsUnique().HasDatabaseName("price_list_price_list_code_key");
        b.HasIndex(x => x.ContractId).HasDatabaseName("price_list_contract_id_idx");
        b.HasIndex(x => x.CreatedBy).HasDatabaseName("price_list_created_by_idx");
        b.HasIndex(x => x.OwnerId).HasDatabaseName("price_list_owner_id_idx");
        b.HasIndex(x => x.ParentPriceListId).HasDatabaseName("price_list_parent_price_list_id_idx");
        b.HasIndex(x => x.AppendixContractId).HasDatabaseName("price_list_appendix_contract_id_idx");
        b.HasIndex(x => x.CancelledBy).HasDatabaseName("price_list_cancelled_by_idx");
        b.HasOne<Contract>().WithMany().HasForeignKey(x => x.ContractId)
            .HasConstraintName("price_list_contract_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CreatedBy)
            .HasConstraintName("price_list_created_by_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.OwnerId)
            .HasConstraintName("price_list_owner_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PriceList>().WithMany().HasForeignKey(x => x.ParentPriceListId)
            .HasConstraintName("price_list_parent_price_list_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Contract>().WithMany().HasForeignKey(x => x.AppendixContractId)
            .HasConstraintName("price_list_appendix_contract_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CancelledBy)
            .HasConstraintName("price_list_cancelled_by_fkey").OnDelete(DeleteBehavior.Restrict);
    }
}
