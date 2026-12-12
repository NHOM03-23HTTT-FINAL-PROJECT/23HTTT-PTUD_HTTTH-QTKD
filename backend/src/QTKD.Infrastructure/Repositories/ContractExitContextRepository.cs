using Microsoft.EntityFrameworkCore;
using QTKD.Application.Features.ContractExits;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

public sealed class ContractExitContextRepository(QtkdDbContext db) : IContractExitContext
{
    public async Task<object> GetAsync(ContractExitCase request, IReadOnlyCollection<string> stages, CancellationToken ct)
    {
        var contract = await db.Contracts.AsNoTracking().Where(c => c.ContractId == request.ContractId)
            .Select(c => new { code = c.ContractCode, c.Title, status = c.Status.ToString(), c.StartDate, c.EndDate, c.ContractValue, c.PaymentTerms })
            .SingleAsync(ct);
        var appendices = await (from document in db.Contracts.AsNoTracking()
                                join detail in db.Set<AppendixDetails>().AsNoTracking() on document.ContractId equals detail.ContractId into details
                                from detail in details.DefaultIfEmpty()
                                where document.ParentContractId == request.ContractId && document.DocumentType == ContractDocumentType.Appendix &&
                                    (document.Status == ContractStatus.Signed || document.Status == ContractStatus.Active || document.Status == ContractStatus.Expired)
                                orderby document.CreatedAt
                                select new { code = document.ContractCode, document.Title, status = document.Status.ToString(),
                                    effectiveFrom = (DateOnly?)detail.EffectiveFrom, applicableUntil = detail.ApplicableUntil,
                                    adjustmentTypes = detail.AdjustmentTypes, newContractEndDate = detail.NewContractEndDate, reason = detail.Reason }).ToListAsync(ct);
        var documents = Documents(request.ContractId);
        var attachments = await (from file in db.Set<Attachment>().AsNoTracking()
                                 join document in db.Contracts.AsNoTracking() on file.ContractId equals (Guid?)document.ContractId
                                 where documents.Contains(document.ContractId)
                                 orderby file.UploadedAt
                                 select new { id = file.AttachmentId, name = file.FileName, size = file.FileSize, file.UploadedAt, source = document.ContractCode })
            .ToListAsync(ct);
        var finance = stages.Contains("operations") || stages.Contains("accounting");
        var priceLists = finance ? await db.Set<PriceList>().AsNoTracking().Where(p => p.ContractId == request.ContractId &&
                (p.Status == PriceListStatus.Approved || p.Status == PriceListStatus.Effective || p.Status == PriceListStatus.Expired))
            .OrderBy(p => p.EffectiveFrom).ThenBy(p => p.VersionNo)
            .Select(p => new { code = p.PriceListCode, p.VersionNo, status = p.Status.ToString(), p.EffectiveFrom, p.EffectiveTo,
                lines = (from line in db.Set<PriceListLine>() join service in db.Services on line.ServiceId equals service.ServiceId
                         from area in db.Areas.Where(a => a.AreaId == line.AreaId).DefaultIfEmpty()
                         where line.PriceListId == p.PriceListId orderby service.ServiceName
                         select new { service = service.ServiceName, area = area == null ? null : area.AreaName, line.Unit, line.UnitPrice, line.TaxRate }).ToList() })
            .ToListAsync(ct) : null;
        var volumePeriods = finance ? await db.Set<VolumePeriod>().AsNoTracking().Where(p => p.ContractId == request.ContractId && (p.Status == VolumeStatus.Confirmed || p.Status == VolumeStatus.Locked))
            .OrderBy(p => p.BillingPeriod)
            .Select(p => new { id = p.VolumePeriodId, p.BillingPeriod, status = p.Status.ToString(), lineCount = db.Set<VolumeLine>().Count(l => l.VolumePeriodId == p.VolumePeriodId),
                lines = (from line in db.Set<VolumeLine>() join service in db.Services on line.ServiceId equals service.ServiceId
                         where line.VolumePeriodId == p.VolumePeriodId
                         group line by new { service.ServiceName, line.AreaNameSnapshot, line.Unit } into g
                         orderby g.Key.ServiceName
                         select new { service = g.Key.ServiceName, area = g.Key.AreaNameSnapshot, unit = g.Key.Unit, quantity = g.Sum(x => x.Quantity) }).ToList() })
            .ToListAsync(ct) : null;
        var statements = stages.Contains("accounting") ? await db.Set<PaymentStatement>().AsNoTracking().Where(p => p.ContractId == request.ContractId &&
                (p.Status == PaymentStatus.Approved || p.Status == PaymentStatus.Signing || p.Status == PaymentStatus.Signed || p.Status == PaymentStatus.Issued))
            .OrderBy(p => p.BillingPeriod)
            .Select(p => new { id = p.StatementId, p.BillingPeriod, status = p.Status.ToString(), p.Subtotal, p.TaxAmount, p.TotalAmount, revision = p.OriginalStatementId != null,
                lines = (from line in db.Set<PaymentStatementLine>() join price in db.Set<PriceListLine>() on line.PriceListLineId equals price.LineId
                         join service in db.Services on price.ServiceId equals service.ServiceId
                         where line.StatementId == p.StatementId orderby service.ServiceName
                         select new { service = service.ServiceName, line.Quantity, line.UnitPrice, line.Amount }).ToList() })
            .ToListAsync(ct) : null;
        return new { contract, appendices, attachments, priceLists, volumePeriods, statements };
    }

    public Task<FileMetadata?> FileAsync(ContractExitCase request, Guid id, CancellationToken ct)
    {
        var documents = Documents(request.ContractId);
        return db.Set<Attachment>().AsNoTracking()
            .Where(file => file.AttachmentId == id && file.ContractId != null && documents.Contains(file.ContractId.Value))
            .Select(file => new FileMetadata(file.AttachmentId, file.FileName, file.FileSize, file.ContentType, file.FilePath))
            .SingleOrDefaultAsync(ct);
    }

    private IQueryable<Guid> Documents(Guid contractId) => db.Contracts.AsNoTracking()
        .Where(c => c.ContractId == contractId || c.ParentContractId == contractId && c.DocumentType == ContractDocumentType.Appendix &&
            (c.Status == ContractStatus.Signed || c.Status == ContractStatus.Active || c.Status == ContractStatus.Expired))
        .Select(c => c.ContractId);
}
