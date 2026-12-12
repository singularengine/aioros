namespace Dispatch;

public sealed class PrecompileUrls : Aioros.Pages.IPrecompileSource
{
    public IAsyncEnumerable<string> UrlsAsync(CancellationToken cancellationToken) => new[] { "/orders/1001" }.ToAsyncEnumerable();
}
