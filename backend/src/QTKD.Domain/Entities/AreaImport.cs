namespace QTKD.Domain.Entities;

/// <summary>One committed spreadsheet import of areas, with its source file and result report.</summary>
public class AreaImport
{
    public Guid ImportId { get; set; }
    public string ImportCode { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string FileKey { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public string ReportKey { get; set; } = string.Empty;
    public long ReportSize { get; set; }
    public Guid ImportedBy { get; set; }
    public DateTime ImportedAt { get; set; }
    public int CreatedCount { get; set; }
    public int ErrorCount { get; set; }
}
