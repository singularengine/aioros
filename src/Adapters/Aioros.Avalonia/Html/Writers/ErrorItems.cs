using System.Collections.Immutable;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Shapes;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// The item a <c>DataValidationErrors</c> error template realizes for one message when it draws more than the message's
/// text (an icon beside it, a frame around it), written as Avalonia realizes it with the message's text standing for any
/// message, so each message is written as its own item, as an <c>ItemsControl</c> realizes one per error (TEXT-106). A
/// template that shows the text alone, as Fluent's does, is written as the message's text with its look instead.
/// </summary>
internal static class ErrorItems
{
    /// <summary>
    /// The item holding the message's text, or nothing when the template shows the text alone: the container an items
    /// presenter's panel holds, around the text, that holds a shape, an image, another text or a painted box.
    /// </summary>
    public static Control? Drawn(DataValidationErrors errors, TextBlock text)
    {
        var item = text.GetVisualAncestors().TakeWhile(ancestor => !ReferenceEquals(ancestor, errors)).OfType<Control>()
            .FirstOrDefault(static ancestor => ancestor.GetVisualParent() is Panel panel && panel.GetVisualParent() is ItemsPresenter);
        return item is not null && item.GetVisualDescendants().Prepend(item).Any(part => !ReferenceEquals(part, text) && Draws(part)) ? item : null;
    }

    private static bool Draws(Visual part) => part switch
    {
        Shape or Image => true,
        TextBlock { Text.Length: > 0 } => true,
        Border border => border.Background is not null || border.BorderBrush is not null,
        Panel panel => panel.Background is not null,
        ContentPresenter presenter => presenter.Background is not null || presenter.BorderBrush is not null,
        _ => false,
    };

    /// <summary>
    /// Writes the item as Avalonia lays it out on its own, in a constant part of the plan, and gives back its nodes with
    /// the text of the message it was realized for, which each message's text then takes.
    /// </summary>
    public static ImmutableArray<IPlanNode> Write(HtmlContext context, Control item, bool probed)
    {
        if (probed)
        {
            item.Measure(Size.Infinity);
            item.Arrange(new Rect(item.DesiredSize));
        }

        context.Plan.Begin(context.Plan.Scope);
        context.Plan.WriteConstant(item, () => context.Write(item, ParentKind.Column));
        return context.Plan.End();
    }

    /// <summary>The item's nodes for a message: its realized text replaced by the message's, encoded.</summary>
    public static IEnumerable<IPlanNode> For(ImmutableArray<IPlanNode> item, string shown, string message) =>
        item.Select(node => node is LiteralNode literal ? new LiteralNode(literal.Text.Replace(CssValues.Encode(shown), CssValues.Encode(message), StringComparison.Ordinal)) : node);

    /// <summary>The item's nodes in a plan: its realized text replaced by the message the repeat stands on.</summary>
    public static IEnumerable<IPlanNode> Planned(ImmutableArray<IPlanNode> item, string shown)
    {
        var text = Slots.FormatOf("error-text");
        var marker = CssValues.Encode(shown);
        foreach (var node in item)
        {
            if (node is not LiteralNode literal || !literal.Text.Contains(marker, StringComparison.Ordinal))
            {
                yield return node;
                continue;
            }

            var parts = literal.Text.Split(marker);
            for (var index = 0; index < parts.Length; index++)
            {
                if (index > 0)
                {
                    yield return new ValueNode(Slots.Self.Getter, text.Formatter) { Source = Slots.Self.Spec, FormatSpec = text.Spec };
                }

                yield return new LiteralNode(parts[index]);
            }
        }
    }
}
