using QTKD.Domain.Contracts;
using QTKD.Application.Features.Areas.Dtos;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;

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

    /// <summary>
    /// The area with the same name (case-insensitive) under the same direct parent, other than <paramref name="except"/>,
    /// with its parent loaded.
    /// </summary>
    Task<Area?> FindByNameAsync(Guid? parentId, string name, Guid? except, CancellationToken ct);

    Task<IReadOnlyList<AreaUserRecord>> UsersAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    Task<IReadOnlyList<AreaUserRecord>> ActiveUsersAsync(CancellationToken ct);

    /// <summary>The account with this id, else the one with exactly this username; null when neither matches.</summary>
    Task<AreaUserRecord?> FindUserAsync(Guid? userId, string? username, CancellationToken ct);

    /// <summary>An assignment of the user to the area that has not ended at <paramref name="now"/>.</summary>
    Task<AreaAssignment?> OpenAssignmentAsync(Guid areaId, Guid userId, DateTime now, CancellationToken ct);

    /// <summary>The assignment only when it belongs to <paramref name="areaId"/>.</summary>
    Task<AreaAssignment?> FindAssignmentAsync(Guid areaId, Guid assignmentId, CancellationToken ct);

    /// <summary>The whole port service catalog, tracked.</summary>
    Task<List<Service>> ServicesAsync(CancellationToken ct);

    /// <summary>Area services with their catalog entry, as stored.</summary>
    Task<IReadOnlyList<AreaService>> AreaServicesAsync(Guid areaId, CancellationToken ct);

    void Add(Area area);
    void Add(AreaAssignment assignment);

    /// <summary>Deletes an assignment that never took effect (cancelled before its start date).</summary>
    void Remove(AreaAssignment assignment);

    /// <summary>Price lists, contracts and output periods that reference the area (ARE-07 code lock).</summary>
    Task<AreaReferenceCounts> ReferencesAsync(Guid areaId, CancellationToken ct);

    /// <summary>Makes the area's services exactly <paramref name="serviceIds"/> (removes the others, adds the missing).</summary>
    Task ReplaceServicesAsync(Guid areaId, IReadOnlyCollection<Guid> serviceIds, CancellationToken ct);

    /// <summary>Stages an audit entry to be persisted with the next save.</summary>
    void AddAudit(AreaAuditEntry audit);

    /// <summary>
    /// Saves pending changes and the supplied audit entry in the same SaveChanges. If given,
    /// <paramref name="alongside"/> runs in the same transaction.
    /// </summary>
    Task SaveAsync(AreaAuditEntry? audit, CancellationToken ct, Func<Task>? alongside = null);

    /// <summary>Audit rows of the area, oldest first, with the actor's name and role.</summary>
    Task<IReadOnlyList<AreaHistoryRecord>> HistoryAsync(Guid areaId, CancellationToken ct);
    /// <summary>History of several areas in one read, each oldest first.</summary>
    Task<ILookup<Guid, AreaHistoryRecord>> HistoriesAsync(IReadOnlyCollection<Guid> areaIds, CancellationToken ct);

    /// <summary>Price lists with at least one line in the area, newest effective date first.</summary>

    /// <summary>Items of approved, signed or active contracts placed in one of <paramref name="areaIds"/>, with who must be told.</summary>
    Task<IReadOnlyList<AffectedContractItem>> AffectedContractItemsAsync(IReadOnlyCollection<Guid> areaIds, CancellationToken ct);

    /// <summary>Queues an in-app notification; it is written by the next <see cref="SaveAsync"/>.</summary>
    void AddNotification(Guid recipientId, RecordType recordType, Guid recordId, string content, string sourceEventKey);

    /// <summary>Areas the user is assigned to at <paramref name="now"/>.</summary>
    Task<IReadOnlyList<Guid>> AssignedAreaIdsAsync(Guid userId, DateTime now, CancellationToken ct);
}

/// <summary>
/// Validated search filter. Types holds every stored spelling of the requested area type; AreaIds limits the result
/// to those areas; Customer and Contract keep areas with a contract item of a matching customer or contract.
/// </summary>
public sealed record AreaSearch(string? Keyword, ActiveStatus? Status, IReadOnlyList<string>? Types, int? Level,
    Guid? ParentAreaId, string? ParentCode, int Page, int PageSize, bool Incomplete = false,
    IReadOnlyCollection<Guid>? AreaIds = null, string? Customer = null, string? Contract = null, AreaStaffing? Staffing = null);

/// <summary>Expiring keeps areas with an assignment ending within 30 days; otherwise areas with no current assignment.</summary>
public sealed record AreaStaffing(bool Expiring, Guid DepartmentId, DateTime Now);

public sealed record AreaReferenceCounts(int PriceLists, int Contracts, int OutputPeriods)
{
    public bool Any => PriceLists + Contracts + OutputPeriods > 0;
}

public sealed record AreaUserRecord(Guid UserId, string FullName, string Username, UserRole Role, UserStatus Status);

/// <summary>A new qtkd.audit_log row for entity_type 'Area'. acted_at is set by the database.</summary>
/// <remarks>ValueBefore/ValueAfter hold a JSON object of the changed fields.</remarks>
public sealed record AreaAuditEntry(Guid ActorId, string? IpAddress, Guid AreaId, string Action,
    string? StatusBefore, string? StatusAfter, string? Note, string? ValueBefore = null, string? ValueAfter = null);

public sealed record AreaHistoryRecord(string Action, DateTime ActedAt, string? StatusBefore, string? StatusAfter,
    string? Note, string? ActorName, UserRole? ActorRole, Guid? ActorId = null, string? ActorUsername = null,
    string? ValueBefore = null, string? ValueAfter = null);

public interface IAreaContractSource
{
    /// <summary>Contracts, except rejected and cancelled ones, that use any of the areas today.</summary>
    Task<IReadOnlyList<AreaLinkedContract>> LinkedAsync(Actor actor, IReadOnlyCollection<Guid> areaIds, CancellationToken ct);
}

public interface IAreaOutputSource
{
    /// <summary>Output lines recorded at any of the areas within the billing periods (yyyy-MM, inclusive).</summary>
    Task<IReadOnlyList<AreaOutputLine>> LinesAsync(IReadOnlyCollection<Guid> areaIds, string from, string to, CancellationToken ct);
}

public sealed record AreaOutputLine(string Period, VolumeStatus PeriodStatus, Guid ContractId, string ContractCode, string CustomerName, string ServiceName,
    decimal Quantity, string Unit, Guid AreaId, string AreaCode, string AreaName);

/// <summary>EndDate counts signed extensions; InScope follows the contract module's visibility.</summary>
public sealed record AreaLinkedContract(string Code, string ContractType, string Status, string CustomerCode, string CustomerName,
    string TaxCode, string OwnerName, DateOnly StartDate, DateOnly EndDate, string RenewalStatus, bool InScope,
    IReadOnlyList<AreaContractServiceDto> Services);

/// <summary>
/// One contract item in an area whose status changed. OwnerActive is false when the owner account is locked or disabled;
/// SalesManagerId is the active Sales Manager of the contract's owning department, if any.
/// </summary>
public sealed record AffectedContractItem(Guid ContractId, string ContractCode, Guid OwnerId, bool OwnerActive,
    Guid? SalesManagerId, string ServiceName, string AreaCode);
