using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;

namespace QTKD.Infrastructure.Persistence.Configurations.Contracts;

public sealed class DocumentDraftConfiguration : IEntityTypeConfiguration<DocumentDraft>
{
    public void Configure(EntityTypeBuilder<DocumentDraft> b)
    {
        b.ToTable("document_draft");
        b.HasKey(x => new { x.UserId, x.FormKey }).HasName("document_draft_pkey");
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.FormKey).HasColumnName("form_key").HasMaxLength(150);
        b.Property(x => x.BaseVersion).HasColumnName("base_version");
        b.Property(x => x.Version).HasColumnName("version");
        b.Property(x => x.SavedAt).HasColumnName("saved_at");
        b.Property(x => x.Content).HasColumnName("content").HasColumnType("jsonb");
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UserId)
            .HasConstraintName("document_draft_user_id_fkey").OnDelete(DeleteBehavior.Cascade);
    }
}
