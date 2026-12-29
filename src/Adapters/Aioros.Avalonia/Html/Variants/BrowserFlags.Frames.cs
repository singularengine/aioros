using System.Globalization;
using Aioros.Avalonia.Html.Looks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;

namespace Aioros.Avalonia.Html.Variants;

/// <summary>The panels a write is inside whose values it traces, one frame each.</summary>
internal sealed partial class BrowserFlags
{
    /// <summary>What each control writes beyond its look in the states of the queries around it (<see cref="QueryOutputs"/>).</summary>
    public QueryOutputs Outputs => field ??= new(context, this);

    /// <summary>The combination of the panels' states being written now (<see cref="Key"/>).</summary>
    internal string CurrentKey => Key;

    /// <summary>Whether a panel from the given depth in is tracing another state than its own.</summary>
    internal bool TracingFrom(int depth) => _frames.Skip(depth).Any(static frame => frame.State != Current);

    /// <summary>Every combination of the states of the panels being written.</summary>
    internal IEnumerable<string> AllKeys() => Keys(0, string.Empty);

    /// <summary>What a control's writes are kept under (<see cref="Id"/>).</summary>
    internal object IdOf(Control control) => Id(control);

    /// <summary>The panels being written, from the outermost in: each one's control and, for a container, the width query traced.</summary>
    internal IReadOnlyList<FrameView> FrameViews => [.. _frames.Select(static frame => new FrameView(frame.Panel, frame.Query))];

    /// <summary>A panel being written as <see cref="QueryOutputs"/> sees it.</summary>
    internal sealed record FrameView(Control Panel, ContainerQueries.Query? Query);

    private sealed class Frame(Control panel, AvaloniaProperty? property, bool on, double? breakpoint, ContainerQueries.Query? query)
    {
        public Control Panel => panel;

        public AvaloniaProperty? Flag => property;

        public ContainerQueries.Query? Query => query;

        public double Width { get; init; }

        public bool On => on;

        public double? Narrows => breakpoint;

        public char State { get; set; } = Current;

        /// <summary>The width the container is traced at in its other state.</summary>
        public double Probe { get; set; }
    }

    /// <summary>
    /// The width a container is traced at now: the probe of the innermost of its queries traced in its other state, or none
    /// while all are in their own. A query met inside another's trace starts from that width, and a trace keeps the
    /// queries not traced yet in the state they have there, so two queries on one container are never merged (LAYOUT-140).
    /// </summary>
    private double? Probed(Control container) =>
        _frames.LastOrDefault(frame => frame.Query is not null && frame.State == Other && ReferenceEquals(frame.Panel, container))?.Probe;

    /// <summary>
    /// Traces a container in the other state of its query, given the width that state and those of the container's other
    /// queries traced around it ask for, keeping its queries not traced yet in their state when a width allows it; a state
    /// no width gives is not traced, and its looks are the container's own.
    /// </summary>
    private void TraceWidth(Frame frame, Action write)
    {
        frame.State = Other;
        var states = _frames.Where(other => other.Query is not null && ReferenceEquals(other.Panel, frame.Panel))
            .Select(other => (other.Query!, other.State == Current ? other.On : !other.On)).ToList();
        frame.State = Current;
        var traced = states.Select(static state => state.Item1.Style).ToHashSet();
        var kept = states.Concat(ContainerQueries.All(frame.Panel).Where(query => !traced.Contains(query.Style)).Select(query => (query, query.Holds(Probed(frame.Panel) ?? frame.Width)))).ToList();
        var near = Probed(frame.Panel) ?? frame.Width;
        if ((ContainerQueries.Probe(frame.Panel, kept, near) ?? ContainerQueries.Probe(frame.Panel, states, near)) is not { } width)
        {
            return;
        }

        var fields = context.Fields.Mark();
        var popovers = context.Popovers;
        var reserved = context.Plan.Popovers();
        IDisposable? probe = null;
        frame.State = Other;
        try
        {
            frame.Probe = width;
            if (LaidOut(frame, width, () => probe = frame.Panel.SetValue(Layoutable.WidthProperty, width, BindingPriority.Animation)))
            {
                context.Plan.Begin(context.Plan.Scope);
                write();
                context.Plan.End();
            }
        }
        finally
        {
            frame.State = Current;
            LaidOut(frame, frame.Width, () => probe?.Dispose());
            context.Fields.Rewind(fields);
            context.Popovers = popovers;
            context.Plan.ForgetPopovers(reserved);
        }
    }

    /// <summary>
    /// Lays the container out after a change of its width, as a window resized to it would; a layout that throws leaves the
    /// state unwritten and the page to the engine, the plan failing with the container's place in the XAML, so the page is
    /// still answered in the state it has.
    /// </summary>
    private bool LaidOut(Frame frame, double width, Action change)
    {
        try
        {
            Settled.Change(frame.Panel, change);
            Settled.Rebuilt(frame.Panel);
            return true;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            context.Plan.Fail(string.Create(CultureInfo.InvariantCulture, $"the layout threw as the container query {frame.Query?.Style.Name} was traced at {width}px: {error.GetType().Name} in {error.TargetSite?.DeclaringType?.Name}.{error.TargetSite?.Name}: {error.Message}"));
            return false;
        }
    }
}
