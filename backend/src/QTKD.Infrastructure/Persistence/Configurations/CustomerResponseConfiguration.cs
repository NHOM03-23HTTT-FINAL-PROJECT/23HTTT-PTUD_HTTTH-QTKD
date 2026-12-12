using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Domain.Entities;

namespace QTKD.Infrastructure.Persistence.Configurations.Pricing;

/// <summary>qtkd.customer_response (append-only; CHECKs and the history trigger live in migration SQL).</summary>
public sealed class CustomerResponseConfiguration : IEntityTypeConfiguration<CustomerResponse>
{
    public void Configure(EntityTypeBuilder<CustomerResponse> b)
    {
        b.ToTable("customer_response");
        b.HasKey(x => x.CustomerResponseId).HasName("customer_response_pkey");
        b.Property(x => x.CustomerResponseId).HasColumnName("customer_response_id").HasColumnType("uuid").HasDefaultValueSql("gen_random_uuid()");
        b.Property(x => x.PriceListId).HasColumnName("price_list_id").HasColumnType("uuid");
        b.Property(x => x.StatementId).HasColumnName("payment_statement_id").HasColumnType("uuid");
        b.Property(x => x.MailOutboxId).HasColumnName("mail_outbox_id").HasColumnType("uuid");
        b.Property(x => x.Version).HasColumnName("version");
        b.Property(x => x.Result).HasColumnName("result");
        b.Property(x => x.DocumentName).HasColumnName("document_name").HasColumnType("character varying(255)");
        b.Property(x => x.DocumentPath).HasColumnName("document_path").HasColumnType("text");
        b.Property(x => x.DocumentContentType).HasColumnName("document_content_type").HasColumnType("character varying(200)");
        b.Property(x => x.DocumentSize).HasColumnName("document_size");
        b.Property(x => x.Snapshot).HasColumnName("snapshot").HasColumnType("jsonb");
        b.Property(x => x.RecordedBy).HasColumnName("recorded_by").HasColumnType("uuid");
        b.Property(x => x.RecordedAt).HasColumnName("recorded_at").HasColumnType("timestamp(6) with time zone").HasDefaultValueSql("CURRENT_TIMESTAMP");
        b.HasIndex(x => new { x.PriceListId, x.RecordedAt }).HasDatabaseName("customer_response_price_list_id_recorded_at_idx");
        b.HasIndex(x => new { x.StatementId, x.RecordedAt }).HasDatabaseName("customer_response_statement_idx");
        b.HasIndex(x => x.MailOutboxId).HasDatabaseName("customer_response_mail_outbox_id_idx");
        b.HasIndex(x => x.RecordedBy).HasDatabaseName("customer_response_recorded_by_idx");
        b.HasOne<PriceList>().WithMany().HasForeignKey(x => x.PriceListId)
            .HasConstraintName("customer_response_price_list_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PaymentStatement>().WithMany().HasForeignKey(x => x.StatementId)
            .HasConstraintName("customer_response_statement_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MailOutbox>().WithMany().HasForeignKey(x => x.MailOutboxId)
            .HasConstraintName("customer_response_mail_outbox_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<QTKD.Domain.Identity.UserAccount>().WithMany().HasForeignKey(x => x.RecordedBy)
            .HasConstraintName("customer_response_recorded_by_fkey").OnDelete(DeleteBehavior.Restrict);
    }
}
