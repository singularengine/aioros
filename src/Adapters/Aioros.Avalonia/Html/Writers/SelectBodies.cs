using System.Collections.Immutable;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html.Writers;

/// <summary>
/// The options of a <c>ComboBox</c> whose items draw more than a text (an item template with a shape and two texts, an
/// item holding a panel), written as their item containers draw them: each option holds what its item's content
/// presenter shows, and the closed select shows the chosen option's content through the customizable select's
/// <c>&lt;selectedcontent&gt;</c>, as Avalonia's <c>ComboBox</c> shows the selected item through its
/// <c>SelectionBoxItemTemplate</c>, the item template by default (ITEMS-385).
/// </summary>
internal static class SelectBodies
{
    private const string Button = "sb";

    /// <summary>
    /// Whether the combo's items show more than their text, so their options hold what their containers draw: an item
    /// template that is not one text of its item or of a member (which the option's label is), or an item holding a
    /// control other than a text.
    /// </summary>
    public static bool Drawn(ComboBox combo, string? shown) =>
        shown is null
        && combo.DisplayMemberBinding is null
        && (combo.Items.FirstOrDefault(static item => item is not (null or Control)) is { } first && Template(combo, first) is { } template
            ? !ItsText(template.Build(first))
            : combo.ItemTemplate is null && combo.Items.Any(static item => item is ComboBoxItem { Content: Control and not TextBlock }));

    /// <summary>
    /// The template an item of the combo is drawn with, as its container's content presenter finds it: the item template,
    /// or else the first data template up the logical tree and in the application that matches the item
    /// (<c>DataTemplateExtensions.FindDataTemplate</c>, ITEMS-388); nothing when the item shows its own text.
    /// </summary>
    public static IDataTemplate? Template(ComboBox combo, object item) => combo.ItemTemplate ?? combo.FindDataTemplate(item);

    /// <summary>A plan's bound items find one data template, or the plan cannot tell which another model's items find.</summary>
    public static void RequireOneTemplate(HtmlContext context, ComboBox combo, string? items)
    {
        if (items is not null && combo.ItemTemplate is null && Templating.TypedItems.Templates(combo).Count > 1)
        {
            context.Plan.Fail("a ComboBox whose items take one of several data templates by their type");
        }
    }

    private static bool ItsText(Control? built) =>
        built is TextBlock { Inlines: null or { Count: 0 } } text
        && LocalBindings.Of(text, TextBlock.TextProperty) is { } binding
        && BindingFormats.Converter(binding) is null
        && BindingFormats.StringFormat(binding) is null
        && binding is global::Avalonia.IDescription { Description: null or "" or "." };

    /// <summary>The closed select's button, showing the chosen option's content; nothing when the options show their labels.</summary>
    public static string Selected(HtmlContext context, bool drawn)
    {
        if (!drawn)
        {
            return string.Empty;
        }

        context.Sheet.AddRule(Button, $"@supports (appearance:base-select){{.{Button}{{display:flex;align-items:center;min-width:0;padding:0;border:0;background:none;color:inherit;font:inherit;overflow:hidden}}.{Button} selectedcontent{{display:contents}}}}\n");
        return $"<button class=\"{Button}\"><selectedcontent></selectedcontent></button>";
    }

    /// <summary>Lays the lent list out with its items panel built again, as realizing its items replaces the panel (<see cref="ItemParts.Containers"/>).</summary>
    private static void Lay(Control surface)
    {
        ThemeLooks.ExpandTemplates(surface);
        foreach (var presenter in surface.GetVisualDescendants().OfType<ItemsPresenter>())
        {
            presenter.ApplyTemplate();
        }

        Probes.Settle(surface);
    }

    /// <summary>
    /// The options' bodies, written from the containers the combo's list realizes once it is lent to the page as its
    /// open popup shows it: the planned item's body for a bound list, one per item otherwise; none when the list does not
    /// realize them or a body writes a field.
    /// </summary>
    public static ImmutableArray<ImmutableArray<IPlanNode>> Of(HtmlContext context, ComboBox combo)
    {
        ThemeLooks.ExpandTemplates(combo);
        var bodies = ImmutableArray<ImmutableArray<IPlanNode>>.Empty;
        void Write(Control? surface)
        {
            if (surface is null)
            {
                return;
            }

            Lay(surface);
            _ = ItemParts.Containers(combo);
            Lay(surface);
            var containers = ItemParts.Containers(combo);
            if (containers.Count != combo.ItemCount || containers.Count == 0)
            {
                return;
            }

            var planned = context.Plan.Planning && context.Plan.BoundPath(combo, ItemsControl.ItemsSourceProperty) is not null;
            var written = ImmutableArray.CreateRange((planned ? containers.Take(1) : containers).Select(container =>
            {
                context.Plan.Begin(planned ? container.DataContext : context.Plan.Scope);
                ItemParts.Content(context, ItemParts.Presenter(container, "PART_ContentPresenter"), ParentKind.Row, looked: true);
                return context.Plan.End();
            }));
            bodies = written.Any(PlanScan.HasFields) ? [] : written;
        }

        if (combo.GetVisualDescendants().OfType<Popup>().FirstOrDefault() is not { Child: { } child } host)
        {
            return bodies;
        }

        if (child.IsAttachedToVisualTree())
        {
            Write(child);
            return bodies;
        }

        host.SetCurrentValue(Popup.ChildProperty, null);
        try
        {
            Probes.With(combo, child, Write);
        }
        finally
        {
            host.SetCurrentValue(Popup.ChildProperty, child);
        }

        return bodies;
    }
}
