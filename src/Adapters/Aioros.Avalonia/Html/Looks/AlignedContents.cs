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
    private readonly Dictionary<Control, (global::Avalonia.Thickness Margin, global::Avalonia.Layout.HorizontalAlignment Across, global::Avalonia.Layout.VerticalAlignment Down)> _grown = [];

    /// <summary>Marks a content its presenter aligns without stretching it.</summary>
    public void Add(Control? content)
    {
        if (content is not null)
        {
            _contents.Add(content);
        }
    }

    /// <summary>
    /// Marks a content a presenter with a margin aligns without stretching it: <c>ContentPresenter.ArrangeOverride</c>
    /// arranges it at the smaller of its slot and the presenter's own desired size, which counts the presenter's margin
    /// (<c>Layoutable.MeasureCore</c>), so the content is that margin wider when it is aligned across, or taller when it
    /// is aligned down, than it wants, in whole pixels, never more than its slot. Negative margins on the sides its
    /// alignment leaves open give the extra back, so its parent measures the content at its own size, as the presenter's
    /// desired size counts the margin once.
    /// </summary>
    public void Grow(Control? content, global::Avalonia.Thickness margin, global::Avalonia.Layout.HorizontalAlignment across, global::Avalonia.Layout.VerticalAlignment down)
    {
        if (content is not null && margin != default)
        {
            _grown[content] = (margin, across, down);
        }
    }

    /// <summary>The bounds of a marked content that has no width of its own: at most its slot and its maximum, and no minimum of its content's length; nothing otherwise.</summary>
    public string Of(Control control) =>
        (!_contents.Contains(control) || !double.IsNaN(control.Width)
            ? string.Empty
            : (double.IsInfinity(control.MaxWidth) ? $"max-width:{BoxStyles.Slot(control)};" : $"max-width:min({CssValues.Px(control.MaxWidth)},{BoxStyles.Slot(control)});")
              + (control.MinWidth > 0 ? string.Empty : "min-width:0;"))
        + Grown(control);

    private string Grown(Control control)
    {
        if (!_grown.TryGetValue(control, out var grown) || BoundStyles.Margin(control))
        {
            return string.Empty;
        }

        var (margin, across, down) = grown;
        var wide = margin.Left + margin.Right;
        var tall = margin.Top + margin.Bottom;
        var style = new System.Text.StringBuilder();
        if (wide > 0 && across != global::Avalonia.Layout.HorizontalAlignment.Stretch && double.IsNaN(control.Width) && control.Margin.Left == 0 && control.Margin.Right == 0)
        {
            style.Append(System.Globalization.CultureInfo.InvariantCulture, $"width:calc-size(auto,round(up,size + {CssValues.Px(wide)},1px));max-width:100%;");
            style.Append(across switch
            {
                global::Avalonia.Layout.HorizontalAlignment.Left => $"margin-inline-end:{CssValues.Px(-wide)};",
                global::Avalonia.Layout.HorizontalAlignment.Right => $"margin-inline-start:{CssValues.Px(-wide)};",
                _ => $"margin-inline:{CssValues.Px(-wide / 2)};",
            });
        }

        if (tall > 0 && down != global::Avalonia.Layout.VerticalAlignment.Stretch && double.IsNaN(control.Height) && control.Margin.Top == 0 && control.Margin.Bottom == 0)
        {
            style.Append(System.Globalization.CultureInfo.InvariantCulture, $"height:calc-size(auto,round(up,size + {CssValues.Px(tall)},1px));max-height:100%;");
            style.Append(down switch
            {
                global::Avalonia.Layout.VerticalAlignment.Top => $"margin-bottom:{CssValues.Px(-tall)};",
                global::Avalonia.Layout.VerticalAlignment.Bottom => $"margin-top:{CssValues.Px(-tall)};",
                _ => $"margin-block:{CssValues.Px(-tall / 2)};",
            });
        }

        return style.ToString();
    }
}
