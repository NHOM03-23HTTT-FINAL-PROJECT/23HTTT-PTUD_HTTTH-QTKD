using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

public sealed class AreaImportRepository(QtkdDbContext db) : IAreaImportRepository
{
    public Task<List<Area>> AreasAsync(CancellationToken ct) => db.Areas.AsNoTracking().ToListAsync(ct);

    public async Task<string> NextCodeAsync(int year, CancellationToken ct)
    {
        var prefix = $"NK-{year}-";
        var codes = await db.Set<AreaImport>().AsNoTracking().Where(i => i.ImportCode.StartsWith(prefix))
            .Select(i => i.ImportCode).ToListAsync(ct);
        var last = codes.Select(c => int.TryParse(c[prefix.Length..], out var n) ? n : 0).DefaultIfEmpty(0).Max();
        return $"{prefix}{last + 1:000}";
    }

    public async Task SaveAsync(AreaImport import, IReadOnlyList<Area> areas, IReadOnlyList<AreaAuditEntry> audits, CancellationToken ct)
    {
        db.AddRange(areas);
        db.Add(import);
        db.AddRange(audits.Select(a => new AuditLog
        {
            LogId = Guid.NewGuid(), EntityType = "Area", EntityId = a.AreaId, Action = a.Action, ActorId = a.ActorId,
            StatusBefore = a.StatusBefore, StatusAfter = a.StatusAfter, Note = a.Note, IpAddress = a.IpAddress,
        }));
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            throw new BusinessException("IMPORT_SAVE_FAILED", 409, new
            {
                message = "Không lưu được lượt nhập, chưa có khu vực nào được tạo. Vui lòng thử lại.",
            });
        }
    }

    public Task<AreaImport?> FindAsync(string importCode, CancellationToken ct) =>
        db.Set<AreaImport>().AsNoTracking().FirstOrDefaultAsync(i => i.ImportCode == importCode, ct);
}
