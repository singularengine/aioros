using System.Collections.Immutable;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace Aioros.Avalonia.Html.Templating;

/// <summary>
/// The planned item of a list that writes its own containers (a list box) whose item template is an app's template
/// selector: each template the selector holds is learned from the container of the list's first item the selector gives
/// it, or from a stand-in of the template's data type, and each item asks the rebuilt selector which one it takes, as
/// <see cref="ChosenItems"/> does for an items control (the lab's Crux, whose lead routes took the boulders' template).
/// </summary>
internal static class ChosenContainers
{
    public static ImmutableArray<IPlanNode>? Body(HtmlContext context, ItemsControl items, IReadOnlyList<Control> containers, Action<Control> write)
    {
        if (!TemplateSelectors.IsSelector(items.ItemTemplate))
        {
            return null;
        }

        var plan = context.Plan;
        var selector = items.ItemTemplate!;
        var (held, failure) = TemplateSelectors.Held(selector);
        if (failure is not null || held.IsEmpty)
        {
            plan.Fail(failure ?? $"the template selector {selector.GetType().Name} builds its controls in code for the items of a list, which a plan does not learn");
            return [];
        }

        var spec = TemplateSelectors.Spec(selector, held);
        var choose = Slots.Resolver.Chooser(spec);
        var list = containers.Select(container => container.DataContext).ToList();
        var bodies = ImmutableArray.CreateBuilder<ImmutableArray<IPlanNode>>();
        for (var index = 0; index < held.Length; index++)
        {
            var taken = list.FindIndex(item => choose(item) == index);
            if (taken >= 0)
            {
                bodies.Add(Written(context, containers[taken], write));
                continue;
            }

            if (Learned(context, items, held[index].Template, write) is not { } body)
            {
                plan.Fail(TemplateSelectors.Missing(selector, held[index].Entry));
                return [];
            }

            bodies.Add(body);
        }

        return [new SelectorNode(choose, bodies.ToImmutable()) { Selector = spec }];
    }

    private static ImmutableArray<IPlanNode>? Learned(HtmlContext context, ItemsControl items, IDataTemplate template, Action<Control> write)
    {
        if (TemplateSelectors.StandIn(template) is not { } sample)
        {
            return null;
        }

        using (LocalBindings.Override(items, ItemsControl.ItemTemplateProperty, template))
        using (var standIn = StandIns.Fill(items, sample))
        {
            return standIn is not null && items.ContainerFromIndex(0) is { } container ? Written(context, container, write) : null;
        }
    }

    private static ImmutableArray<IPlanNode> Written(HtmlContext context, Control container, Action<Control> write)
    {
        context.Plan.Begin(container.DataContext);
        context.Fields.EnterPlannedItem();
        write(container);
        context.Fields.LeavePlannedItem();
        return context.Plan.End();
    }
}
