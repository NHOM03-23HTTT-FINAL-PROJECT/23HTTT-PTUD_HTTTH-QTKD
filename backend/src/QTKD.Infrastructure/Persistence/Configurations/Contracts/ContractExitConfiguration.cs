using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;

namespace QTKD.Infrastructure.Persistence.Configurations.Contracts;

public sealed class ContractExitConfiguration : IEntityTypeConfiguration<ContractExitCase>
{
    public void Configure(EntityTypeBuilder<ContractExitCase> b)
    {
        b.ToTable("contract_exit");
        b.HasKey(x => x.Id).HasName("contract_exit_pkey");
        b.Property(x => x.Id).HasColumnName("case_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(40);
        b.Property(x => x.ContractId).HasColumnName("contract_id");
        b.Property(x => x.OwnerId).HasColumnName("owner_id");
        b.Property(x => x.Kind).HasColumnName("kind").HasMaxLength(20);
        b.Property(x => x.Title).HasColumnName("title").HasMaxLength(500);
        b.Property(x => x.RequestingParty).HasColumnName("requesting_party").HasMaxLength(20);
        b.Property(x => x.RequestedOn).HasColumnName("requested_on");
        b.Property(x => x.EffectiveOn).HasColumnName("effective_on");
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(4000);
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20);
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.Negotiations).HasColumnName("negotiations").HasColumnType("jsonb");
        b.Property(x => x.DocumentId).HasColumnName("document_id");
        b.HasIndex(x => x.DocumentId).IsUnique().HasDatabaseName("contract_exit_document_id_key");
        b.HasIndex(x => x.Code).IsUnique().HasDatabaseName("contract_exit_code_key");
        b.HasIndex(x => x.ContractId).HasDatabaseName("contract_exit_contract_idx");
        b.HasIndex(x => x.OwnerId).HasDatabaseName("contract_exit_owner_idx");
        b.HasOne<Contract>().WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("contract_exit_contract_fk");
        b.HasOne<Contract>().WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("contract_exit_document_fk");
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("contract_exit_owner_fk");
        b.HasMany(x => x.Tasks).WithOne().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("contract_exit_task_case_fk");
        b.HasMany(x => x.Files).WithOne().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("contract_exit_file_case_fk");
    }
}

public sealed class ContractExitTaskConfiguration : IEntityTypeConfiguration<ContractExitTask>
{
    public void Configure(EntityTypeBuilder<ContractExitTask> b)
    {
        b.ToTable("contract_exit_task");
        b.HasKey(x => new { x.CaseId, x.Stage }).HasName("contract_exit_task_pkey");
        b.Property(x => x.CaseId).HasColumnName("case_id");
        b.Property(x => x.Stage).HasColumnName("stage").HasMaxLength(20);
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(24);
        b.Property(x => x.AssigneeId).HasColumnName("assignee_id");
        b.Property(x => x.Result).HasColumnName("result").HasColumnType("jsonb");
        b.Property(x => x.Note).HasColumnName("note").HasMaxLength(4000);
        b.Property(x => x.ConfirmedAt).HasColumnName("confirmed_at");
        b.Property(x => x.SourceVersion).HasColumnName("source_version").HasMaxLength(128);
        b.Property(x => x.History).HasColumnName("history").HasColumnType("jsonb");
        b.HasIndex(x => x.AssigneeId).HasDatabaseName("contract_exit_task_assignee_idx");
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.AssigneeId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("contract_exit_task_assignee_fk");
    }
}

public sealed class ContractExitFileConfiguration : IEntityTypeConfiguration<ContractExitFile>
{
    public void Configure(EntityTypeBuilder<ContractExitFile> b)
    {
        b.ToTable("contract_exit_file");
        b.HasKey(x => x.Id).HasName("contract_exit_file_pkey");
        b.Property(x => x.Id).HasColumnName("file_id").ValueGeneratedNever();
        b.Property(x => x.CaseId).HasColumnName("case_id");
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(255);
        b.Property(x => x.Size).HasColumnName("size");
        b.Property(x => x.StorageKey).HasColumnName("storage_key");
        b.Property(x => x.UploadedBy).HasColumnName("uploaded_by");
        b.HasIndex(x => x.CaseId).HasDatabaseName("contract_exit_file_case_idx");
        b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UploadedBy).OnDelete(DeleteBehavior.Restrict).HasConstraintName("contract_exit_file_uploader_fk");
    }
}
