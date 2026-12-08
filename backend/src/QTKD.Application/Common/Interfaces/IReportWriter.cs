namespace QTKD.Application.Common.Interfaces;

public enum ReportFormat { Xlsx, Pdf }

/// <summary>A tabular report: title, header lines (area, filters, exporter, time) and one row per record.</summary>
public sealed record ReportDocument(string Title, IReadOnlyList<string> Meta, IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyList<string>> Rows);

public interface IReportWriter
{
    byte[] Write(ReportDocument document, ReportFormat format);
}
