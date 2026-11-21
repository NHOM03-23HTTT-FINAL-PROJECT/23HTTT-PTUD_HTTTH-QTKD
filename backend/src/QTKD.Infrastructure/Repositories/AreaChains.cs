using Microsoft.EntityFrameworkCore;
using QTKD.Domain.Entities;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

internal static class AreaChains
{
    /// <summary>
    /// Share-locks an area and all of its ancestors, ordered by area_id, and returns them (empty if the code does not
    /// exist). The chain is read first, then locked in one statement and re-read from the locked rows; if a parent
    /// changed in between, it starts again.
    /// </summary>
    public static async Task<List<Area>> LockAsync(QtkdDbContext db, string code, CancellationToken ct)
    {
        while (true)
        {
            var ids = await ChainIds(db, code, ct);
            var locked = await db.Set<Area>().AsNoTracking().Where(a => ids.Contains(a.AreaId))
                .OrderBy(a => a.AreaId).ForShare().ToListAsync(ct);
            if (Walk(locked, code) is { } chain && chain.SetEquals(ids)) return locked;
        }
    }

    private static async Task<List<Guid>> ChainIds(QtkdDbContext db, string code, CancellationToken ct)
    {
        var ids = new List<Guid>();
        var current = await db.Set<Area>().AsNoTracking().Where(a => a.AreaCode == code)
            .Select(a => new { a.AreaId, a.ParentAreaId }).SingleOrDefaultAsync(ct);
        while (current is not null && !ids.Contains(current.AreaId))
        {
            ids.Add(current.AreaId);
            current = current.ParentAreaId is not { } parent ? null
                : await db.Set<Area>().AsNoTracking().Where(a => a.AreaId == parent)
                    .Select(a => new { a.AreaId, a.ParentAreaId }).SingleOrDefaultAsync(ct);
        }
        return ids;
    }

    /// <summary>Ids from the area up to its root, or null when a locked row points at a parent that was not locked.</summary>
    private static HashSet<Guid>? Walk(IReadOnlyCollection<Area> areas, string code)
    {
        var byId = areas.ToDictionary(a => a.AreaId);
        var seen = new HashSet<Guid>();
        var area = areas.SingleOrDefault(a => a.AreaCode == code);
        while (area is not null && seen.Add(area.AreaId))
        {
            if (area.ParentAreaId is not { } parent) return seen;
            if (!byId.TryGetValue(parent, out area)) return null;
        }
        return seen;
    }
}
