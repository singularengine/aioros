using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// The input events the app's own code handles, in a XAML event attribute or in a control's C# (<c>+=</c>,
/// <c>AddHandler</c>, <c>DragDrop.AddDropHandler</c>). The web sends the server the discrete ones only (taps, a context
/// request, a key's release, the pointer entering and leaving, drag and drop and the viewport an element scrolls into),
/// a hold, a swipe and a pull to refresh, which the browser recognizes as Avalonia's gestures do (GENERATOR-680),
/// where the page's own handler runs, as Blazor Server sends its events and Phoenix LiveView its <c>phx-</c> events: each
/// is emitted as a <c>HandlerSite</c> naming the control it is subscribed on (its place in the XAML, the control itself,
/// or its descendants of a type and a class), which the web marks. Any other handler is reported (<c>AIOROS066</c>), as is
/// one on a control the build cannot name (<c>AIOROS067</c>), since its handler would never run on the web, silently: the
/// handlers an app's own XAML behavior (<c>Behavior&lt;T&gt;</c>) subscribes on its <c>AssociatedObject</c> among them
/// (GENERATOR-624). A menu
/// item's or a toggle's <c>Click</c> is a site too, so an item or a toggle without a command posts its press, as a button's
/// does; a native menu item's is reported, since the web has no native menu.
/// </summary>
internal static class WebEvents
{
    public const string SiteType = "Aioros.Runtime.Handlers.HandlerSite";

    private static readonly string[] Translated =
        ["DragEnter", "DragOver", "DragLeave", "Drop", "EffectiveViewportChanged", "ContextRequested", "Tapped", "DoubleTapped", "KeyUp", "PointerEntered", "PointerExited", "Holding", "SwipeGesture", "SwipeGestureEnded", "RefreshRequested"];

    private static readonly string[] Continuous =
        ["PointerMoved", "PointerWheelChanged", "ScrollChanged", "PointerTouchPadGestureMagnify", "PointerTouchPadGestureRotate", "PointerTouchPadGestureSwipe", "Pinch", "PinchEnded", "PullGesture", "PullGestureEnded", "ScrollGesture", "ScrollGestureEnded", "ScrollGestureInertiaStarting"];

    private static readonly string[] Discrete =
        ["PointerPressed", "PointerReleased", "PointerCaptureLost", "KeyDown", "TextInput", "GotFocus", "LostFocus", "GettingFocus", "LosingFocus", "RightTapped", "ContextCanceled"];

    /// <summary>The events a control raises as its value changes, which the post's binding raises on the server (GENERATOR-455).</summary>
    private static readonly string[] Changes =
        ["IsCheckedChanged", "ValueChanged", "SelectionChanged", "TextChanged", "SelectedDateChanged", "SelectedTimeChanged", "ColorChanged",
         "CurrentCellChanged", "BeginningEdit", "PreparingCellForEdit", "CellEditEnding", "CellEditEnded", "RowEditEnding", "RowEditEnded"];

    /// <summary>The data grid's events of what the browser does on its own: it sorts the rows and keeps its columns' order and widths, so their handlers never run.</summary>
    private static readonly string[] GridOwn = ["Sorting", "ColumnReordering", "ColumnReordered", "ColumnDisplayIndexChanged"];

    private static readonly string[] Shells = ["Application", "Styles", "ResourceDictionary", "Window"];

    private const string Sent = "Aioros sends only Tapped, DoubleTapped, ContextRequested, KeyUp, PointerEntered, PointerExited, Holding, a SwipeGestureRecognizer's SwipeGesture and SwipeGestureEnded, a RefreshContainer's RefreshRequested, drag and drop and EffectiveViewportChanged to the server, where the page's handler runs";

    public static bool Emits(Compilation compilation) => compilation.GetTypeByMetadataName(SiteType) is not null;

    public static void Report(GeneratorOutput output, Compilation compilation, ImmutableArray<(string Path, string Text)> files)
    {
        var sites = new List<HandlerTarget>();
        if (compilation.GetTypeByMetadataName("Avalonia.Interactivity.Interactive") is { } interactive)
        {
            var classes = Classes(files);
            var calls = ViewCalls.Find(compilation, interactive, classes, output.CancellationToken).ToList();
            var quiet = new HashSet<string>(calls.Select(static call => call.Quiets).OfType<Location>().Select(Place), StringComparer.Ordinal);
            foreach (var found in InXaml(compilation, classes).Concat(InBehaviors(compilation, classes)).Concat(InCode(compilation, interactive, classes, output.CancellationToken)).Where(found => !Quiet(found, quiet)))
            {
                if (found.Kind == "SwipeGesture" && found.Target is not null)
                {
                    output.ReportDiagnostic(Diagnostic.Create(Diagnostics.SwipeSteps, found.Location));
                }

                if (Reason(found.Kind, found.Dragging) is { } reason)
                {
                    output.ReportDiagnostic(Diagnostic.Create(Diagnostics.WebEvent, found.Location, found.Kind, reason));
                }
                else if (Letter(found.Kind) is not { } letter)
                {
                    continue;
                }
                else if (found.Target is { } target)
                {
                    sites.Add(target.With(letter));
                }
                else
                {
                    output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnnamedHandlerTarget, found.Location, found.Kind, found.Receiver));
                }
            }

            Follow(output, sites, calls);
            DesktopCalls.Report(output, compilation, interactive, files, [.. classes.Where(static file => System.IO.Path.GetFileName(file.Path) is "Page.axaml" or "Layout.axaml").Select(static file => file.Class)]);
            WebOverrides.Report(output, compilation, interactive);
        }

        if (Emits(compilation))
        {
            output.AddSource("AiorosHandlers.g.cs", Emit(sites.Distinct()));
        }
    }

    /// <summary>Keeps the site of each focus and scroll the web follows, and reports the rest (<c>AIOROS069</c>).</summary>
    private static void Follow(GeneratorOutput output, List<HandlerTarget> sites, IEnumerable<ViewCall> calls)
    {
        foreach (var call in calls)
        {
            if (call.Site is { } site)
            {
                sites.Add(site);
            }
            else if (call.Reason is { } reason)
            {
                output.ReportDiagnostic(Diagnostic.Create(Diagnostics.ViewCall, call.Location, call.Call, reason));
            }
        }
    }

    /// <summary>Whether the handler of a found event is followed in the browser, all it does being what the web follows (<see cref="ScrollFollows"/>).</summary>
    private static bool Quiet(Found found, HashSet<string> quiet) => found.Kind == "ScrollChanged" && quiet.Contains(Place(found.Location));

    private static string Place(Location location) =>
        location.GetLineSpan() is var span ? span.Path + ":" + span.StartLinePosition.Line.ToString(CultureInfo.InvariantCulture) + ":" + span.StartLinePosition.Character.ToString(CultureInfo.InvariantCulture) : string.Empty;

    /// <summary>The generated sites, one per control and event: <c>Aioros.Generated.AiorosHandlers.All</c>.</summary>
    private static string Emit(IEnumerable<HandlerTarget> sites)
    {
        var code = new StringBuilder("// <auto-generated/>\n#nullable enable\nnamespace Aioros.Generated\n{\n    internal static class AiorosHandlers\n    {\n")
            .Append("        public static global::System.Collections.Immutable.ImmutableArray<global::Aioros.Runtime.Handlers.HandlerSite> All { get; } =\n        [\n");
        foreach (var site in sites)
        {
            var members = new List<string>();
            if (site.File is { } file)
            {
                members.Add("File = @\"" + file.Replace("\"", "\"\"") + "\"");
                members.Add("Line = " + site.Line.ToString(CultureInfo.InvariantCulture));
                members.Add("Column = " + site.Column.ToString(CultureInfo.InvariantCulture));
            }

            if (site.Of is { } of)
            {
                members.Add("Of = typeof(" + of + ")");
            }

            if (site.Class is { } name)
            {
                members.Add("Class = \"" + name.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"");
            }

            if (site.Leader is { File: { } led } leader)
            {
                members.Add("Leader = new(typeof(" + leader.Owner + "), ' ') { File = @\"" + led.Replace("\"", "\"\"") + "\", Line = " + leader.Line.ToString(CultureInfo.InvariantCulture) + ", Column = " + leader.Column.ToString(CultureInfo.InvariantCulture) + " }");
            }

            code.Append("            new(typeof(").Append(site.Owner).Append("), '").Append(site.Kind).Append("')")
                .Append(members.Count == 0 ? string.Empty : " { " + string.Join(", ", members) + " }").Append(",\n");
        }

        return code.Append("        ];\n    }\n}\n").ToString();
    }

    private static char? Letter(string kind) => kind switch
    {
        "EffectiveViewportChanged" => 'v',
        "PointerEntered" => 'e',
        "PointerExited" => 'x',
        "Tapped" => 't',
        "DoubleTapped" => 'd',
        "ContextRequested" => 'c',
        "KeyUp" => 'k',
        "Holding" => 'n',
        "SwipeGesture" or "SwipeGestureEnded" => 's',
        "RefreshRequested" => 'f',
        "PointerPressed" => 'g',
        "DragEnter" or "DragOver" or "DragLeave" => 'h',
        "Drop" => 'r',
        "MenuItem.Click" or "ToggleButton.Click" => 'l',
        _ when Array.IndexOf(Changes, kind) >= 0 => 'C',
        _ => null,
    };

    /// <summary>The XAML of the pages and controls: each file with an <c>x:Class</c> that is not a window, by its class.</summary>
    private static ImmutableArray<XamlClass> Classes(ImmutableArray<(string Path, string Text)> files) =>
        [.. files.Where(file => file.Text.IndexOf("Class", StringComparison.Ordinal) >= 0)
            .Select(file => (file.Path, Root: StyleSelectors.Root(file.Text)))
            .Where(file => file.Root is not null && Array.IndexOf(Shells, file.Root.Name.LocalName) < 0)
            .Select(file => new XamlClass(file.Path, file.Root!, file.Root!.Attribute(XName.Get("Class", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value.Trim() ?? string.Empty))
            .Where(file => file.Class.Length > 0)];

    /// <summary>The input events the XAML of a page or a control names handlers of, each on the element it is written on.</summary>
    private static IEnumerable<Found> InXaml(Compilation compilation, ImmutableArray<XamlClass> classes) =>
        classes.SelectMany(file => Attributes(compilation, file.Root).Select(found =>
        {
            var owner = compilation.GetTypeByMetadataName(file.Class);
            return new Found(
                KeptMembers.At(file.Path, found.Attribute),
                found.Kind,
                owner is not null && StartsDrag(owner.GetMembers(found.Attribute.Value.Trim()).OfType<IMethodSymbol>()),
                owner is null ? null : HandlerTargets.Element(owner, file.Path, found.Element),
                found.Element.Name.LocalName);
        }));

    /// <summary>
    /// The input events an <c>EventTriggerBehavior</c> of Avalonia's XAML behaviors (<c>Interaction.Behaviors</c>) listens
    /// to on the element it is attached to, whose actions (an <c>InvokeCommandAction</c>) run where the event is raised: on
    /// the server, as a handler in the XAML runs, when the web sends the event (GENERATOR-623). A trigger on another
    /// element (<c>SourceObject</c>) names no control the build can mark.
    /// </summary>
    private static IEnumerable<Found> InBehaviors(Compilation compilation, ImmutableArray<XamlClass> classes) =>
        classes.SelectMany(file => file.Root.Descendants()
            .Where(trigger => trigger.Name.LocalName == "EventTriggerBehavior" && trigger.Attribute("EventName") is { } name && Input(name.Value.Trim()))
            .Select(trigger =>
            {
                var owner = compilation.GetTypeByMetadataName(file.Class);
                var host = trigger.Ancestors().FirstOrDefault(element => element.Name.LocalName.IndexOf('.') < 0 && element.Name.LocalName != "BehaviorCollection");
                var target = owner is null || host is null || trigger.Attribute("SourceObject") is not null ? null : HandlerTargets.Element(owner, file.Path, host);
                return new Found(KeptMembers.At(file.Path, trigger.Attribute("EventName")!), trigger.Attribute("EventName")!.Value.Trim(), false, target, "EventTriggerBehavior");
            }));

    private static bool Input(string kind) =>
        Array.IndexOf(Translated, kind) >= 0 || Array.IndexOf(Continuous, kind) >= 0 || Array.IndexOf(Discrete, kind) >= 0;

    /// <summary>The input events the C# of a control (a page's code-behind, a control of the app's, not a window) subscribes to.</summary>
    private static IEnumerable<Found> InCode(Compilation compilation, INamedTypeSymbol interactive, ImmutableArray<XamlClass> classes, CancellationToken cancellationToken)
    {
        var window = compilation.GetTypeByMetadataName("Avalonia.Controls.Window");
        var behavior = compilation.GetTypeByMetadataName("Avalonia.Xaml.Interactivity.Behavior");
        foreach (var tree in compilation.SyntaxTrees.Where(tree => tree.GetText(cancellationToken).ToString() is var text && (text.IndexOf("+=", StringComparison.Ordinal) >= 0 || text.IndexOf("Handler(", StringComparison.Ordinal) >= 0)))
        {
            var model = compilation.GetSemanticModel(tree);
            foreach (var type in tree.GetRoot(cancellationToken).DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (model.GetDeclaredSymbol(type, cancellationToken) is not { } owner || Handles(owner, interactive, window, behavior) is not { } attached)
                {
                    continue;
                }

                var targets = new HandlerTargets(model, owner, classes.FirstOrDefault(file => file.Class == owner.ToDisplayString()));
                foreach (var (node, kind, handler, receiver) in Subscriptions(compilation, model, targets, type))
                {
                    yield return new Found(node.GetLocation(), kind, StartsDrag(model, handler), attached ? null : targets.Of(receiver), receiver?.ToString() ?? (attached ? "AssociatedObject" : "this"));
                }
            }
        }
    }

    /// <summary>Whether a class's subscriptions are looked at, and whether it is a XAML behavior (true) or a control (false); null for a window or any other class.</summary>
    private static bool? Handles(INamedTypeSymbol owner, INamedTypeSymbol interactive, INamedTypeSymbol? window, INamedTypeSymbol? behavior) =>
        behavior is not null && StyleSelectors.Is(owner, behavior) ? true
        : StyleSelectors.Is(owner, interactive) && (window is null || !StyleSelectors.Is(owner, window)) ? false
        : null;

    /// <summary>Why a handler of this event does not run on the web, or nothing when it does or the event is not an input event.</summary>
    private static string? Reason(string kind, bool drags)
    {
        if (Array.IndexOf(Translated, kind) >= 0 || Array.IndexOf(Changes, kind) >= 0)
        {
            return null;
        }

        if (Array.IndexOf(Continuous, kind) >= 0)
        {
            return $"it is raised continuously, and running its handler on the server would cost one round trip per pointer move or wheel step, so it is not sent; {Sent}; show the effect with styles (:pointerover, transitions) or a:Web motion, which run in the browser";
        }

        return kind switch
        {
            _ when Array.IndexOf(GridOwn, kind) >= 0 => "the browser sorts a data grid's rows by its headers and keeps its columns' order and widths on its own, so the handler never runs; sort the model's list from a command, or set the column's SortDirection from the model",
            "NativeMenuItem.Click" => "a native menu (a tray icon's, the application menu) is the desktop's, and the web shows none; put the action on the page, as a Button or a MenuItem",
            "PointerPressed" => drags ? null : $"a press is sent only when its handler starts a drag (DragDrop.DoDragDropAsync); {Sent}, so handle Tapped, or give a button a Command",
            "KeyDown" => $"{Sent}; bind the key with a KeyBinding, which the web runs, or handle KeyUp",
            _ => Array.IndexOf(Discrete, kind) >= 0 ? Sent : null,
        };
    }

    /// <summary>The XAML attributes naming a handler of an input event (<c>PointerMoved="OnMoved"</c>, <c>DragDrop.Drop="OnDrop"</c>).</summary>
    private static IEnumerable<(XElement Element, XAttribute Attribute, string Kind)> Attributes(Compilation compilation, XElement root) =>
        root.DescendantsAndSelf()
            .SelectMany(element => element.Attributes().Select(attribute => (Element: element, Attribute: attribute)))
            .Where(found => found.Attribute.Name.Namespace == XNamespace.None && found.Attribute.Value.Trim() is { Length: > 0 } value && value[0] != '{')
            .Select(found => (found.Element, found.Attribute, Kind: Event(compilation, found.Element, found.Attribute.Name.LocalName)))
            .Where(found => found.Kind is not null)
            .Select(found => (found.Element, found.Attribute, found.Kind!));

    private static string? Event(Compilation compilation, XElement element, string name)
    {
        var dot = name.LastIndexOf('.');
        var kind = dot < 0 ? name : name.Substring(dot + 1);
        if (kind == "Click")
        {
            return Clicked(dot < 0 ? StyleSelectors.Type(compilation, element.Name.LocalName) : Owner(compilation, name.Substring(0, dot)));
        }

        if (Array.IndexOf(Translated, kind) < 0 && Array.IndexOf(Continuous, kind) < 0 && Array.IndexOf(Discrete, kind) < 0 && Array.IndexOf(Changes, kind) < 0 && Array.IndexOf(GridOwn, kind) < 0)
        {
            return null;
        }

        var owner = dot < 0 ? StyleSelectors.Type(compilation, element.Name.LocalName) : Owner(compilation, name.Substring(0, dot));
        return owner is null || Declares(owner, kind) ? kind : null;
    }

    /// <summary>
    /// The click of a menu item (<c>MenuItem.Click</c>, <c>NativeMenuItem.Click</c>) or of a toggle (<c>ToggleButton.Click</c>,
    /// a check box's and a radio button's among them, whose press the web keeps in the browser unless it runs something)
    /// by the type it is raised on, or nothing for another control's, a button's being posted as its press.
    /// </summary>
    private static string? Clicked(INamedTypeSymbol? owner)
    {
        for (var type = owner; type is not null; type = type.BaseType)
        {
            if (type.Name is "MenuItem" or "NativeMenuItem" or "ToggleButton" && OfAvalonia(type))
            {
                return type.Name + ".Click";
            }
        }

        return null;
    }

    private static string EventKind(string name, INamedTypeSymbol? owner) => name == "Click" ? Clicked(owner) ?? name : name;

    private static INamedTypeSymbol? Owner(Compilation compilation, string name) =>
        StyleSelectors.Type(compilation, name) ?? compilation.GetTypeByMetadataName("Avalonia.Input." + name);

    /// <summary>Whether the type or one of its bases declares the event, as a CLR event or a routed event's field.</summary>
    private static bool Declares(INamedTypeSymbol owner, string kind)
    {
        for (var type = owner; type is not null; type = type.BaseType)
        {
            if (type.GetMembers(kind).OfType<IEventSymbol>().Any() || type.GetMembers(kind + "Event").OfType<IFieldSymbol>().Any(field => field.IsStatic))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The input events a class's code subscribes to, each with the handler it gives and the control it is subscribed on:
    /// nothing for the class itself (<c>this</c>, or no receiver).
    /// </summary>
    private static IEnumerable<(SyntaxNode Node, string Kind, ExpressionSyntax? Handler, ExpressionSyntax? Receiver)> Subscriptions(Compilation compilation, SemanticModel model, HandlerTargets targets, ClassDeclarationSyntax type)
    {
        foreach (var node in type.DescendantNodes())
        {
            if (node is AssignmentExpressionSyntax assignment && assignment.IsKind(SyntaxKind.AddAssignmentExpression)
                && model.GetSymbolInfo(assignment.Left).Symbol is IEventSymbol { } subscribed && OfAvalonia(subscribed.ContainingType))
            {
                yield return (assignment, EventKind(subscribed.Name, subscribed.ContainingType), assignment.Right, (assignment.Left as MemberAccessExpressionSyntax)?.Expression);
            }
            else if (Unnamed(compilation, model, targets, node) is { } unnamed)
            {
                yield return unnamed;
            }
            else if (node is InvocationExpressionSyntax invocation && model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method && OfAvalonia(method.ContainingType)
                && Routed(model, method, invocation) is { } routed)
            {
                var arguments = invocation.ArgumentList.Arguments;
                var handler = arguments.Count > 1 ? arguments[1].Expression : null;
                yield return (invocation, routed, handler, method.IsStatic ? arguments[0].Expression : (invocation.Expression as MemberAccessExpressionSyntax)?.Expression);
            }
        }
    }

    /// <summary>A subscription on an element of the XAML by its name when the compilation cannot resolve that name: a <c>+=</c>, or an <c>AddHandler</c> call.</summary>
    private static (SyntaxNode Node, string Kind, ExpressionSyntax? Handler, ExpressionSyntax? Receiver)? Unnamed(Compilation compilation, SemanticModel model, HandlerTargets targets, SyntaxNode node) => node switch
    {
        AssignmentExpressionSyntax named when Unresolved(compilation, model, targets, named) is { } kind => (named, kind, named.Right, ((MemberAccessExpressionSyntax)named.Left).Expression),
        InvocationExpressionSyntax added when UnresolvedRouted(model, targets, added) is { } kind => (added, kind, added.ArgumentList.Arguments[1].Expression, ((MemberAccessExpressionSyntax)added.Expression).Expression),
        _ => null,
    };

    /// <summary>
    /// The event an <c>AddHandler(XEvent, …)</c> call subscribes to on an element of the XAML by its name when the
    /// compilation cannot resolve that name, so the call itself does not resolve (<c>Sheet.AddHandler(DragDrop.DropEvent, …)</c>, GENERATOR-450, GENERATOR-622).
    /// </summary>
    private static string? UnresolvedRouted(SemanticModel model, HandlerTargets targets, InvocationExpressionSyntax invocation) =>
        invocation.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "AddHandler" } member
        && model.GetSymbolInfo(invocation).Symbol is null && targets.Unresolved(member.Expression) is not null
            ? RoutedEvent(model, invocation)
            : null;

    /// <summary>
    /// The event a <c>+=</c> subscribes to on an element of the XAML by its name when the compilation cannot resolve that
    /// name (the field Avalonia's name generator declares, <see cref="HandlerTargets.Unresolved"/>), when the element's type declares it.
    /// </summary>
    private static string? Unresolved(Compilation compilation, SemanticModel model, HandlerTargets targets, AssignmentExpressionSyntax assignment) =>
        assignment.IsKind(SyntaxKind.AddAssignmentExpression) && model.GetSymbolInfo(assignment.Left).Symbol is null && assignment.Left is MemberAccessExpressionSyntax member
        && targets.Unresolved(member.Expression) is { } element && StyleSelectors.Type(compilation, element.Name.LocalName) is { } owner
        && member.Name.Identifier.ValueText is var kind && Declares(owner, kind)
            ? EventKind(kind, owner)
            : null;

    /// <summary>The event an <c>AddHandler(XEvent, …)</c> or a <c>DragDrop.AddXHandler(control, …)</c> call subscribes to.</summary>
    private static string? Routed(SemanticModel model, IMethodSymbol method, InvocationExpressionSyntax invocation)
    {
        if (method.Name == "AddHandler" && RoutedEvent(model, invocation) is { } kind)
        {
            return kind;
        }

        var arguments = invocation.ArgumentList.Arguments;

        return method.IsStatic && arguments.Count > 1 && method.Name.StartsWith("Add", StringComparison.Ordinal) && method.Name.EndsWith("Handler", StringComparison.Ordinal) && method.Name.Length > "AddHandler".Length
            ? method.Name.Substring("Add".Length, method.Name.Length - "AddHandler".Length)
            : null;
    }

    /// <summary>The event an <c>AddHandler(XEvent, …)</c> call names by Avalonia's routed event field, whether or not the build resolves the control it is called on.</summary>
    private static string? RoutedEvent(SemanticModel model, InvocationExpressionSyntax invocation)
    {
        var arguments = invocation.ArgumentList.Arguments;
        return arguments.Count > 1 && model.GetSymbolInfo(arguments[0].Expression).Symbol is IFieldSymbol { IsStatic: true } field
            && field.Name.EndsWith("Event", StringComparison.Ordinal) && OfAvalonia(field.ContainingType)
                ? EventKind(field.Name.Substring(0, field.Name.Length - "Event".Length), field.ContainingType)
                : null;
    }

    private static bool OfAvalonia(INamedTypeSymbol? type) =>
        type?.ContainingNamespace?.ToDisplayString() is { } space && (space == "Avalonia" || space.StartsWith("Avalonia.", StringComparison.Ordinal));

    /// <summary>Whether a handler (a lambda, or a method it names) starts a drag.</summary>
    private static bool StartsDrag(SemanticModel model, ExpressionSyntax? handler) =>
        handler is AnonymousFunctionExpressionSyntax lambda ? Drags(lambda)
        : handler is not null && model.GetSymbolInfo(handler) is var info && StartsDrag((info.Symbol is { } symbol ? ImmutableArray.Create(symbol) : info.CandidateSymbols).OfType<IMethodSymbol>());

    private static bool StartsDrag(IEnumerable<IMethodSymbol> methods) =>
        methods.SelectMany(method => method.DeclaringSyntaxReferences).Any(reference => Drags(reference.GetSyntax()));

    private static bool Drags(SyntaxNode node) =>
        node.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(invocation => invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText is "DoDragDrop" or "DoDragDropAsync",
            IdentifierNameSyntax name => name.Identifier.ValueText is "DoDragDrop" or "DoDragDropAsync",
            _ => false,
        });

    private sealed class Found(Location location, string kind, bool drags, HandlerTarget? target, string receiver)
    {
        public Location Location { get; } = location;

        public string Kind { get; } = kind;

        public bool Dragging { get; } = drags;

        public HandlerTarget? Target { get; } = target;

        public string Receiver { get; } = receiver;
    }
}
