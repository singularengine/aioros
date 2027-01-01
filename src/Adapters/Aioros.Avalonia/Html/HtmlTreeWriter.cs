using System.Collections.Immutable;
using Aioros.Avalonia.Controls;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Writers;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;

namespace Aioros.Avalonia.Html;

/// <summary>
/// Writes a realized visual tree as HTML into a plan: each control through the writer that claims it, a view in its
/// region (<see cref="ViewWriter"/>), a layout's outlet (<see cref="OutletWriter"/>), anything else as a box
/// (<see cref="ContainerWriter"/>), with what the plan records around a control first (<see cref="PlannedVisibility"/>).
/// </summary>
internal sealed class HtmlTreeWriter
{
    private readonly HtmlContext _context;
    private readonly ViewWriter _views;
    private readonly OutletWriter _outlets;
    private readonly ContainerWriter _containers;
    private readonly PlannedVisibility _planned;
    private Control? _released;
    private Control? _root;

    public HtmlTreeWriter(PlanRecorder recorder, StyleSheet styles, ImmutableArray<object?> renderModels)
    {
        _context = new HtmlContext(recorder, styles, renderModels, Write);
        _views = new ViewWriter(_context);
        _outlets = new OutletWriter(_context);
        _containers = new ContainerWriter(_context);
        _planned = new PlannedVisibility(_context, WriteVisible);
    }

    public FormFields Fields => _context.Fields;

    public HtmlContext Context => _context;

    /// <inheritdoc cref="ViewWriter.ViewError"/>
    public ImmutableArray<IPlanNode> ViewError => _views.ViewError;

    /// <inheritdoc cref="ViewWriter.RecordViewError"/>
    public void RecordViewError(Control error) => _views.RecordViewError(error);

    /// <summary>Writes a control the page's render leaves out where it sits, as what a post left for the user.</summary>
    public void WriteLeftOut(Control control, ParentKind parent)
    {
        _released = control;
        Write(control, parent);
    }

    public void Write(Visual visual, ParentKind parent)
    {
        if (visual is not Control control || (!ReferenceEquals(control, _released) && _context.LeavesOut(control)))
        {
            return;
        }

        if (_context.Overlays.Revealed.Contains(control) && !_context.Plan.Planning)
        {
            var start = _context.Fields.Count;
            WriteLogged(control, parent);
            _context.Answers.AddRange(Enumerable.Range(start, _context.Fields.Count - start).Where(index => !_context.Fields.IsInert(index)));
            return;
        }

        WriteLogged(control, parent);
        if (ReferenceEquals(_context.Sheet.Spreading?.Owner, control))
        {
            _context.Sheet.Spreading = null;
        }
    }

    private void WriteLogged(Control control, ParentKind parent)
    {
        if (_context.Log is { } log)
        {
            log.Start(control, _context.Plan.Cut(), parent, _context.Plain);
            try
            {
                WriteRecorded(control, parent);
            }
            finally
            {
                log.End(control, _context.Plan.Cut());
            }

            return;
        }

        WriteRecorded(control, parent);
    }

    /// <inheritdoc cref="LabelTargets.Name"/>
    public void NameLabelTargets(Control root) => LabelTargets.Name(_context.Ids, root);

    /// <summary>Writes a part of a page as the page's own writer would, the page's root being <paramref name="root"/>.</summary>
    public void WritePart(Control part, Control root, ParentKind parent)
    {
        _root = root;
        Write(part, parent);
    }

    private void WriteRecorded(Control control, ParentKind parent)
    {
        if (!_context.Plan.Recording)
        {
            WriteControlled(control, parent);
            return;
        }

        _context.Plan.Writing(control);
        try
        {
            WriteControlled(control, parent);
        }
        finally
        {
            _context.Plan.DoneWriting();
        }
    }

    private void WriteControlled(Control control, ParentKind parent)
    {
        if (_root is null)
        {
            _root = control;
            PopupWriters.Name(_context, control);
            OutsidePresses.Name(_context, control);
        }

        if (_context.StandsIn(control, parent))
        {
            return;
        }

        if (_views.Write(control, parent))
        {
            return;
        }

        if (_context.Flags.Write(control, () => Write(control, parent)))
        {
            return;
        }

        if (_context.Plan.Planning && _planned.Write(control, parent))
        {
            return;
        }

        _context.Modals.Write(control, WriteLeftOut);

        if (control.IsVisible || FilteredLists.WritesHidden(control) || _context.Flags.ShownInOther(control))
        {
            WriteVisible(control, parent);
        }
        else
        {
            _context.Flags.Skip(control);
            if (_context.Flags.Framed)
            {
                _context.Flags.Outputs.Skipped(control, _planned.Case());
            }

            WriteKeptOpen(control);
        }
    }

    /// <summary>
    /// The flyouts a post kept open whose owner the command hid: Avalonia's popup stays open in its overlay layer when its
    /// target is hidden, closed only when it is dismissed (<c>PopupFlyoutBase.Hide</c>) or its target leaves the visual
    /// tree (<c>PopupFlyoutBase.PlacementTarget_DetachedFromVisualTree</c>), never on its hiding, so the answer writes
    /// each one open, alone (NAVIGATION-98).
    /// </summary>
    private void WriteKeptOpen(Control hidden)
    {
        foreach (var (owner, flyout) in Forms.FlyoutPosts.KeptUnder(hidden))
        {
            SplitWriters.WriteFlyout(_context, _context.NextPopover(), flyout, owner);
        }
    }

    private void WriteVisible(Control control, ParentKind parent)
    {
        if (!_context.Flags.Framed)
        {
            WriteShown(control, parent);
            return;
        }

        _context.Flags.Outputs.Enter(control, _planned.Case());
        try
        {
            WriteShown(control, parent);
        }
        finally
        {
            _context.Flags.Outputs.Leave();
        }
    }

    private void WriteShown(Control control, ParentKind parent)
    {
        _context.Boxes.Settle(_context);
        if (_context.Plan.Planning && control.TemplatedParent is null)
        {
            _context.Plan.Written(control);
        }

        var mark = _context.Plan.Design ? DesignMarks.Of(control) : null;
        if (mark is not null)
        {
            _context.Plan.Mark = mark;
        }

        var flow = HtmlContext.Direction(control);
        _context.Plan.Flow = flow.Length > 0 ? (control, flow) : null;

        _context.Flags.Visit(control);
        KeyBindingWriters.Write(_context, control, scoped: !ReferenceEquals(control, _root));
        var sheet = _context.Flags.OpenSheet(control);

        var adorner = Html.Panels.Adorners.Of(control);
        if (adorner is not null)
        {
            _context.Adorned[control] = Html.Panels.Adorners.Anchor(control);
        }

        if (OverlayWriters.Decorates(control) || _context.Flags.OtherTip(control) is not null)
        {
            OverlayWriters.Write(_context, control, parent, WriteControl);
        }
        else
        {
            WriteControl(control, parent);
        }

        if (adorner is not null)
        {
            _context.Plan.Literal($"<div class=\"{_context.Sheet.Class(null, new System.Text.StringBuilder(Html.Panels.Adorners.Box(_context.Adorned[control])))}\">");
            Write(adorner, ParentKind.Overlay);
            _context.Plan.Literal("</div>");
        }

        _context.Plan.Literal(sheet ? "</dialog>" : string.Empty);
        if (mark is not null)
        {
            _context.Plan.Mark = null;
        }

        _context.Plan.Flow = _context.Plan.Flow is { } pending && ReferenceEquals(pending.Control, control) ? null : _context.Plan.Flow;
    }

    private void WriteControl(Control control, ParentKind parent)
    {
        if (_context.Substitutes.TryGetValue(control, out var substitute))
        {
            substitute(parent);
            return;
        }

        if (!_context.HoldsPrompts(control) && ControlWriters.For(control) is { } writer)
        {
            _context.Boxes.Open(_context, control);
            writer.Write(_context, control, parent);
            _context.Boxes.Close(_context);
            return;
        }

        if (control is Outlet outlet)
        {
            _outlets.Write(outlet, parent);
            return;
        }

        if (_containers.PassThrough(control, parent) is { } only)
        {
            Write(only, parent);
            return;
        }

        _containers.Write(control, parent);
    }
}
