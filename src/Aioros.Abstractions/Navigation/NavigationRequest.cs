namespace Aioros.Navigation;

public sealed record NavigationRequest(string Path)
{
    /// <summary>
    /// Whether the navigation goes back to the page the visitor came from (<see cref="Pages.PageRequest.Referrer"/>), as a
    /// browser's back button does: the desktop window pops its history, and the web goes back in the browser's history
    /// when it holds that page (a redirect to it otherwise).
    /// </summary>
    public bool Back { get; init; }
}
