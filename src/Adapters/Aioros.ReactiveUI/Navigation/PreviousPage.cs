using ReactiveUI;

namespace Aioros.ReactiveUI.Navigation;

/// <summary>
/// The page the visitor came from, under the page's view model on its routing states, so <c>NavigateBack</c> can execute
/// and goes back to it, as a ReactiveUI window's back stack holds the view model it came from; the page has no view model of
/// that page, so it is never shown, only gone back to.
/// </summary>
public sealed class PreviousPage(string path) : ReactiveObject, IRoutableViewModel
{
    /// <summary>The path of the page the visitor came from.</summary>
    public string Path { get; } = path;

    public string UrlPathSegment => Path;

    public IScreen HostScreen => throw new NotSupportedException("The page the visitor came from has no screen of this page: it is only gone back to.");
}
