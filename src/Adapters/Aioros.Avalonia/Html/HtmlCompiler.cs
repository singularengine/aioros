using Aioros.Avalonia.Html.Templating;
using System.Collections.Immutable;
using Aioros.Avalonia.Html.Looks;
using Aioros.Avalonia.Html.Writers;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.LogicalTree;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Html;

internal static class HtmlCompiler
{
    public static CompiledPage Compile(Window window, Control root, ImmutableArray<object?> models, bool planning, Control? viewError = null, Overlays? overlays = null, ImmutableDictionary<Control, string>? entrances = null, bool design = false, WriteLog? log = null) =>
        CompileWithFields(window, root, models, planning, viewError, overlays, entrances, design, log).Page;

    /// <summary>
    /// Writes one part of a page on its own, as the page's writer writes it where it sits, with the record of its write and
    /// whether it left nothing for the rest of the page (<see cref="HtmlContext.Untouched"/>, no control state either).
    /// </summary>
    public static (ImmutableArray<IPlanNode> Body, WriteLog Log, bool Untouched) WritePart(Control part, Control root, ParentKind parent, ImmutableArray<object?> models, ImmutableDictionary<Control, string> entrances, bool design)
    {
        var log = new WriteLog();
        var recorder = new PlanRecorder(false, root.DataContext) { Design = design };
        var writer = new HtmlTreeWriter(recorder, new StyleSheet { Log = log }, models);
        writer.Context.Log = log;
        writer.Context.Entrances = entrances;
        writer.NameLabelTargets(root);
        writer.WritePart(part, root, parent);
        return (recorder.Build(), log, writer.Context.Untouched && Forms.ControlStates.Of(part).Count == 0);
    }

    /// <summary>
    /// Writes the page, and, when planning a page with views, first the view error template (shown and styled in a window
    /// of its own) as the error body of its views.
    /// </summary>
    public static (CompiledPage Page, FormFields Fields) CompileWithFields(Window window, Control root, ImmutableArray<object?> models, bool planning, Control? viewError = null, Overlays? overlays = null, ImmutableDictionary<Control, string>? entrances = null, bool design = false, WriteLog? log = null)
    {
        var locals = planning ? Forms.LocalInputs.Of(root) : [];
        var recorder = new PlanRecorder(planning, root.DataContext)
        {
            Locals = locals,
            Design = design,
        };
        var sheet = new StyleSheet { Log = log };
        var writer = new HtmlTreeWriter(recorder, sheet, models);
        writer.Context.Log = log;
        if (planning && viewError is not null)
        {
            writer.RecordViewError(viewError);
        }

        writer.Context.Overlays = (overlays ?? Overlays.None).WithoutModals();
        writer.Context.Entrances = entrances ?? Entrances.Settle(window);
        writer.Context.Answering = overlays is not null;
        writer.Context.Modals.Prepare(window, root);
        writer.NameLabelTargets(root);
        writer.Write(root, ParentKind.Single);
        Forms.ControlStates.Write(writer.Context, root);
        if (Keeps(root))
        {
            recorder.Add(KeepNode.Instance);
        }

        writer.Context.WriteShape();
        PromptWriters.Write(writer.Context, writer.Context.Overlays, writer.WriteLeftOut);
        if (planning)
        {
            recorder.FailOnUnfollowed(root);
        }

        var body = recorder.Build();
        var scheme = window.ActualThemeVariant == ThemeVariant.Dark ? "dark" : "light";
        var page = new CompiledPage(
            new RenderPlan([], body, []),
            LineSpacing.Rule(root) + sheet.Build(scheme),
            CssValues.Brush(window.Background) ?? "#fff",
            CssValues.Brush(window.Foreground) ?? "#000",
            Reusable: planning && recorder.Failure is null,
            recorder.Failure)
        {
            Uploads = writer.Fields.Any(field => field is Aioros.Markup.FilePicker),
            Notices = window.GetVisualDescendants().OfType<WindowNotificationManager>().Any(),
        };
        return (recorder.Reported(page), writer.Fields);
    }

    /// <summary>Whether the page lists kept members (<c>a:Web.Keep</c>) on one of its elements, so it writes the post's kept values (<see cref="KeepNode"/>).</summary>
    private static bool Keeps(Control root) =>
        root.GetLogicalDescendants().Prepend(root).OfType<Control>().Any(static control => Aioros.Markup.Web.GetKeep(control) is { Length: > 0 });
}
