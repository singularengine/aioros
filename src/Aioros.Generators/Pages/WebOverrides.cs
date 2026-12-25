using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// The code of an app's own control that only the desktop runs: an input method it overrides (<c>OnPointerPressed</c>,
/// <c>OnKeyDown</c>), which the browser sends no input to, and a page transition of its own, whose <c>Start</c> animates the
/// desktop's visuals (<c>AIOROS072</c>, <c>AIOROS073</c>). Each is reported where it is declared, as the code-behind
/// decision asks: a loud diagnostic, never a silent no-op.
/// </summary>
internal static class WebOverrides
{
    private static readonly string[] Inputs =
        ["OnPointerPressed", "OnPointerMoved", "OnPointerReleased", "OnPointerWheelChanged", "OnPointerCaptureLost", "OnPointerEntered", "OnPointerExited", "OnKeyDown", "OnKeyUp", "OnTextInput", "OnGotFocus", "OnLostFocus"];

    private const string Range = "Avalonia.Controls.Primitives.RangeBase";

    public static void Report(GeneratorOutput output, Compilation compilation, INamedTypeSymbol interactive)
    {
        var window = compilation.GetTypeByMetadataName("Avalonia.Controls.Window");
        var range = compilation.GetTypeByMetadataName(Range);
        var transition = compilation.GetTypeByMetadataName("Avalonia.Animation.IPageTransition");
        foreach (var (node, owner) in Types(compilation, output.CancellationToken))
        {
            if (StyleSelectors.Is(owner, interactive) && (window is null || !StyleSelectors.Is(owner, window)))
            {
                var ranged = range is not null && StyleSelectors.Is(owner, range);
                foreach (var name in node.Members.OfType<MethodDeclarationSyntax>().Where(static method => method.Modifiers.Any(static modifier => modifier.ValueText == "override")).Select(static method => method.Identifier).Where(static name => Array.IndexOf(Inputs, name.ValueText) >= 0))
                {
                    output.ReportDiagnostic(Diagnostic.Create(Diagnostics.InputOverride, name.GetLocation(), owner.Name + "." + name.ValueText, Reason(ranged)));
                }
            }

            if (transition is not null && owner.AllInterfaces.Contains(transition, SymbolEqualityComparer.Default))
            {
                output.ReportDiagnostic(Diagnostic.Create(Diagnostics.OwnTransition, node.Identifier.GetLocation(), owner.Name));
            }
        }
    }

    private static string Reason(bool ranged) => ranged
        ? "the web writes a range control of the app's as its template over a native range input, which the visitor drags, steps with the arrow keys and the wheel, and which posts its Value, so what the override does to the value happens in the browser by itself and anything else it does is lost"
        : "the browser sends no pointer, key or focus input to a control's override; handle Tapped, DoubleTapped, KeyUp, PointerEntered or PointerExited as an event, which the server's handler runs, give a button a Command, or show the effect with styles (:pointerover, :pressed, :focus)";

    private static IEnumerable<(ClassDeclarationSyntax Node, INamedTypeSymbol Owner)> Types(Compilation compilation, CancellationToken cancellationToken)
    {
        foreach (var tree in compilation.SyntaxTrees.Where(tree => tree.GetText(cancellationToken).ToString() is var text && (text.IndexOf("override", StringComparison.Ordinal) >= 0 || text.IndexOf("IPageTransition", StringComparison.Ordinal) >= 0)))
        {
            var model = compilation.GetSemanticModel(tree);
            foreach (var node in tree.GetRoot(cancellationToken).DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (model.GetDeclaredSymbol(node, cancellationToken) is INamedTypeSymbol owner)
                {
                    yield return (node, owner);
                }
            }
        }
    }
}
