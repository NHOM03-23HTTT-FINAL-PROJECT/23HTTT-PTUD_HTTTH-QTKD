using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;

namespace QTKD.Application.Common.Interfaces;

/// <summary>
/// Data access for qtkd.area and its links (area_service, area_assignment) plus the read-only tabs of UC-ARE-13.
/// Reads that feed a write return tracked entities; the service changes them and calls <see cref="SaveAsync"/>,
/// which writes the change and its audit row in one SaveChanges (one transaction).
/// </summary>
public interface IAreaRepository
{
    /// <summary>One page ordered by level then code, with the parent loaded.</summary>
    Task<(IReadOnlyList<Area> Items, int Total)> SearchAsync(AreaSearch query, CancellationToken ct);

    /// <summary>Every area, tracked, ordered by level then code (tree, lookup, descendants).</summary>
    Task<List<Area>> ListAllAsync(CancellationToken ct);

    /// <summary>By id or code (case-insensitive), tracked, with parent, services and assignments.</summary>
    Task<Area?> FindAsync(string idOrCode, CancellationToken ct);

    Task<bool> CodeExistsAsync(string code, CancellationToken ct);

    /// <summary>Same name (case-insensitive) under the same direct parent, other than <paramref name="except"/>.</summary>
    Task<bool> NameExistsAsync(Guid? parentId, string name, Guid? except, CancellationToken ct);

    Task<IReadOnlyList<AreaUserRecord>> UsersAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    Task<IReadOnlyList<AreaUserRecord>> ActiveUsersAsync(CancellationToken ct);

    /// <summary>Any account whose username or full name is <paramref name="staffCode"/>.</summary>
    Task<AreaUserRecord?> FindUserAsync(string staffCode, CancellationToken ct);

    /// <summary>
    /// The user to assign: by id, else by username or full name. When none matches, the first account; when there is
    /// no account at all, a placeholder account is added (saved with the next <see cref="SaveAsync"/>).
    /// </summary>
    Task<AreaUserRecord> UserForAssignmentAsync(Guid? userId, string? staffCode, CancellationToken ct);

    /// <summary>An assignment of the user to the area that has not ended at <paramref name="now"/>.</summary>
    Task<AreaAssignment?> OpenAssignmentAsync(Guid areaId, Guid userId, DateTime now, CancellationToken ct);

    Task<AreaAssignment?> FindAssignmentAsync(Guid assignmentId, CancellationToken ct);

    /// <summary>The whole port service catalog, tracked.</summary>
    Task<List<Service>> ServicesAsync(CancellationToken ct);

    /// <summary>Area services with their catalog entry, as stored.</summary>
    Task<IReadOnlyList<AreaService>> AreaServicesAsync(Guid areaId, CancellationToken ct);

    void Add(Area area);
    void Add(AreaAssignment assignment);
    void Add(Service service);

    /// <summary>Makes the area's services exactly <paramref name="serviceIds"/> (removes the others, adds the missing).</summary>
    Task ReplaceServicesAsync(Guid areaId, IReadOnlyCollection<Guid> serviceIds, CancellationToken ct);

    /// <summary>Saves pending changes and, when given, the audit row in the same SaveChanges.</summary>
    Task SaveAsync(AreaAuditEntry? audit, CancellationToken ct);

    /// <summary>Audit rows of the area, oldest first, with the actor's name and role.</summary>
    Task<IReadOnlyList<AreaHistoryRecord>> HistoryAsync(Guid areaId, CancellationToken ct);

    /// <summary>Price lists with at least one line in the area, newest effective date first.</summary>
    Task<IReadOnlyList<AreaPriceListRecord>> PriceListsAsync(Guid areaId, CancellationToken ct);

    /// <summary>Contracts with at least one item in the area, latest start date first.</summary>
    Task<IReadOnlyList<AreaContractRecord>> ContractsAsync(Guid areaId, CancellationToken ct);
}

/// <summary>Validated search filter. Types holds every stored spelling of the requested area type.</summary>
public sealed record AreaSearch(string? Keyword, ActiveStatus? Status, IReadOnlyList<string>? Types, int? Level,
    Guid? ParentAreaId, string? ParentCode, int Page, int PageSize);

public sealed record AreaUserRecord(Guid UserId, string FullName, string Username, UserRole Role);

/// <summary>A new qtkd.audit_log row for entity_type 'Area'. acted_at is set by the database.</summary>
public sealed record AreaAuditEntry(Guid ActorId, string? IpAddress, Guid AreaId, string Action,
    string? StatusBefore, string? StatusAfter, string? Note);

public sealed record AreaHistoryRecord(string Action, DateTime ActedAt, string? StatusBefore, string? StatusAfter,
    string? Note, string? ActorName, UserRole? ActorRole);

/// <summary>ServiceNames joins the names of the price list's lines in this area; null when none has a catalog entry.</summary>
public sealed record AreaPriceListRecord(Guid PriceListId, int Version, DateOnly EffectiveFrom, DateOnly EffectiveTo,
    bool Effective, string? ContractTitle, string? CustomerName, string? ServiceNames);

public sealed record AreaContractRecord(string Title, string? CustomerName, DateOnly StartDate, DateOnly EndDate);
