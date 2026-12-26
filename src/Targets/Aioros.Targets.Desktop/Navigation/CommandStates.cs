using System.Collections.Immutable;
using Aioros.Pages;
using Aioros.Runtime.Rendering;

namespace Aioros.Targets.Desktop.Navigation;

/// <summary>
/// The state the shown page's commands set, carried across a command's revalidation onto the models it creates again (a
/// loader's model that takes no new data), as the web carries it across a post and as a desktop Avalonia app keeps its one
/// view model (DESKTOP-158); a model the revalidation keeps holds its state in memory, so its members are never read (DESKTOP-110).
/// </summary>
internal sealed class CommandStates
{
    private KeptStates? _kept;

    /// <summary>Follows the kept members of the page shown with <paramref name="models"/>, with the values its loaders gave them; nothing without a page.</summary>
    public void Follow(PageDefinition? page, ImmutableArray<object?> models) =>
        _kept = page is null ? null : KeptStates.Follow(page with { Kept = [.. page.Kept.Where(member => Recreated(page, member.Slot))] }, models, page.Route);

    /// <summary>Carries what the command left in <paramref name="ran"/> onto <paramref name="fresh"/>, the models its revalidation created.</summary>
    public void Carry(ImmutableArray<object?> ran, ImmutableArray<object?> fresh)
    {
        _kept?.Carry(ran, fresh);
        _kept?.Replay(fresh);
    }

    private static bool Recreated(PageDefinition page, int slot) =>
        (slot < page.Layouts.Length ? page.Layouts[slot].Loader : slot == page.Layouts.Length ? page.Loader : null) is { Receive: null };
}
