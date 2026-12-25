using Aioros.Avalonia.Plans;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// Whether another element of the page reads a named control's property (<c>#name.IsChecked</c>, <c>ElementName=name</c>):
/// on the desktop that element follows the property at once, so its field posts as it changes (ENGINE-579).
/// </summary>
internal static class ElementReaders
{
    public static bool Read(Control control, AvaloniaProperty property)
    {
        if (string.IsNullOrEmpty(control.Name) || control.TemplatedParent is not null)
        {
            return false;
        }

        var root = control.GetSelfAndLogicalAncestors().OfType<Control>().Last();
        return root.GetVisualDescendants().Concat(root.GetLogicalDescendants()).Prepend(root).OfType<StyledElement>().Distinct()
            .Any(element => !ReferenceEquals(element, control) && Reads(element, control, property));
    }

    private static bool Reads(StyledElement element, Control control, AvaloniaProperty property) =>
        AvaloniaPropertyRegistry.Instance.GetRegistered(element).Any(read =>
            LocalBindings.Of(element, read) is IDescription { Description: { } path }
            && ElementBindings.Parse(path.TrimStart('!')) is { Success: true } match && match.Groups["name"].Value == control.Name
            && match.Groups["property"].Value == property.Name && ElementBindings.Source(element, match) == control);
}
