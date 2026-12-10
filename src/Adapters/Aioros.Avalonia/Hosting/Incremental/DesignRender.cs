using Avalonia.Controls;

namespace Aioros.Avalonia.Hosting.Incremental;

/// <summary>How the engine rendered a page it keeps between development answers.</summary>
internal enum DesignRendering
{
    /// <summary>In a new window, the whole page composed, laid out and written.</summary>
    Whole,

    /// <summary>In the kept window, with the request's models and no XAML change.</summary>
    Kept,

    /// <summary>In the kept window, with the element an edit changed swapped for its new controls.</summary>
    Swapped,
}

/// <summary>
/// The last development render of a kept page: how it was rendered, the new element swapped (<c>line,column</c>), the
/// page's root, and how many controls were written for it (none when the last answer was reused as it was).
/// </summary>
internal sealed record DesignRender(DesignRendering Rendering, string? Swapped, Control Root, int Written);
