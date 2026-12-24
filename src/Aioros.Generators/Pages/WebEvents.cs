using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// Reports a handler of an input event that does not run on the web (<c>AIOROS066</c>), subscribed in a control's C#
/// (<c>+=</c>, <c>AddHandler</c>, <c>DragDrop.AddDropHandler</c>) or in a XAML event attribute: the web sends the server
/// the discrete events only (taps, a context request, a key's release, the pointer entering and leaving, drag and drop and
/// the viewport an element scrolls into), where the page's own handler runs, as Blazor Server sends its events and
/// Phoenix LiveView its <c>phx-</c> events; a continuous event would cost a round trip per pointer move, and the other
/// discrete ones are not sent, so their handler would never run, silently. A press is sent when its handler starts a drag.
/// </summary>
internal static class WebEvents
{
    private static readonly string[] Translated =
        ["DragEnter", "DragOver", "DragLeave", "Drop", "EffectiveViewportChanged", "ContextRequested", "Tapped", "DoubleTapped", "KeyUp", "PointerEntered", "PointerExited"];

    private static readonly string[] Continuous =
        ["PointerMoved", "PointerWheelChanged", "ScrollChanged", "PointerTouchPadGestureMagnify", "PointerTouchPadGestureRotate", "PointerTouchPadGestureSwipe", "Pinch", "PinchEnded", "PullGesture", "PullGestureEnded", "ScrollGesture", "ScrollGestureEnded", "ScrollGestureInertiaStarting"];

    private static readonly string[] Discrete =
        ["PointerPressed", "PointerReleased", "PointerCaptureLost", "KeyDown", "TextInput", "GotFocus", "LostFocus", "GettingFocus", "LosingFocus", "Holding", "RightTapped", "ContextCanceled", "SwipeGesture", "SwipeGestureEnded"];

    private static readonly string[] Shells = ["Application", "Styles", "ResourceDictionary", "Window"];

    private const string Sent = "Aioros sends only Tapped, DoubleTapped, ContextRequested, KeyUp, PointerEntered, PointerExited, drag and drop and EffectiveViewportChanged to the server, where the page's handler runs";

    public static void Report(GeneratorOutput output, Compilation compilation, ImmutableArray<(string Path, string Text)> files)
    {
        if (compilation.GetTypeByMetadataName("Avalonia.Interactivity.Interactive") is not { } interactive)
        {
            return;
        }

        foreach (var (location, kind, drags) in InXaml(compilation, files).Concat(InCode(compilation, interactive, output.CancellationToken)))
        {
            if (Reason(kind, drags) is { } reason)
            {
                output.ReportDiagnostic(Diagnostic.Create(Diagnostics.WebEvent, location, kind, reason));
            }
        }
    }

    /// <summary>The input events the XAML of a page or a control (a file with an <c>x:Class</c>, not a window) names handlers of.</summary>
    private static IEnumerable<(Location Location, string Kind, bool Drags)> InXaml(Compilation compilation, ImmutableArray<(string Path, string Text)> files) =>
        files.Where(file => file.Text.IndexOf("Class", StringComparison.Ordinal) >= 0)
            .Select(file => (file.Path, Root: StyleSelectors.Root(file.Text)))
            .Where(file => file.Root is not null && Array.IndexOf(Shells, file.Root.Name.LocalName) < 0)
            .Select(file => (file.Path, Root: file.Root!, Class: file.Root!.Attribute(XName.Get("Class", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value.Trim()))
            .Where(file => file.Class is { Length: > 0 })
            .SelectMany(file => Attributes(compilation, file.Root).Select(found => (
                KeptMembers.At(file.Path, found.Attribute),
                found.Kind,
                compilation.GetTypeByMetadataName(file.Class!) is { } owner && StartsDrag(owner.GetMembers(found.Attribute.Value.Trim()).OfType<IMethodSymbol>()))));

    /// <summary>The input events the C# of a control (a page's code-behind, a control of the app's, not a window) subscribes to.</summary>
    private static IEnumerable<(Location Location, string Kind, bool Drags)> InCode(Compilation compilation, INamedTypeSymbol interactive, CancellationToken cancellationToken)
    {
        var window = compilation.GetTypeByMetadataName("Avalonia.Controls.Window");
        foreach (var tree in compilation.SyntaxTrees.Where(tree => tree.GetText(cancellationToken).ToString() is var text && (text.IndexOf("+=", StringComparison.Ordinal) >= 0 || text.IndexOf("Handler(", StringComparison.Ordinal) >= 0)))
        {
            var model = compilation.GetSemanticModel(tree);
            var controls = tree.GetRoot(cancellationToken).DescendantNodes().OfType<ClassDeclarationSyntax>()
                .Where(type => model.GetDeclaredSymbol(type, cancellationToken) is { } symbol && StyleSelectors.Is(symbol, interactive) && (window is null || !StyleSelectors.Is(symbol, window)));
            foreach (var (node, kind, handler) in controls.SelectMany(type => Subscriptions(model, type)))
            {
                yield return (node.GetLocation(), kind, StartsDrag(model, handler));
            }
        }
    }

    /// <summary>Why a handler of this event does not run on the web, or nothing when it does or the event is not an input event.</summary>
    private static string? Reason(string kind, bool drags)
    {
        if (Array.IndexOf(Translated, kind) >= 0)
        {
            return null;
        }

        if (Array.IndexOf(Continuous, kind) >= 0)
        {
            return $"it is raised continuously, and running its handler on the server would cost one round trip per pointer move or wheel step, so it is not sent; {Sent}; show the effect with styles (:pointerover, transitions) or a:Web motion, which run in the browser";
        }

        return kind switch
        {
            "PointerPressed" => drags ? null : $"a press is sent only when its handler starts a drag (DragDrop.DoDragDropAsync); {Sent}, so handle Tapped, or give a button a Command",
            "KeyDown" => $"{Sent}; bind the key with a KeyBinding, which the web runs, or handle KeyUp",
            _ => Array.IndexOf(Discrete, kind) >= 0 ? Sent : null,
        };
    }

    /// <summary>The XAML attributes naming a handler of an input event (<c>PointerMoved="OnMoved"</c>, <c>DragDrop.Drop="OnDrop"</c>).</summary>
    private static IEnumerable<(XAttribute Attribute, string Kind)> Attributes(Compilation compilation, XElement root) =>
        root.DescendantsAndSelf()
            .SelectMany(element => element.Attributes().Select(attribute => (Element: element, Attribute: attribute)))
            .Where(found => found.Attribute.Name.Namespace == XNamespace.None && found.Attribute.Value.Trim() is { Length: > 0 } value && value[0] != '{')
            .Select(found => (found.Attribute, Kind: Event(compilation, found.Element, found.Attribute.Name.LocalName)))
            .Where(found => found.Kind is not null)
            .Select(found => (found.Attribute, found.Kind!));

    private static string? Event(Compilation compilation, XElement element, string name)
    {
        var dot = name.LastIndexOf('.');
        var kind = dot < 0 ? name : name.Substring(dot + 1);
        if (Array.IndexOf(Translated, kind) < 0 && Array.IndexOf(Continuous, kind) < 0 && Array.IndexOf(Discrete, kind) < 0)
        {
            return null;
        }

        var owner = dot < 0 ? StyleSelectors.Type(compilation, element.Name.LocalName) : Owner(compilation, name.Substring(0, dot));
        return owner is null || Declares(owner, kind) ? kind : null;
    }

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

    /// <summary>The input events a class's code subscribes to, each with the handler it gives.</summary>
    private static IEnumerable<(SyntaxNode Node, string Kind, ExpressionSyntax? Handler)> Subscriptions(SemanticModel model, ClassDeclarationSyntax type)
    {
        foreach (var node in type.DescendantNodes())
        {
            if (node is AssignmentExpressionSyntax assignment && assignment.IsKind(SyntaxKind.AddAssignmentExpression)
                && model.GetSymbolInfo(assignment.Left).Symbol is IEventSymbol { } subscribed && OfAvalonia(subscribed.ContainingType))
            {
                yield return (assignment, subscribed.Name, assignment.Right);
            }
            else if (node is InvocationExpressionSyntax invocation && model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method && OfAvalonia(method.ContainingType)
                && Routed(model, method, invocation) is { } routed)
            {
                yield return (invocation, routed, invocation.ArgumentList.Arguments.Count > 1 ? invocation.ArgumentList.Arguments[1].Expression : null);
            }
        }
    }

    /// <summary>The event an <c>AddHandler(XEvent, …)</c> or a <c>DragDrop.AddXHandler(control, …)</c> call subscribes to.</summary>
    private static string? Routed(SemanticModel model, IMethodSymbol method, InvocationExpressionSyntax invocation)
    {
        var arguments = invocation.ArgumentList.Arguments;
        if (method.Name == "AddHandler" && arguments.Count > 1 && model.GetSymbolInfo(arguments[0].Expression).Symbol is IFieldSymbol { IsStatic: true } field
            && field.Name.EndsWith("Event", StringComparison.Ordinal) && OfAvalonia(field.ContainingType))
        {
            return field.Name.Substring(0, field.Name.Length - "Event".Length);
        }

        return method.IsStatic && method.Name.StartsWith("Add", StringComparison.Ordinal) && method.Name.EndsWith("Handler", StringComparison.Ordinal) && method.Name.Length > "AddHandler".Length
            ? method.Name.Substring("Add".Length, method.Name.Length - "AddHandler".Length)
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
}
