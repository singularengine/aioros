using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Diagnostics;

namespace Aioros.Avalonia.Html.Looks;

/// <summary>
/// A translucent control's opacity spread over what it draws, as Avalonia's Skia renderer draws it: each fill, border and
/// child multiplied by the control's opacity, with no layer between them (<c>DrawingContextImpl.PushOpacity</c>, Avalonia
/// 12.2.1 <c>src/Skia/Avalonia.Skia/DrawingContextImpl.cs:719-748</c>, a layer only with <c>SkiaOptions.UseOpacitySaveLayer</c>),
/// where CSS <c>opacity</c> dims the element as one group, its content hiding its fill. A control a style dims, whose
/// content is written as elements, keeps each look's opacity, plain fill and border color as custom properties beside
/// them (<c>--aio-o</c>, <c>--aio-f</c>, <c>--aio-bc</c>), and its <c>ao</c> class draws its fill and border dimmed and its children
/// at its opacity (LAYOUT-240). A look the custom properties cannot carry (a gradient, a shadow, a filter) keeps CSS
/// <c>opacity</c>.
/// </summary>
internal sealed class Opacities(Control owner)
{
    public const string Spread = "ao";

    public const string Bordered = "aob";

    private bool _dimmed;
    private bool _bordered;
    private bool _unsupported;

    /// <summary>The control whose looks are being marked.</summary>
    public Control Owner { get; } = owner;

    /// <summary>
    /// Whether the control's opacity can be spread: it is translucent, whatever gives it the opacity (its own value, a
    /// style, its template), neither bound nor animated, and its content is controls written as elements at full opacity.
    /// </summary>
    public static bool Spreads(Control control, IReadOnlySet<string> animated) =>
        control.Opacity < 1
        && !animated.Contains("opacity") && !BoundStyles.Opacity(control)
        && !(control.Transitions ?? []).OfType<global::Avalonia.Animation.TransitionBase>().Any(static transition => transition.Property == Visual.OpacityProperty)
        && Children(control) is { Count: > 0 } children && children.TrueForAll(static child => child.Opacity >= 1 && !Plans.LocalBindings.IsBound(child, Visual.OpacityProperty));

    /// <summary>The declarations of one of the control's looks with the custom properties its spread opacity reads beside them.</summary>
    public string Mark(string css)
    {
        var marked = new StringBuilder(css.Length + 32);
        foreach (var declaration in css.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            marked.Append(declaration).Append(';');
            var colon = declaration.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0)
            {
                continue;
            }

            var (name, value) = (declaration[..colon].Trim(), declaration[(colon + 1)..].Trim());
            switch (name)
            {
                case "opacity":
                    _dimmed |= value is not ("1" or "unset" or "initial");
                    marked.Append("--aio-o:").Append(value).Append(';');
                    break;
                case "background" or "background-color" when Plain(value):
                    marked.Append("--aio-f:").Append(value).Append(';');
                    break;
                case "border-color" when Plain(value):
                    _bordered = true;
                    marked.Append("--aio-bc:").Append(value).Append(';');
                    break;
                case var other when Unsupported(other):
                    _unsupported = true;
                    break;
            }
        }

        return marked.ToString();
    }

    /// <summary>The classes the control's element takes once its looks are marked: <c>ao</c>, with <c>aob</c> where a look gives it a border color; none when no look dims it or one cannot be spread.</summary>
    public string? Classes(StyleSheet sheet)
    {
        if (!_dimmed || _unsupported)
        {
            return null;
        }

        sheet.AddRule(Spread, Rules);
        return _bordered ? Spread + " " + Bordered : Spread;
    }

    private static List<Control> Children(Control control) => control switch
    {
        ContentControl { Content: Control content } => [content],
        Decorator { Child: { } child } => [child],
        Panel panel => [.. panel.Children],
        _ => [],
    };

    private static bool Unsupported(string name) =>
        name is "background" or "background-color" or "background-image" or "border-color" or "border" or "box-shadow" or "filter" or "backdrop-filter" or "mix-blend-mode"
        || (name.StartsWith("border-", StringComparison.Ordinal) && name.EndsWith("-color", StringComparison.Ordinal));

    private static bool Plain(string value)
    {
        var depth = 0;
        foreach (var character in value)
        {
            depth += character switch { '(' => 1, ')' => -1, _ => 0 };
            if (depth == 0 && character is ' ' or ',')
            {
                return false;
            }
        }

        return !value.Contains("gradient(", StringComparison.Ordinal) && !value.Contains("url(", StringComparison.Ordinal) && !value.Contains("var(", StringComparison.Ordinal);
    }

    private const string Content = ":not(input,[popover],dialog)";

    /// <summary>The wrappers a control's element may sit in that make no box of their own (<c>display:contents</c>): a context menu's, a hover's, a list item's, a flyout's, a tooltip's, a tree item's and a view's.</summary>
    public const string Wrappers = ":is(.ctx,.hv,.li,.mf,.tip,.tvl,.vw)";

    private const string Rules =
        "@property --aio-o{syntax:\"<number>\";inherits:false;initial-value:1}\n"
        + "@property --aio-po{syntax:\"<number>\";inherits:false;initial-value:1}\n"
        + "@property --aio-f{syntax:\"<color>\";inherits:false;initial-value:transparent}\n"
        + "@property --aio-bc{syntax:\"<color>\";inherits:false;initial-value:transparent}\n"
        + "@supports (color:rgb(from red r g b)){"
        + ".ao{--aio-po:var(--aio-o)}"
        + ".ao.ao.ao{opacity:1!important;background-color:rgb(from var(--aio-f) r g b/calc(alpha*var(--aio-o)))!important}"
        + ".aob.aob.aob{border-color:rgb(from var(--aio-bc) r g b/calc(alpha*var(--aio-o)))!important}"
        + ".ao>" + Content + ",.ao>" + Wrappers + ">" + Content + "{--aio-po:inherit;opacity:var(--aio-po)}"
        + "}\n";
}
