namespace Dispatch.Data;

public enum ReportPeriod
{
    Week,
    Month,
    Quarter,
}

public enum ExportFormat
{
    Csv,
    Pdf,
    Xlsx,
}

public sealed record ReportRow(string Region, string Category, DateOnly Day, int Jobs, decimal Revenue);

public interface IReportSource
{
    Task<IReadOnlyList<ReportRow>> RowsAsync(CancellationToken cancellationToken);
}
