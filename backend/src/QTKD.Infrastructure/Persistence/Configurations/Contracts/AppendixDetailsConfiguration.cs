using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Domain.Contracts;
using QTKD.Domain.Identity;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Infrastructure.Persistence.Configurations.Contracts;

public sealed class AppendixDetailsConfiguration : IEntityTypeConfiguration<AppendixDetails>
{
    public void Configure(EntityTypeBuilder<AppendixDetails> b)
    {
        b.ToTable("contract_appendix_detail");
        b.HasKey(x => x.ContractId).HasName("contract_appendix_detail_pkey");
        b.Property(x => x.ContractId).HasColumnName("contract_id");
        b.Property(x => x.CreatedBy).HasColumnName("created_by");
        b.Property(x => x.AdjustmentTypes).HasColumnName("adjustment_types").HasColumnType("jsonb");
        b.Property(x => x.EffectiveFrom).HasColumnName("effective_from");
        b.Property(x => x.ApplicableUntil).HasColumnName("applicable_until");
        b.Property(x => x.OriginalEndDate).HasColumnName("original_end_date");
        b.Property(x => x.NewContractEndDate).HasColumnName("new_contract_end_date");
        b.Property(x => x.ServiceChanges).HasColumnName("service_changes").HasColumnType("jsonb");
        b.Property(x => x.TermsBefore).HasColumnName("terms_before");
        b.Property(x => x.TermsAfter).HasColumnName("terms_after");
        b.Property(x => x.OtherName).HasColumnName("other_name");
        b.Property(x => x.OtherBefore).HasColumnName("other_before");
        b.Property(x => x.OtherAfter).HasColumnName("other_after");
        b.Property(x => x.Reason).HasColumnName("reason");
        b.HasOne<Contract>().WithOne().HasForeignKey<AppendixDetails>(x => x.ContractId)
            .HasConstraintName("contract_appendix_detail_contract_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CreatedBy)
            .HasConstraintName("contract_appendix_detail_created_by_fkey").OnDelete(DeleteBehavior.Restrict);
    }
}
