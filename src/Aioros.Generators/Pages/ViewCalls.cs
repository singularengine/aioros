using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// The calls of a page's or a control's code that move the focus or the scroll (<c>Focus</c>, <c>ScrollToEnd</c>,
/// <c>ScrollIntoView</c>, <c>BringIntoView</c>, <c>ScrollToHome</c>, a scroll viewer's <c>Offset</c> set), which run on the server and never reach the
/// browser by themselves, unless the web follows them: a viewer a <c>ScrollChanged</c> handler keeps at another's offset (<see cref="ScrollFollows"/>); <c>BringIntoView</c> and a list's <c>ScrollIntoView</c> raise
/// Avalonia's request to bring an element into view, which the web engine marks for the browser to follow (LAYOUT-130),
/// so the page or control calling one is a <c>HandlerSite</c> of kind <c>B</c>, whose posts the engine answers
/// (ENGINE-600), through a conditional access (<c>x?.BringIntoView()</c>) as well (GENERATOR-500).
/// Two more are followed, as HTML and CSS state them declaratively: a named control focused as the page
/// loads (<c>Loaded</c>, <c>AttachedToVisualTree</c> and their overrides), or the page or control itself, is a <c>HandlerSite</c> of kind <c>F</c>, which
/// the web writes as the element's <c>autofocus</c>; a named <c>ScrollViewer</c> scrolled to its end is one of kind
/// <c>E</c>, which the web writes as following its end. A control focusing itself later (as it is pressed) is the
/// browser's own focus of what is pressed. A data grid's <c>ScrollIntoView</c> is followed by the grid itself, which writes
/// the row its scroll shows at its top and its current cell, which the browser scrolls to. Any other is reported (<c>AIOROS069</c>).
/// </summary>
internal static class ViewCalls
{
    public const char Focused = 'F';

    public const char FollowsEnd = 'E';

    public const char IntoView = 'B';

    private static readonly string[] Moves = ["Focus", "ScrollToEnd", "ScrollIntoView", "BringIntoView", "ScrollToHome"];

    private static readonly string[] Loads = ["Loaded", "AttachedToVisualTree"];

    private static readonly string[] LoadOverrides = ["OnLoaded", "OnAttachedToVisualTree"];

    private const string Followed = "Aioros follows a focus a named control, or the page itself, gets as the page loads (in a Loaded or AttachedToVisualTree handler), written as the element's autofocus, ScrollToEnd on a named ScrollViewer, which then follows its end as a:Web.FollowsEnd does, a ScrollViewer's Offset set as the page loads, and a named ScrollViewer's Offset that a ScrollChanged handler of another only keeps at that one's offset, which the browser follows";

    public static IEnumerable<ViewCall> Find(Compilation compilation, INamedTypeSymbol interactive, ImmutableArray<XamlClass> classes, CancellationToken cancellationToken)
    {
        var window = compilation.GetTypeByMetadataName("Avalonia.Controls.Window");
        foreach (var tree in compilation.SyntaxTrees.Where(tree => tree.GetText(cancellationToken).ToString() is var text && (text.IndexOf("Offset", StringComparison.Ordinal) >= 0 || Moves.Any(move => text.IndexOf(move + "(", StringComparison.Ordinal) >= 0))))
        {
            var model = compilation.GetSemanticModel(tree);
            foreach (var type in tree.GetRoot(cancellationToken).DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (model.GetDeclaredSymbol(type, cancellationToken) is not { } owner || !StyleSelectors.Is(owner, interactive) || (window is not null && StyleSelectors.Is(owner, window)))
                {
                    continue;
                }

                var targets = new HandlerTargets(model, owner, classes.FirstOrDefault(file => file.Class == owner.ToDisplayString()));
                foreach (var (invocation, move) in type.DescendantNodes().OfType<InvocationExpressionSyntax>().Select(invocation => (invocation, Called(compilation, model, targets, invocation))).Where(static found => found.Item2 is not null))
                {
                    yield return Judge(model, type, targets, invocation, move!);
                }

                foreach (var assignment in type.DescendantNodes().OfType<AssignmentExpressionSyntax>().Where(assignment => Scrolls(compilation, model, targets, assignment) && !OnLoad(model, type, assignment, targets)))
                {
                    yield return Assigned(type, targets, assignment);
                }
            }
        }
    }

    /// <summary>A scroll viewer's <c>Offset</c> set after the page loads: followed when it keeps the viewer at another's offset (<see cref="ScrollFollows"/>), reported otherwise.</summary>
    private static ViewCall Assigned(ClassDeclarationSyntax type, HandlerTargets targets, AssignmentExpressionSyntax assignment) =>
        ScrollFollows.Of(type, targets, assignment) is { } follows
            ? new ViewCall(assignment.GetLocation(), assignment.Left + " = …", follows.Site, null) { Quiets = follows.Subscription }
            : new ViewCall(assignment.GetLocation(), assignment.Left + " = …", null, $"the browser keeps its own scroll; bind the viewer's Offset to the model, which the web follows; {Followed}");

    private static ViewCall Judge(SemanticModel model, ClassDeclarationSyntax type, HandlerTargets targets, InvocationExpressionSyntax invocation, Move method)
    {
        var receiver = Receiver(invocation);
        var call = (receiver is null ? string.Empty : receiver + ".") + method.Name + "()";
        var target = targets.Of(receiver);
        var named = target is not null;
        if (method.Name == "ScrollToEnd" && named && method.OnScrollViewer)
        {
            return new ViewCall(invocation.GetLocation(), call, target!.With(FollowsEnd), null);
        }

        if (method.Name == "Focus" && named && OnLoad(model, type, invocation, targets))
        {
            return new ViewCall(invocation.GetLocation(), call, target!.With(Focused), null);
        }

        if (method.BringsIntoView)
        {
            return new ViewCall(invocation.GetLocation(), call, targets.Of(null)!.With(IntoView), null);
        }

        if (Silent(method, receiver))
        {
            return new ViewCall(invocation.GetLocation(), call, null, null);
        }

        var reason = !named && method.Name is "Focus" or "ScrollToEnd"
            ? $"the build cannot find {receiver} in the page's XAML by an x:Name, so the browser is not told; {Followed}"
            : method.Name == "Focus"
                ? $"the focus a handler gives once the page is shown stays on the server; {Followed}"
                : $"the browser keeps its own scroll; {Followed}";
        return new ViewCall(invocation.GetLocation(), call, null, reason);
    }

    /// <summary>Whether the call needs no word from the build: a data grid's <c>ScrollIntoView</c>, which the grid follows itself, or a page's own <c>Focus</c>.</summary>
    private static bool Silent(Move method, ExpressionSyntax? receiver) =>
        (method.Name == "ScrollIntoView" && method.OnDataGrid) || (method.Name == "Focus" && receiver is null or ThisExpressionSyntax);

    /// <summary>What a call is made on: the expression before its dot, or before the <c>?.</c> of a conditional access.</summary>
    private static ExpressionSyntax? Receiver(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax member => member.Expression,
        MemberBindingExpressionSyntax => (invocation.Parent as ConditionalAccessExpressionSyntax)?.Expression,
        _ => null,
    };

    /// <summary>
    /// The move an invocation makes: an Avalonia method's, or one called on an element of the XAML by its name when the
    /// compilation cannot resolve that name (<see cref="HandlerTargets.Unresolved"/>), judged by the element's type; a
    /// <c>BringIntoView</c> the compilation cannot resolve, made on what an element of the XAML gives (its container of an
    /// item, which the XAML's own generator names where this one cannot see it), is Avalonia's extension of every control.
    /// </summary>
    private static Move? Called(Compilation compilation, SemanticModel model, HandlerTargets targets, InvocationExpressionSyntax invocation)
    {
        var (name, receiver) = invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => (member.Name.Identifier.ValueText, member.Expression),
            MemberBindingExpressionSyntax bound when bound.Name.Identifier.ValueText is "BringIntoView" or "ScrollIntoView" => (bound.Name.Identifier.ValueText, Receiver(invocation)),
            IdentifierNameSyntax identifier => (identifier.Identifier.ValueText, null),
            _ => (string.Empty, null),
        };
        if (Array.IndexOf(Moves, name) < 0)
        {
            return null;
        }

        if (model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { IsStatic: false } method)
        {
            return method.ContainingType?.ContainingNamespace?.ToDisplayString() is { } space && (space == "Avalonia" || space.StartsWith("Avalonia.", StringComparison.Ordinal))
                ? new Move(name, Of(method.ContainingType, "ScrollViewer"), Of(method.ContainingType, "DataGrid"), Brings(name, Of(method.ContainingType, "ItemsControl")))
                : null;
        }

        if (name == "BringIntoView" && model.GetSymbolInfo(invocation).Symbol is null)
        {
            return new Move(name, false, false, true);
        }

        return targets.Unresolved(receiver) is { } element
            ? new Move(name, element.Name.LocalName == "ScrollViewer" || Of(StyleSelectors.Type(compilation, element.Name.LocalName), "ScrollViewer"), element.Name.LocalName == "DataGrid" || Of(StyleSelectors.Type(compilation, element.Name.LocalName), "DataGrid"), Brings(name, element.Name.LocalName == "ItemsControl" || Of(StyleSelectors.Type(compilation, element.Name.LocalName), "ItemsControl")))
            : null;
    }

    /// <summary>Whether an assignment sets a scroll viewer's <c>Offset</c>, on a viewer the compilation resolves or on an element of the XAML by its name.</summary>
    private static bool Scrolls(Compilation compilation, SemanticModel model, HandlerTargets targets, AssignmentExpressionSyntax assignment) =>
        assignment.Left is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Offset" } member
        && (model.GetSymbolInfo(member).Symbol is IPropertySymbol property
            ? Of(property.ContainingType, "ScrollViewer") && property.ContainingType.ContainingNamespace?.ToDisplayString().StartsWith("Avalonia", StringComparison.Ordinal) == true
            : targets.Unresolved(member.Expression) is { } element && (element.Name.LocalName == "ScrollViewer" || Of(StyleSelectors.Type(compilation, element.Name.LocalName), "ScrollViewer")));

    private static bool Of(INamedTypeSymbol? type, string name)
    {
        for (; type is not null; type = type.BaseType)
        {
            if (type.Name == name)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether the call runs as the page loads: in a lambda subscribed to <c>Loaded</c> or <c>AttachedToVisualTree</c>
    /// (or nested in one, as a <c>Dispatcher</c> post), in a method the class or its XAML subscribes to one, or in their
    /// overrides.
    /// </summary>
    private static bool OnLoad(SemanticModel model, ClassDeclarationSyntax type, SyntaxNode call, HandlerTargets targets)
    {
        foreach (var node in call.Ancestors())
        {
            if (node is AnonymousFunctionExpressionSyntax lambda && Subscribed(model, lambda))
            {
                return true;
            }

            if (node is MethodDeclarationSyntax method)
            {
                return Array.IndexOf(LoadOverrides, method.Identifier.ValueText) >= 0 && method.Modifiers.Any(SyntaxKind.OverrideKeyword)
                    || targets.Subscribes(Loads, method.Identifier.ValueText)
                    || (model.GetDeclaredSymbol(method) is { } declared && type.DescendantNodes().OfType<AssignmentExpressionSyntax>()
                        .Any(assignment => LoadSubscription(model, assignment) && model.GetSymbolInfo(assignment.Right) is var info
                            && SymbolEqualityComparer.Default.Equals(info.Symbol ?? info.CandidateSymbols.FirstOrDefault(), declared)));
            }

            if (node is ConstructorDeclarationSyntax or ClassDeclarationSyntax)
            {
                return false;
            }
        }

        return false;
    }

    private static bool Subscribed(SemanticModel model, AnonymousFunctionExpressionSyntax lambda) =>
        lambda.Parent is AssignmentExpressionSyntax assignment && assignment.Right == lambda && LoadSubscription(model, assignment);

    private static bool LoadSubscription(SemanticModel model, AssignmentExpressionSyntax assignment) =>
        assignment.IsKind(SyntaxKind.AddAssignmentExpression) && model.GetSymbolInfo(assignment.Left).Symbol switch
        {
            IEventSymbol subscribed => Array.IndexOf(Loads, subscribed.Name) >= 0,
            null => assignment.Left is MemberAccessExpressionSyntax member && Array.IndexOf(Loads, member.Name.Identifier.ValueText) >= 0
                && model.GetSymbolInfo(member.Expression).Symbol is null,
            _ => false,
        };

    /// <summary>Whether the call raises Avalonia's request to bring an element into view, which the web follows: <c>BringIntoView</c>, or a list's <c>ScrollIntoView</c> (a data grid scrolls itself instead).</summary>
    private static bool Brings(string name, bool onItemsControl) => name == "BringIntoView" || (name == "ScrollIntoView" && onItemsControl);

    /// <summary>A call that moves the focus or the scroll: its method's name, whether it is a scroll viewer's or a data grid's, and whether the web follows it as a request to bring an element into view.</summary>
    private sealed class Move(string name, bool onScrollViewer, bool onDataGrid, bool bringsIntoView)
    {
        public string Name { get; } = name;

        public bool OnDataGrid { get; } = onDataGrid;

        public bool OnScrollViewer { get; } = onScrollViewer;

        public bool BringsIntoView { get; } = bringsIntoView;
    }
}

/// <summary>A call that moves the focus or the scroll: the site the web follows it by, or why it does not.</summary>
internal sealed class ViewCall(Location location, string call, HandlerTarget? site, string? reason)
{
    public Location Location { get; } = location;

    public string Call { get; } = call;

    public HandlerTarget? Site { get; } = site;

    public string? Reason { get; } = reason;

    /// <summary>The subscription of a handler whose event the web no longer needs to send, the call being all it does (<see cref="ScrollFollows"/>).</summary>
    public Location? Quiets { get; set; }
}
