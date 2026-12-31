using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// Where a template's content presenter puts its content down its slot, as Avalonia arranges it: a presenter aligned
/// <c>Top</c>, <c>Center</c> or <c>Bottom</c> in its slot stands there at its content's height (Fluent's check box binds its
/// presenter's own <c>VerticalAlignment</c> to the control's <c>VerticalContentAlignment</c>), and a stretched one places its
/// content by its own <c>VerticalContentAlignment</c> (<c>ContentPresenter.ArrangeOverride</c>), a content it stretches
/// showing its text at the top (<c>Layoutable.ArrangeCore</c>). Each place is written as the CSS alignment that puts a box
/// there in a flex or grid container, <c>safe</c> so a content taller than its slot starts at the slot's top, as Avalonia
/// arranges a content no taller than its slot.
/// </summary>
internal static class ContentPlacements
{
    /// <summary>The control's own template part named <paramref name="name"/>, a presenter or a content control placing the content, never one of a part's own template (a spinner's repeat buttons name theirs alike).</summary>
    public static Control? Part(Control control, string name = "PART_ContentPresenter")
    {
        ThemeLooks.ExpandTemplates(control);
        return control.GetVisualDescendants().OfType<Control>().FirstOrDefault(part => part.Name == name && part is ContentPresenter or ContentControl && part.TemplatedParent == control);
    }

    /// <summary>Where a presenter or a content control puts its content down its slot.</summary>
    public static VerticalAlignment Down(Control part) => part.VerticalAlignment != VerticalAlignment.Stretch
        ? part.VerticalAlignment
        : part switch
        {
            ContentPresenter presenter => presenter.VerticalContentAlignment,
            ContentControl content => content.VerticalContentAlignment,
            _ => VerticalAlignment.Stretch,
        };

    /// <summary>A place as a box's alignment across a flex row or down a grid cell: a stretched content fills it, its text at the top.</summary>
    public static string Across(VerticalAlignment down) => down switch
    {
        VerticalAlignment.Top => "flex-start",
        VerticalAlignment.Center => "safe center",
        VerticalAlignment.Bottom => "safe flex-end",
        _ => "stretch",
    };

    /// <summary>A place as a text's alignment along a flex column, or across a box that holds only a text: a stretched text stands at the top.</summary>
    public static string Text(VerticalAlignment down) => down switch
    {
        VerticalAlignment.Center => "safe center",
        VerticalAlignment.Bottom => "safe flex-end",
        _ => "flex-start",
    };

    /// <summary>The alignment of the content of the part named <paramref name="name"/> across a flex row, or null when the control has no such part.</summary>
    public static string? Of(Control control, string name = "PART_ContentPresenter") =>
        Part(control, name) is { } part ? Across(Down(part)) : null;

    /// <summary>The <c>align-items</c> of a flex row holding the content of the part named <paramref name="name"/>, or <paramref name="none"/> when the control has no such part.</summary>
    public static string Items(Control control, string none, string name = "PART_ContentPresenter") =>
        Of(control, name) is { } across ? $"align-items:{across};" : none;

    /// <summary>
    /// The alignment along a flex column, as <c>align-items</c> and <c>text-align</c>, that puts a stretched presenter's
    /// content where its <c>HorizontalContentAlignment</c> does, or nothing at the start or stretched, where a text already stands.
    /// </summary>
    public static string Along(ContentPresenter presenter) => presenter.HorizontalContentAlignment switch
    {
        HorizontalAlignment.Center => "align-items:safe center;text-align:center;",
        HorizontalAlignment.Right => "align-items:safe flex-end;text-align:end;",
        _ => string.Empty,
    };
}
