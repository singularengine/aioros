using Avalonia.Controls;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// The contents a content presenter aligns across its box without stretching them, each never wider than that box: Avalonia's
/// <c>ContentPresenter.ArrangeOverride</c> arranges such a content at the smaller of the box and its desired width, so a
/// trimmed text inside it trims (BUTTONS-343), where a grid or flex item that is not stretched is at least as wide as its
/// content's longest line.
/// </summary>
internal sealed class AlignedContents
{
    private readonly HashSet<Control> _contents = [];

    /// <summary>Marks a content its presenter aligns without stretching it.</summary>
    public void Add(Control? content)
    {
        if (content is not null)
        {
            _contents.Add(content);
        }
    }

    /// <summary>The bounds of a marked content that has no width of its own: at most its slot and its maximum, and no minimum of its content's length; nothing otherwise.</summary>
    public string Of(Control control) =>
        !_contents.Contains(control) || !double.IsNaN(control.Width)
            ? string.Empty
            : (double.IsInfinity(control.MaxWidth) ? $"max-width:{BoxStyles.Slot(control)};" : $"max-width:min({CssValues.Px(control.MaxWidth)},{BoxStyles.Slot(control)});")
              + (control.MinWidth > 0 ? string.Empty : "min-width:0;");
}
