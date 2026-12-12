using Aioros.Pages;
using Dispatch.Data;

namespace Dispatch.Pages;

public sealed class OverviewLoader(IOverviewSource source)
{
    public async Task<LoaderResult<OverviewSnapshot>> LoadAsync(CancellationToken cancellationToken) =>
        LoaderResult.With(await source.LoadAsync(cancellationToken), "Overview · Dispatch");
}
