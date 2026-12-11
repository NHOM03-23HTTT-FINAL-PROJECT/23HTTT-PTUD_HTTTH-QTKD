using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;

namespace QTKD.Infrastructure.Persistence.Configurations.Contracts;

public sealed class RenewalProposalConfiguration : IEntityTypeConfiguration<RenewalProposal>
{
    public void Configure(EntityTypeBuilder<RenewalProposal> b)
    {
        b.ToTable("renewal_proposal");
        b.HasKey(x => x.ProposalId).HasName("renewal_proposal_pkey");
        b.Property(x => x.ProposalId).HasColumnName("proposal_id");
        b.Property(x => x.ProposalCode).HasColumnName("proposal_code").HasMaxLength(20);
        b.Property(x => x.ContractId).HasColumnName("contract_id");
        b.Property(x => x.ProposedBy).HasColumnName("proposed_by");
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20);
        b.Property(x => x.NewEndDate).HasColumnName("new_end_date");
        b.Property(x => x.AdjustPrice).HasColumnName("adjust_price");
        b.Property(x => x.AdjustTerms).HasColumnName("adjust_terms");
        b.Property(x => x.AdjustmentNote).HasColumnName("adjustment_note");
        b.Property(x => x.DiscussedOn).HasColumnName("discussed_on");
        b.Property(x => x.ContactName).HasColumnName("contact_name").HasMaxLength(200);
        b.Property(x => x.DiscussionNote).HasColumnName("discussion_note");
        b.Property(x => x.OverdueDebt).HasColumnName("overdue_debt");
        b.Property(x => x.DebtNote).HasColumnName("debt_note");
        b.Property(x => x.PaymentDueDate).HasColumnName("payment_due_date");
        b.Property(x => x.DecidedBy).HasColumnName("decided_by");
        b.Property(x => x.DecidedAt).HasColumnName("decided_at");
        b.Property(x => x.DecisionComment).HasColumnName("decision_comment");
        b.Property(x => x.CloseReason).HasColumnName("close_reason");
        b.Property(x => x.AppendixId).HasColumnName("appendix_id");
        b.Property(x => x.SubmittedAt).HasColumnName("submitted_at");
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.HasIndex(x => x.ProposalCode).IsUnique().HasDatabaseName("renewal_proposal_code_key");
        b.HasIndex(x => x.ContractId).IsUnique().HasDatabaseName("renewal_proposal_open_key")
            .HasFilter("status IN ('Draft', 'PendingDecision', 'AwaitingPayment', 'Approved')");
        b.HasOne<Contract>().WithMany().HasForeignKey(x => x.ContractId)
            .HasConstraintName("renewal_proposal_contract_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Contract>().WithMany().HasForeignKey(x => x.AppendixId)
            .HasConstraintName("renewal_proposal_appendix_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ProposedBy)
            .HasConstraintName("renewal_proposal_proposed_by_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.DecidedBy)
            .HasConstraintName("renewal_proposal_decided_by_fkey").OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ContractNonRenewalConfiguration : IEntityTypeConfiguration<ContractNonRenewal>
{
    public void Configure(EntityTypeBuilder<ContractNonRenewal> b)
    {
        b.ToTable("contract_non_renewal");
        b.HasKey(x => x.NonRenewalId).HasName("contract_non_renewal_pkey");
        b.Property(x => x.NonRenewalId).HasColumnName("non_renewal_id");
        b.Property(x => x.ContractId).HasColumnName("contract_id");
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(20);
        b.Property(x => x.NoticeDate).HasColumnName("notice_date");
        b.Property(x => x.Note).HasColumnName("note");
        b.Property(x => x.ProposalId).HasColumnName("proposal_id");
        b.Property(x => x.RecordedBy).HasColumnName("recorded_by");
        b.Property(x => x.RecordedAt).HasColumnName("recorded_at");
        b.Property(x => x.SupersededAt).HasColumnName("superseded_at");
        b.HasIndex(x => x.ContractId).IsUnique().HasDatabaseName("contract_non_renewal_current_key").HasFilter("superseded_at IS NULL");
        b.HasOne<Contract>().WithMany().HasForeignKey(x => x.ContractId)
            .HasConstraintName("contract_non_renewal_contract_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<RenewalProposal>().WithMany().HasForeignKey(x => x.ProposalId)
            .HasConstraintName("contract_non_renewal_proposal_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.RecordedBy)
            .HasConstraintName("contract_non_renewal_recorded_by_fkey").OnDelete(DeleteBehavior.Restrict);
    }
}
