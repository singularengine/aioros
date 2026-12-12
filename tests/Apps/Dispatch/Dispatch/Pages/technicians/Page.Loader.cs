using Aioros.Pages;
using Dispatch.Data;
using Dispatch.Modules.Technicians;

namespace Dispatch.Pages.Technicians;

public sealed class TechniciansLoader(ITechnicianSource source)
{
    public async Task<LoaderResult<TechniciansData>> LoadAsync(CancellationToken cancellationToken) =>
        LoaderResult.With(new TechniciansData(await source.ListAsync(cancellationToken), await source.ShiftsAsync(cancellationToken)), "Technicians · Dispatch");
}
