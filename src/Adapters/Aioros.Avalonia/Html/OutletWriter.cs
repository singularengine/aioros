using Aioros.Markup;
using System.Collections.Immutable;
using Aioros.Avalonia.Controls;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.LogicalTree;

namespace Aioros.Avalonia.Html;

/// <summary>
/// Writes what a layout's outlet holds: the first outlet of a page without its own <c>main</c> as the page's
/// <c>main</c>, the innermost page between the region marks navigation sends alone, and the page's model as a scope. An
/// outlet that asks for a page transition (<see cref="Outlet.PageTransition"/>) is written as a box of its own, named for
/// the View Transitions API (<c>view-transition-name</c>) and carrying its transition as a transitioning content's is
/// written, so the navigation plays it; any other outlet writes the page straight into its layout.
/// </summary>
internal sealed class OutletWriter(HtmlContext context)
{
    /// <summary>Marks the page inside its layouts, so navigation can send the page alone when the layouts did not change.</summary>
    public const string PageOpen = PageRegion.Open;

    public const string PageClose = PageRegion.Close;

    private readonly Dictionary<Outlet, string> _named = [];

    private Outlet? _main;

    public void Write(Outlet outlet, ParentKind parent)
    {
        if (outlet.Content is not Control content)
        {
            return;
        }

        var plan = context.Plan;
        var main = (_main is null || ReferenceEquals(_main, outlet)) && !HasMain(outlet, content);
        _main = main ? outlet : _main;
        var page = !content.GetLogicalDescendants().OfType<Outlet>().Any();
        plan.Literal(main ? "<main style=\"display:contents\">" : string.Empty);
        var transition = outlet.PageTransition is { } asked ? Writers.PageWriters.Transition(asked, forward: true) : null;
        if (transition is not null)
        {
            Box(outlet, parent, transition);
            parent = ParentKind.Single;
        }

        plan.Literal(page ? PageOpen : string.Empty);
        var index = context.Models.IndexOf(content.DataContext, ReferenceEqualityComparer.Instance);
        if (!plan.Planning || index < 0)
        {
            context.Write(content, parent);
        }
        else
        {
            plan.Begin(content.DataContext);
            context.Write(content, parent);
            plan.Add(new ScopeNode(index, plan.End()));
        }

        plan.Literal(page ? PageClose : string.Empty);
        plan.Literal(transition is null ? string.Empty : "</div>");
        plan.Literal(main ? "</main>" : string.Empty);
    }

    /// <summary>
    /// Opens the outlet's box, its name unique in the page, with the rule that leaves its animation to the navigation instead
    /// of the browser's default cross-fade. The page's first outlet takes its <c>main</c> and each outlet its name once, so a
    /// container query's trace of the layout writes the same as its final write.
    /// </summary>
    private void Box(Outlet outlet, ParentKind parent, string transition)
    {
        if (!_named.TryGetValue(outlet, out var name))
        {
            _named[outlet] = name = "aioros-outlet-" + _named.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        var style = context.Box(outlet, parent).Append("view-transition-name:").Append(name).Append(';');
        context.Sheet.AddRule(name, $"::view-transition-old({name}),::view-transition-new({name}){{animation:none;mix-blend-mode:normal}}::view-transition-group({name}){{animation-duration:{Duration(transition)}ms}}\n");
        context.Plan.Literal($"<div class=\"{context.Classes(outlet, "c", style)}\" data-aioros-outlet=\"{transition}\">");
    }

    private static string Duration(string transition) =>
        transition.Split(';').Select(static part => part.Split(' ')[1]).MaxBy(static duration => double.Parse(duration, System.Globalization.CultureInfo.InvariantCulture))!;

    private static bool HasMain(Outlet outlet, Control content) =>
        outlet.GetLogicalAncestors().OfType<Control>().Concat(content.GetLogicalDescendants().OfType<Control>().Prepend(content))
            .Any(static control => Web.GetTag(control) == "main" || AutomationSemantics.Landmark(control) == "main");
}
