using System.Collections.Immutable;

namespace Aioros.Runtime.Rendering;

public static class PlanScan
{
    public static bool HasFields(ImmutableArray<IPlanNode> nodes) => Any(nodes, static node => node switch
    {
        IdNode or ChoiceNode => true,
        WriterNode written => written.HasFields,
        _ => false,
    });

    /// <summary>Whether the nodes write a field of a local input the guarantee does not cover (<see cref="Slots.LocalPath.Guaranteed"/>).</summary>
    public static bool HasUnguaranteedLocals(ImmutableArray<IPlanNode> nodes) => Any(nodes, static node => node switch
    {
        IdNode { Field.Path: { } path } => Slots.LocalPaths.TryRead(path, out var local) && !local.Guaranteed,
        ChoiceNode { Selection.Path: { } path } => Slots.LocalPaths.TryRead(path, out var local) && !local.Guaranteed,
        _ => false,
    });

    /// <summary>Whether the nodes mark a list a post replaced or reset (<see cref="ReplacedLists"/>), whose render must note the lists before the post's code runs.</summary>
    public static bool FollowsLists(ImmutableArray<IPlanNode> nodes) =>
        Any(nodes, static node => node is ConditionNode { Source.Kind: "replaced" } or ValueNode { Source.Kind: "reset" });

    /// <summary>Whether the nodes write a slot region (<see cref="SlotRegions"/>) anywhere, so its answers may carry one region alone.</summary>
    public static bool HasSlotRegions(ImmutableArray<IPlanNode> nodes) =>
        Any(nodes, static node => node is SlotRegionNode);

    /// <summary>Where in the app's XAML the control whose travelling state the plan writes under this name is, when the plan knows it.</summary>
    public static SourcePosition? StateAt(ImmutableArray<IPlanNode> nodes, string name)
    {
        var found = new List<SourcePosition>(1);
        Any(nodes, node => node is StateValueNode { At: { } place } state && state.Name == name && Found(found, place));
        return found.FirstOrDefault();
    }

    /// <summary>A travelling state's name, followed by the place in the app's XAML of the control it belongs to when the plan knows it (<c>_s0 (Pages/Page.axaml(35,8))</c>).</summary>
    public static string Placed(RenderPlan plan, string name)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(name);
        return StateAt(plan.Body, name[..(2 + ItemKeys.Bare(name.AsSpan(2)).Length)]) is { } at ? $"{name} ({at})" : name;
    }

    private static bool Found(List<SourcePosition> found, SourcePosition place)
    {
        found.Add(place);
        return true;
    }

    private static bool Any(ImmutableArray<IPlanNode> nodes, Func<IPlanNode, bool> found) => !nodes.IsDefault && nodes.Any(node => Any(node, found));

    private static bool Any(IPlanNode node, Func<IPlanNode, bool> found) => found(node) || node switch
    {
        ConditionNode condition => Any(condition.Body, found),
        RepeatNode repeat => Any(repeat.Body, found) || repeat.Positions.Any(body => Any(body, found)),
        TreeNode tree => Any(tree.Body, found),
        LevelNode levels => levels.Levels.Any(level => Any(level, found)),
        LearnedNode learned => learned.Bodies.Any(body => Any(body, found)),
        ScopeNode scope => Any(scope.Body, found),
        ViewNode view => Any(view.Body, found) || Any(view.Error, found),
        TypeSwitchNode types => types.Cases.Any(item => Any(item.Body, found)) || Any(types.None, found),
        SelectorNode selector => selector.Cases.Any(body => Any(body, found)),
        _ => false,
    };
}
