namespace Aioros.Navigation;

/// <summary>Navigation by path, the way a view model asks for it most often.</summary>
public static class NavigatorExtensions
{
    /// <summary>
    /// Navigates to <paramref name="path"/>, a path of the app (<c>/issues</c>), a path relative to the current page
    /// (<c>edit</c>, <c>?page=2</c>) or an <c>http</c> or <c>https</c> URL of another site, as
    /// <see cref="INavigator.NavigateAsync"/> does with a <see cref="NavigationRequest"/> of that path.
    /// </summary>
    /// <param name="navigator">The page's navigator, taken through the view model's constructor.</param>
    /// <param name="path">Where to go.</param>
    /// <param name="cancellationToken">Cancels the navigation.</param>
    public static ValueTask GoToAsync(this INavigator navigator, string path, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(navigator);
        ArgumentNullException.ThrowIfNull(path);
        return navigator.NavigateAsync(new NavigationRequest(path), cancellationToken);
    }
}
