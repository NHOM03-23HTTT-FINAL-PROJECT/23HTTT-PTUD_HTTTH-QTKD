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

namespace QTKD.Infrastructure.Persistence.Configurations.Contracts;

/// <summary>qtkd.change_request. Names follow the original DDL; CHECKs, triggers and expression indexes live in migration SQL.</summary>
public sealed class ChangeRequestConfiguration : IEntityTypeConfiguration<ChangeRequest>
{
    public void Configure(EntityTypeBuilder<ChangeRequest> b)
    {
        b.ToTable("change_request");
        b.HasKey(x => x.RequestId).HasName("change_request_pkey");
        b.Property(x => x.RequestId).HasColumnName("change_request_id").HasColumnType("uuid").HasDefaultValueSql("gen_random_uuid()");
        b.Property(x => x.RequestType).HasColumnName("request_type");
        b.Property(x => x.RecordType).HasColumnName("record_type");
        b.Property(x => x.ContractId).HasColumnName("contract_id").HasColumnType("uuid");
        b.Property(x => x.StatementId).HasColumnName("payment_statement_id").HasColumnType("uuid");
        b.Property(x => x.Reason).HasColumnName("reason").HasColumnType("text");
        b.Property(x => x.Status).HasColumnName("status").HasDefaultValue(ChangeRequestStatus.Pending);
        b.Property(x => x.RequestedBy).HasColumnName("requested_by").HasColumnType("uuid");
        b.Property(x => x.RequestedAt).HasColumnName("requested_at").HasColumnType("timestamp(6) with time zone").HasDefaultValueSql("CURRENT_TIMESTAMP");
        b.Property(x => x.ApprovedBy).HasColumnName("approved_by").HasColumnType("uuid");
        b.Property(x => x.ApproverComment).HasColumnName("approver_comment").HasColumnType("text");
        b.Property(x => x.DecidedAt).HasColumnName("decided_at").HasColumnType("timestamp(6) with time zone");
        b.Property(x => x.Description).HasColumnName("description").HasColumnType("text");
        b.Property(x => x.Source).HasColumnName("request_source").HasColumnType("character varying(30)");
        b.Property(x => x.StatementStatus).HasColumnName("statement_status");
        b.Property(x => x.LineIds).HasColumnName("line_ids").HasColumnType("uuid[]").HasDefaultValueSql("ARRAY[]::uuid[]");
        b.Property(x => x.WithdrawnReason).HasColumnName("withdrawn_reason").HasColumnType("text");
        b.Property(x => x.WithdrawnAt).HasColumnName("withdrawn_at").HasColumnType("timestamp(6) with time zone");
        b.HasIndex(x => x.ContractId).HasDatabaseName("change_request_contract_id_idx");
        b.HasIndex(x => x.StatementId).HasDatabaseName("change_request_payment_statement_id_idx");
        b.HasIndex(x => x.StatementId, "change_request_one_pending_payment_cancellation").IsUnique()
            .HasFilter("request_type = 'Cancellation' AND status = 'Pending' AND payment_statement_id IS NOT NULL");
        b.HasIndex(x => x.RequestedBy).HasDatabaseName("change_request_requested_by_idx");
        b.HasIndex(x => x.ApprovedBy).HasDatabaseName("change_request_approved_by_idx");
        b.HasOne<Contract>().WithMany().HasForeignKey(x => x.ContractId)
            .HasConstraintName("change_request_contract_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PaymentStatement>().WithMany().HasForeignKey(x => x.StatementId)
            .HasConstraintName("change_request_payment_statement_id_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.RequestedBy)
            .HasConstraintName("change_request_requested_by_fkey").OnDelete(DeleteBehavior.Restrict);
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.ApprovedBy)
            .HasConstraintName("change_request_approved_by_fkey").OnDelete(DeleteBehavior.Restrict);
    }
}
