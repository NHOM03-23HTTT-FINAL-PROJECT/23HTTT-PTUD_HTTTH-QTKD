using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;

namespace QTKD.Infrastructure.Persistence.Configurations.Customers;

public sealed class BillingLineMarkConfiguration : IEntityTypeConfiguration<BillingLineMark>
{
    public void Configure(EntityTypeBuilder<BillingLineMark> b)
    {
        b.ToTable("billing_line_mark");
        b.HasKey(x => x.MarkId).HasName("billing_line_mark_pkey");
        b.Property(x => x.MarkId).HasColumnName("mark_id");
        b.Property(x => x.CustomerId).HasColumnName("customer_id");
        b.Property(x => x.SuspensionNo).HasColumnName("suspension_no");
        b.Property(x => x.VolumeLineId).HasColumnName("volume_line_id");
        b.Property(x => x.Mark).HasColumnName("mark").HasMaxLength(30);
        b.Property(x => x.Note).HasColumnName("note").HasMaxLength(2000);
        b.Property(x => x.MarkedBy).HasColumnName("marked_by");
        b.Property(x => x.MarkedAt).HasColumnName("marked_at");
        b.HasIndex(x => new { x.CustomerId, x.SuspensionNo, x.VolumeLineId }).IsUnique().HasDatabaseName("billing_line_mark_suspension_line_key");
        b.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId)
            .HasConstraintName("billing_line_mark_customer_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<VolumeLine>().WithMany().HasForeignKey(x => x.VolumeLineId)
            .HasConstraintName("billing_line_mark_volume_line_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.MarkedBy)
            .HasConstraintName("billing_line_mark_marked_by_fkey").OnDelete(DeleteBehavior.Restrict);
    }
}
