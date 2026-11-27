using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Domain.Entities;

namespace QTKD.Infrastructure.Persistence.Configurations.Customers;

public sealed class CustomerContactConfiguration : IEntityTypeConfiguration<CustomerContactPerson>
{
    public void Configure(EntityTypeBuilder<CustomerContactPerson> b)
    {
        b.ToTable("customer_contact");
        b.HasKey(c => c.Id);
        b.Property(c => c.Id).HasColumnName("contact_id").HasDefaultValueSql("gen_random_uuid()");
        b.Property(c => c.CustomerId).HasColumnName("customer_id");
        b.Property(c => c.Name).HasColumnName("full_name").HasMaxLength(200);
        b.Property(c => c.Title).HasColumnName("title").HasMaxLength(150);
        b.Property(c => c.Role).HasColumnName("work_role").HasMaxLength(150);
        b.Property(c => c.Email).HasColumnName("email").HasMaxLength(254);
        b.Property(c => c.Phone).HasColumnName("phone").HasMaxLength(30);
        b.Property(c => c.IsPrimary).HasColumnName("is_primary");
        b.Property(c => c.RemovedAt).HasColumnName("removed_at");
        b.HasIndex(c => c.CustomerId).HasDatabaseName("customer_contact_primary").IsUnique().HasFilter("is_primary");
        b.HasOne<Customer>().WithMany().HasForeignKey(c => c.CustomerId).OnDelete(DeleteBehavior.Restrict);
    }
}
