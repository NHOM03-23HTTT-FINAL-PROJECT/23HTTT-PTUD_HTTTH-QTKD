using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;

namespace QTKD.Infrastructure.Persistence.Configurations.Areas;

public sealed class AreaImportConfiguration : IEntityTypeConfiguration<AreaImport>
{
    public void Configure(EntityTypeBuilder<AreaImport> b)
    {
        b.ToTable("area_import");
        b.HasKey(x => x.ImportId).HasName("area_import_pkey");
        b.Property(x => x.ImportId).HasColumnName("import_id");
        b.Property(x => x.ImportCode).HasColumnName("import_code").HasMaxLength(20);
        b.Property(x => x.FileName).HasColumnName("file_name").HasMaxLength(255);
        b.Property(x => x.FileKey).HasColumnName("file_key").HasMaxLength(32);
        b.Property(x => x.FileSize).HasColumnName("file_size");
        b.Property(x => x.ReportKey).HasColumnName("report_key").HasMaxLength(32);
        b.Property(x => x.ReportSize).HasColumnName("report_size");
        b.Property(x => x.ImportedBy).HasColumnName("imported_by");
        b.Property(x => x.ImportedAt).HasColumnName("imported_at");
        b.Property(x => x.CreatedCount).HasColumnName("created_count");
        b.Property(x => x.ErrorCount).HasColumnName("error_count");
        b.HasIndex(x => x.ImportCode).IsUnique().HasDatabaseName("area_import_import_code_key");
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ImportedBy)
            .HasConstraintName("area_import_imported_by_fkey").OnDelete(DeleteBehavior.Restrict);
    }
}
