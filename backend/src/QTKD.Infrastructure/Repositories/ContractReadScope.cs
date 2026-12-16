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
            // The board and the legal manager read every document; writing still needs ownership or an assignment.
            "BoardMember" or "BoardChair" or "LegalManager" => documents,
            "LegalStaff" => documents.Where(c =>
                db.Set<ApprovalRound>().Any(r => r.ContractId == c.ContractId &&
                    db.Set<ApprovalStep>().Any(s => s.RoundId == r.RoundId && s.AssigneeId == id)) ||
                c.DocumentType == ContractDocumentType.Contract &&
                db.Set<ContractCancellationRequest>().Any(r => r.ContractId == c.ContractId &&
                    (r.SalesAssigneeId == id || r.BoardAssigneeId == id))),
            // The chief accountant reads the documents signed with a price list sent to accounting.
            "AccountingManager" => documents.Where(c => db.Set<PriceList>().Any(p =>
                (p.AppendixContractId == c.ContractId || p.ContractId == c.ContractId && p.AppendixContractId == null) &&
                db.Set<MailOutbox>().Any(m => m.PriceListId == p.PriceListId && m.Purpose == "PriceListOfficial" && m.Party == "accounting" && m.State == "Sent"))),
            _ => documents.Where(c => false)
        };
    }
}
