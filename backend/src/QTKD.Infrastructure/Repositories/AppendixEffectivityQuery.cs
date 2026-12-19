using Microsoft.EntityFrameworkCore;
using QTKD.Domain.Contracts;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Infrastructure.Repositories;

internal static class AppendixEffectivityQuery
{
    internal static IQueryable<Row> Read(QtkdDbContext db) =>
        from contract in db.Contracts.AsNoTracking()
        join details in db.Set<AppendixDetails>().AsNoTracking() on contract.ContractId equals details.ContractId
        where contract.DocumentType == ContractDocumentType.Appendix
        select new Row
        {
            Contract = contract,
            Details = details,
            Signed = contract.Status == ContractStatus.Signed || contract.Status == ContractStatus.Active ||
                db.Set<SigningSession>().Any(s => s.ContractId == contract.ContractId && s.Status == SigningStatus.Succeeded) ||
                db.Set<AuditLog>().Any(a => a.EntityType == "Contract" && a.EntityId == contract.ContractId && a.Action == "CONTRACT_EXPIRED" &&
                    (a.StatusBefore == "Signed" || a.StatusBefore == "Active"))
        };

    internal sealed class Row
    {
        public required Contract Contract { get; init; }
        public required AppendixDetails Details { get; init; }
        public bool Signed { get; init; }
    }
}
