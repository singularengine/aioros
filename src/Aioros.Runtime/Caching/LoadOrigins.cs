namespace Aioros.Runtime.Caching;

/// <summary>
/// The page whose data load runs in the caller's flow: its loaders, the view models it creates or hands new data
/// (<c>Receive</c>), and what they start without awaiting. An invalidation made there never wakes a live page
/// (<see cref="DataVersions"/>): the refresh it wakes would load the page again, and invalidate again, without end, as
/// React refuses an update during render past its nested update limit and Next.js refuses <c>revalidateTag</c> during
/// render.
/// </summary>
public static class LoadOrigins
{
    private static readonly AsyncLocal<string?> Loading = new();

    /// <summary>The route of the page loading in this flow, if one is.</summary>
    public static string? Current => Loading.Value;

    /// <summary>Marks the flow as the load of <paramref name="route"/>; the mark ends with the async method that set it, and lives on in what it starts.</summary>
    public static void Enter(string? route) => Loading.Value = route;
}
