using QTKD.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace QTKD.Infrastructure.Persistence.Configurations.Identity;

/// <summary>qtkd.permission. Names follow the original DDL; CHECKs, triggers and expression indexes live in migration SQL.</summary>
public sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> b)
    {
        b.ToTable("permission");
        b.HasKey(x => x.Code).HasName("permission_pkey");
        b.Property(x => x.Code).HasColumnName("permission_code").HasColumnType("character varying(100)");
        b.Property(x => x.Name).HasColumnName("name").HasColumnType("character varying(200)");
    }
}
