using QTKD.Domain.Entities;

namespace QTKD.Application.Common.Interfaces;

/// <summary>Reads and writes the area import spreadsheet (template, rows, result report).</summary>
public interface IAreaImportWorkbook
{
    byte[] Template(IReadOnlyList<AreaImportType> types);

    /// <summary>Rows of the Khu vực sheet as text; throws IMPORT_INVALID_FILE or IMPORT_UNREADABLE.</summary>
    IReadOnlyList<AreaImportRow> Read(byte[] content);

    /// <summary>The original file with Kết quả and Ghi chú columns filled per row number.</summary>
    byte[] Report(byte[] content, IReadOnlyDictionary<int, (string Result, string? Note)> results);
}

public sealed record AreaImportType(string Code, string Label);

public sealed record AreaImportRow(int Row, string? Code, string? Name, string? Type, string? Parent, string? Address,
    string? AreaM2, string? Capacity, string? Description, string? Latitude = null, string? Longitude = null);

/// <summary>Looks up coordinates for an address.</summary>
public interface IAreaGeocoder
{
    /// <summary>"lat, lng" of the best match, or null when nothing is found or the lookup fails.</summary>
    Task<string?> CoordinatesAsync(string address, CancellationToken ct);
}

public interface IAreaImportRepository
{
    Task<List<Area>> AreasAsync(CancellationToken ct);
    Task<T> WithCatalogLockAsync<T>(Func<Task<T>> save, CancellationToken ct);

    /// <summary>The next NK-yyyy-NNN code for the year.</summary>
    Task<string> NextCodeAsync(int year, CancellationToken ct);

    /// <summary>Adds the areas, their audit rows and the import in one transaction; throws IMPORT_SAVE_FAILED.</summary>
    Task SaveAsync(AreaImport import, IReadOnlyList<Area> areas, IReadOnlyList<AreaAuditEntry> audits, CancellationToken ct);

    Task<AreaImport?> FindAsync(string importCode, CancellationToken ct);
}
