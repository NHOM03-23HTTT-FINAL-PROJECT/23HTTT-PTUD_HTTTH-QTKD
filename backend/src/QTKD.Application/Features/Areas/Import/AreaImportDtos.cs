namespace QTKD.Application.Features.Areas.Import;

/// <summary>One data row of the file: Level is the projected level when the parent is known.</summary>
public sealed record AreaImportRowResult(int Row, string Code, string Name, string? ParentCode, int? Level, bool Valid, string? Note);

public sealed record AreaImportCheckDto(string FileName, int Total, int ValidCount, int ErrorCount, IReadOnlyList<AreaImportRowResult> Rows);

public sealed record AreaImportResultDto(string ImportCode, string FileName, DateTime ImportedAt, string ImportedBy,
    int CreatedCount, int ErrorCount, IReadOnlyList<AreaImportRowResult> Rows);

public sealed record AreaImportFile(string FileName, string ContentType, byte[] Content);
