using Aioros.Pages;
using Dispatch.Data;

namespace Dispatch.Pages.Reports;

public sealed class ReportsLoader(IReportSource source)
{
    public async Task<LoaderResult<IReadOnlyList<ReportRow>>> LoadAsync(CancellationToken cancellationToken) =>
        LoaderResult.With(await source.RowsAsync(cancellationToken), "Reports · Dispatch");
}
