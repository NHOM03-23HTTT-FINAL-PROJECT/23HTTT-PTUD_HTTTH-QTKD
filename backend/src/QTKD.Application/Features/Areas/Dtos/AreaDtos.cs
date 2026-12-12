using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Areas.Dtos;

public class CreateAreaDto
{
    public string AreaCode { get; set; } = string.Empty;
    public string AreaName { get; set; } = string.Empty;
    public string AreaType { get; set; } = string.Empty;
    public Guid? ParentAreaId { get; set; }
    /// <summary>Used when ParentAreaId is not sent.</summary>
    public string? ParentCode { get; set; }
    public string? Coordinates { get; set; }
    public decimal AreaM2 { get; set; }
    public decimal Capacity { get; set; }
    public string? TechnicalDescription { get; set; }
}

public class UpdateAreaDto
{
    /// <summary>New code; blank or unchanged keeps the current one (ARE-07).</summary>
    public string? AreaCode { get; set; }
    public string AreaName { get; set; } = string.Empty;
    public string AreaType { get; set; } = string.Empty;
    public string? Coordinates { get; set; }
    public decimal AreaM2 { get; set; }
    public decimal Capacity { get; set; }
    public string? TechnicalDescription { get; set; }
    public int RowVersion { get; set; }
    public string? Reason { get; set; }
}

public class ChangeAreaParentDto
{
    public Guid? NewParentAreaId { get; set; }
    public string? NewParentCode { get; set; }
    public int RowVersion { get; set; }
}

public class ChangeAreaStatusDto
{
    public ActiveStatus Status { get; set; }
    public string? Reason { get; set; }
    public int RowVersion { get; set; }
}

public class AreaFilterQuery
{
    public string? Keyword { get; set; }
    public ActiveStatus? Status { get; set; }
    public string? AreaType { get; set; }
    public int? Level { get; set; }
    public Guid? ParentAreaId { get; set; }
    public string? ParentCode { get; set; }
    /// <summary>True keeps only areas missing area (m²) or capacity, the "Thiếu thông tin" dashboard card.</summary>
    public bool Incomplete { get; set; }
    /// <summary>True keeps only areas assigned directly to the caller, without their sub-areas.</summary>
    public bool AssignedOnly { get; set; }
    /// <summary>"unassigned" or "expiring", judged by assignments of the caller's department.</summary>
    public string? Staffing { get; set; }
    /// <summary>Customer code, name or tax code of a contract with an item in the area.</summary>
    public string? Customer { get; set; }
    /// <summary>Code or title of a contract with an item in the area.</summary>
    public string? Contract { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class AssignStaffDto
{
    public Guid? UserId { get; set; }
    public string? StaffCode { get; set; }
    public string? Title { get; set; }
    public string? Shift { get; set; }
    public DateTime FromDate { get; set; } = DateTime.UtcNow;
    public DateTime? ToDate { get; set; }
}

public class EndStaffDto
{
    public string? Reason { get; set; }
}

public class SetServicesDto
{
    public List<Guid> ServiceIds { get; set; } = new();
    public List<string>? ServiceNames { get; set; }
}

public class AreaDto
{
    public Guid AreaId { get; set; }
    public string AreaCode { get; set; } = string.Empty;
    public string AreaName { get; set; } = string.Empty;
    public string AreaType { get; set; } = string.Empty;
    public Guid? ParentAreaId { get; set; }
    public string? ParentAreaName { get; set; }
    public string? ParentAreaCode { get; set; }
    public int Level { get; set; }
    public string HierarchyPath { get; set; } = string.Empty;
    public string? Coordinates { get; set; }
    public decimal AreaM2 { get; set; }
    public decimal Capacity { get; set; }
    public string? TechnicalDescription { get; set; }
    public ActiveStatus Status { get; set; }
    public int RowVersion { get; set; }
    /// <summary>From the AREA_CREATED audit row; null for areas loaded without one (seed, import).</summary>
    public string? CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public string? CreatedByTitle { get; set; }
    public List<AreaServiceSummaryDto> Services { get; set; } = new();
    public List<AreaAssignmentSummaryDto> Assignments { get; set; } = new();
    public List<AreaHistoryEntryDto> History { get; set; } = new();
}

public class AreaHistoryEntryDto
{
    public string Kind { get; set; } = "status";
    public string Action { get; set; } = string.Empty;
    public string By { get; set; } = string.Empty;
    public string ByTitle { get; set; } = string.Empty;
    public string At { get; set; } = string.Empty;
    public int Version { get; set; }
    public string Detail { get; set; } = string.Empty;
    public string? Reason { get; set; }
}

public class AreaServiceSummaryDto
{
    public Guid ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public bool IsMandatory { get; set; }
}

public class AreaAssignmentSummaryDto
{
    public Guid AssignmentId { get; set; }
    public Guid UserId { get; set; }
    public string StaffName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public DateTime FromDate { get; set; }
    public DateTime? ToDate { get; set; }
}

public class AreaNodeDto
{
    public Guid AreaId { get; set; }
    public string AreaCode { get; set; } = string.Empty;
    public string AreaName { get; set; } = string.Empty;
    public string AreaType { get; set; } = string.Empty;
    public int Level { get; set; }
    public string HierarchyPath { get; set; } = string.Empty;
    public decimal AreaM2 { get; set; }
    public decimal Capacity { get; set; }
    public ActiveStatus Status { get; set; }
    public List<AreaNodeDto> Children { get; set; } = new();
}

public class AreaLookupDto
{
    public Guid AreaId { get; set; }
    public string AreaCode { get; set; } = string.Empty;
    public string AreaName { get; set; } = string.Empty;
    public string AreaType { get; set; } = string.Empty;
    public int Level { get; set; }
    public string HierarchyPath { get; set; } = string.Empty;
}

public class PagedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int PageNumber { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / (PageSize > 0 ? PageSize : 1));
}

public class ServiceCatalogItemDto
{
    public Guid ServiceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Group { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
}

public class StaffCatalogItemDto
{
    public Guid UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string StaffCode { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string DefaultTitle { get; set; } = string.Empty;
}

public class AreaOperationCatalogsDto
{
    public List<ServiceCatalogItemDto> Services { get; set; } = new();
    public List<StaffCatalogItemDto> Staff { get; set; } = new();
}

public class AreaDashboardDto
{
    public int TotalAreas { get; set; }
    public int ActiveCount { get; set; }
    public int SuspendedCount { get; set; }
    public int Level1Count { get; set; }
    public List<string> Level1Names { get; set; } = new();
    public int Level2Count { get; set; }
    public int Level3Count { get; set; }
    public int IncompleteCount { get; set; }
    public List<AreaDto> IncompleteAreas { get; set; } = new();
    public List<AreaDto> UnassignedAreas { get; set; } = new();
    public List<SuspendedAreaDashboardDto> SuspendedAreas { get; set; } = new();
    public List<AreaDto> RecentAreas { get; set; } = new();
    public List<AreaNodeDto> AreaTree { get; set; } = new();
}

public class SuspendedAreaDashboardDto
{
    public AreaDto Area { get; set; } = new();
    public string? Reason { get; set; }
    public string? ChangedBy { get; set; }
    public string? ChangedAt { get; set; }
}

public record AreaPriceListQuery(string? Customer = null, string? Service = null, string? Status = null);

public class AreaPriceListDto
{
    public string Code { get; set; } = string.Empty;
    public string Customer { get; set; } = string.Empty;
    public string Contract { get; set; } = string.Empty;
    public string Services { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public string Unit { get; set; } = string.Empty;
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
    public string Status { get; set; } = "active";
}

public sealed record AreaContractQuery(bool IncludeChildren = false, string? Q = null, string? Status = null,
    string? ContractType = null, string? RenewalStatus = null, bool ExpiringOnly = false, int Page = 1, int Size = 10);

public sealed record AreaContractServiceDto(string ServiceName, string AreaCode);

public class AreaContractItemDto
{
    public string Code { get; set; } = string.Empty;
    public string Customer { get; set; } = string.Empty;
    public string? CustomerCode { get; set; }
    public string? TaxCode { get; set; }
    public string? ContractType { get; set; }
    public IReadOnlyList<AreaContractServiceDto> Services { get; set; } = [];
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? RenewalStatus { get; set; }
    public string Owner { get; set; } = string.Empty;
    /// <summary>Set only for contracts expiring soon.</summary>
    public int? DaysRemaining { get; set; }
    public bool NeedsCoordination { get; set; }
    /// <summary>The contract record itself can be opened.</summary>
    public bool CanOpen { get; set; }
}

/// <summary>The out-of-scope counts are null for the limited information level.</summary>
public sealed record AreaContractSummaryDto(int Active, int Expiring, int NeedsCoordination, int? OutOfScopeActive, int? OutOfScopeExpiring);

public class AreaReferencesDto
{
    public int PriceLists { get; set; }
    public int Contracts { get; set; }
    public int OutputPeriods { get; set; }
}

public class AreaContractsDto
{
    /// <summary>"full" or "limited".</summary>
    public string Level { get; set; } = "full";
    public AreaContractSummaryDto Summary { get; set; } = new(0, 0, 0, null, null);
    public List<AreaContractItemDto> Items { get; set; } = new();
    public int Total { get; set; }
    public int Page { get; set; } = 1;
    public int Size { get; set; } = 10;
}

/// <summary>From/To are business-calendar dates, both inclusive.</summary>
public sealed record AreaHistoryQuery(DateOnly? From = null, DateOnly? To = null, Guid? ActorId = null, string? Action = null,
    int Page = 1, int Size = 20);

public sealed record AreaHistoryExportRequest(string Format, DateOnly? From = null, DateOnly? To = null, Guid? ActorId = null,
    string? Action = null);

public sealed record AreaFieldChangeDto(string Field, string Label, string? Before, string? After);

public sealed record AreaHistoryActorDto(Guid Id, string Code, string Name);

public class AreaHistoryEventDto
{
    public string At { get; set; } = string.Empty;
    public string? ActorCode { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string ActionLabel { get; set; } = string.Empty;
    public string? StatusBefore { get; set; }
    public string? StatusAfter { get; set; }
    public List<AreaFieldChangeDto> Changes { get; set; } = [];
    /// <summary>True for rows written before the old values were recorded.</summary>
    public bool BeforeMissing { get; set; }
    public string? Detail { get; set; }
    public string? Reason { get; set; }
    /// <summary>Code of the parent area whose change reached this area.</summary>
    public string? InheritedFrom { get; set; }
}

public class AreaHistoryPageDto
{
    public int Total { get; set; }
    public int TotalUnfiltered { get; set; }
    public int Page { get; set; }
    public int Size { get; set; }
    public List<AreaHistoryActorDto> Actors { get; set; } = [];
    public List<AreaHistoryEventDto> Items { get; set; } = [];
}

public sealed record AreaReportFile(byte[] Content, string FileName, string ContentType);

/// <summary>From/To are billing periods (yyyy-MM), both inclusive; SubArea is the code of a sub-area of the area.</summary>
public sealed record AreaOutputQuery(string? From = null, string? To = null, string? Customer = null, string? Service = null,
    string? SubArea = null, bool IncludeChildren = false);

public sealed record AreaOutputExportRequest(string Format, string? From = null, string? To = null, string? Customer = null,
    string? Service = null, string? SubArea = null, bool IncludeChildren = false);

public sealed record AreaOutputTotalDto(string Unit, decimal Quantity, string Label);

public sealed record AreaOutputAreaOptionDto(string Code, string Name);

/// <summary>PeriodStatus: open, reconciled or locked.</summary>
public sealed record AreaOutputRowDto(string Period, string Customer, Guid ContractId, string Contract, string Service, decimal Quantity,
    string Unit, Guid AreaId, string AreaCode, string AreaName, string PeriodStatus);

public class AreaOutputsDto
{
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
    /// <summary>False when the viewer has no access to the output module, so contract numbers are not links.</summary>
    public bool CanOpenOutputs { get; set; }
    public List<AreaOutputTotalDto> Totals { get; set; } = [];
    public List<string> Customers { get; set; } = [];
    public List<string> Services { get; set; } = [];
    public List<AreaOutputAreaOptionDto> SubAreas { get; set; } = [];
    public List<AreaOutputRowDto> Items { get; set; } = [];
}
