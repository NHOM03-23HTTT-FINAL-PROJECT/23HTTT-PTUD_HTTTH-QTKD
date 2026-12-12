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

namespace QTKD.Infrastructure.Persistence.Configurations.Payments;

/// <summary>qtkd.payment_statement. Names follow the original DDL; CHECKs, triggers and expression indexes live in migration SQL.</summary>
public sealed class PaymentStatementConfiguration : IEntityTypeConfiguration<PaymentStatement>
{
    public void Configure(EntityTypeBuilder<PaymentStatement> b)
    {
        b.ToTable("payment_statement");
        b.HasKey(x => x.StatementId).HasName("payment_statement_pkey");
        b.Property(x => x.StatementId).HasColumnName("payment_statement_id").HasColumnType("uuid").HasDefaultValueSql("gen_random_uuid()");
        b.Property(x => x.Code).HasColumnName("payment_statement_code").HasColumnType("character varying(20)");
        b.Property(x => x.ContractId).HasColumnName("contract_id").HasColumnType("uuid");
        b.Property(x => x.BillingPeriod).HasColumnName("billing_period").HasColumnType("character varying(7)");
        b.Property(x => x.PriceListId).HasColumnName("price_list_id").HasColumnType("uuid");
        b.Property(x => x.VolumePeriodId).HasColumnName("volume_period_id").HasColumnType("uuid");
        b.Property(x => x.VolumePeriodVersionId).HasColumnName("volume_period_version_id");
        b.Property(x => x.VolumeRevision).HasColumnName("volume_revision");
        b.HasIndex(x => x.VolumePeriodVersionId).HasDatabaseName("payment_statement_volume_version_idx");
        b.HasOne<VolumePeriodVersion>().WithMany().HasForeignKey(x => x.VolumePeriodVersionId)
            .HasConstraintName("payment_statement_volume_period_version_id_fkey").OnDelete(DeleteBehavior.NoAction);
        b.Property(x => x.CustomerNameSnapshot).HasColumnName("customer_name_snapshot").HasColumnType("character varying(250)");
        b.Property(x => x.TaxCodeSnapshot).HasColumnName("tax_code_snapshot").HasColumnType("character varying(13)");
        b.Property(x => x.AddressSnapshot).HasColumnName("address_snapshot").HasColumnType("text");
        b.Property(x => x.RepresentativeSnapshot).HasColumnName("representative_snapshot").HasColumnType("character varying(200)");
        b.Property(x => x.Subtotal).HasColumnName("subtotal").HasColumnType("numeric(19,2)");
        b.Property(x => x.TaxAmount).HasColumnName("tax_amount").HasColumnType("numeric(19,2)");
        b.Property(x => x.TotalAmount).HasColumnName("total_amount").HasColumnType("numeric(19,2)");
        b.Property(x => x.Status).HasColumnName("status").HasDefaultValue(PaymentStatus.Draft);
        b.Property(x => x.OriginalStatementId).HasColumnName("original_statement_id").HasColumnType("uuid");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasColumnType("uuid");
        b.Property(x => x.CreatedByRole).HasColumnName("created_by_role")
            .HasDefaultValueSql("'Accountant'::qtkd.user_role")
            .Metadata.SetAfterSaveBehavior(Microsoft.EntityFrameworkCore.Metadata.PropertySaveBehavior.Throw);
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp(6) with time zone").HasDefaultValueSql("CURRENT_TIMESTAMP");
        b.Property(x => x.Version).HasColumnName("version").HasDefaultValue(1);
        b.Property(x => x.SubmissionNote).HasColumnName("submission_note").HasColumnType("text");
        b.Property(x => x.IssuedAt).HasColumnName("issued_at").HasColumnType("timestamp(6) with time zone");
        b.Property(x => x.IssuedBy).HasColumnName("issued_by").HasColumnType("uuid");
        b.Property(x => x.IssuedFileId).HasColumnName("issued_file_id").HasColumnType("uuid");
        b.Property(x => x.IssuedFileSha256).HasColumnName("issued_file_sha256").HasColumnType("character varying(64)");
        b.Property(x => x.IsLocked).HasColumnName("is_locked").HasDefaultValue(false);
        b.HasIndex(x => x.Code).IsUnique().HasDatabaseName("payment_statement_code_key");
        b.HasIndex(x => x.ContractId).HasDatabaseName("payment_statement_contract_id_idx");
        b.HasIndex(x => x.PriceListId).HasDatabaseName("payment_statement_price_list_id_idx");
        b.HasIndex(x => x.VolumePeriodId).HasDatabaseName("payment_statement_volume_period_id_idx");
        b.HasIndex(x => x.OriginalStatementId).HasDatabaseName("payment_statement_original_statement_id_idx");
        b.HasIndex(x => x.CreatedBy).HasDatabaseName("payment_statement_created_by_idx");
        b.HasIndex(x => x.IssuedBy).HasDatabaseName("payment_statement_issued_by_idx");
        b.HasIndex(x => x.IssuedFileId).HasDatabaseName("payment_statement_issued_file_id_idx");
        b.HasOne<Contract>().WithMany().HasForeignKey(x => x.ContractId)
            .HasConstraintName("payment_statement_contract_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PriceList>().WithMany().HasForeignKey(x => x.PriceListId)
            .HasConstraintName("payment_statement_price_list_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<VolumePeriod>().WithMany().HasForeignKey(x => x.VolumePeriodId)
            .HasConstraintName("payment_statement_volume_period_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PaymentStatement>().WithMany().HasForeignKey(x => x.OriginalStatementId)
            .HasConstraintName("payment_statement_original_statement_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CreatedBy)
            .HasConstraintName("payment_statement_created_by_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.IssuedBy)
            .HasConstraintName("payment_statement_issued_by_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Attachment>().WithMany().HasForeignKey(x => x.IssuedFileId)
            .HasConstraintName("payment_statement_issued_file_id_fkey").OnDelete(DeleteBehavior.Restrict);
    }
}
