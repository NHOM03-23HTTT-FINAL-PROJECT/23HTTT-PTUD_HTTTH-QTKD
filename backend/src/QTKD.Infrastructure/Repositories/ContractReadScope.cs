using Microsoft.EntityFrameworkCore;
using QTKD.Domain.Contracts;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Infrastructure.Repositories;

internal static class ContractReadScope
{
    public static IQueryable<Contract> Query(QtkdDbContext db, Actor actor)
    {
        var documents = db.Contracts.AsNoTracking();
        var id = actor.Id;
        return actor.Role switch
        {
            "SalesStaff" => documents.Where(c => c.OwnerId == id),
            "SalesManager" when actor.ManagedDepartmentId is Guid department =>
                documents.Where(c => c.OwningDepartmentId == department),
            "LegalStaff" or "LegalManager" or "BoardMember" or "BoardChair" => documents.Where(c =>
                db.Set<ApprovalRound>().Any(r => r.ContractId == c.ContractId &&
                    db.Set<ApprovalStep>().Any(s => s.RoundId == r.RoundId && s.AssigneeId == id)) ||
                c.DocumentType == ContractDocumentType.Contract &&
                db.Set<ContractCancellationRequest>().Any(r => r.ContractId == c.ContractId &&
                    (r.SalesAssigneeId == id || r.BoardAssigneeId == id))),
            _ => documents.Where(c => false)
        };
    }
}
