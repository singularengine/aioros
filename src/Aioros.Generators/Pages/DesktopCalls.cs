using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Aioros.Generators.Pages;

/// <summary>
/// The calls of a page's or a control's code, and the elements of the app's XAML, that only the desktop has: a file dialog
/// of the storage provider, an animation run from code or set on a composition visual, a second window, the application's shutdown, a tray icon. The
/// page's code runs on the server, where none of them reaches the visitor, so each is reported (<c>AIOROS071</c>) with
/// what the web offers instead, as the code-behind decision says: a loud diagnostic, never a silent no-op.
/// </summary>
internal static class DesktopCalls
{
    private static readonly string[] Names = ["SaveFilePickerAsync", "OpenFilePickerAsync", "OpenFolderPickerAsync", "RunAsync", "Shutdown", "TryShutdown", "Window", "TrayIcon", "ImplicitAnimations", "StartAnimation"];

    private const string Composition = "Avalonia.Rendering.Composition";

    private const string Composited = "the compositor animates the desktop's render thread, which the visitor's browser does not have, and the web moves no item from its old place to its new one; declare the motion in XAML (Transitions, Style.Animations), or animate a whole navigation with a:Web.TransitionName";

    private const string Runs = "the page's code runs on the server";

    private const string Storage = "Avalonia.Platform.Storage";

    public static void Report(GeneratorOutput output, Compilation compilation, INamedTypeSymbol interactive, ImmutableArray<(string Path, string Text)> files)
    {
        var window = compilation.GetTypeByMetadataName("Avalonia.Controls.Window");
        foreach (var (node, call, reason) in InCode(compilation, interactive, window, output.CancellationToken))
        {
            output.ReportDiagnostic(Diagnostic.Create(Diagnostics.DesktopCall, node.GetLocation(), call, reason));
        }

        foreach (var (path, tray) in files.Where(static file => file.Text.IndexOf("TrayIcon", StringComparison.Ordinal) >= 0)
            .SelectMany(static file => (StyleSelectors.Root(file.Text)?.DescendantsAndSelf() ?? []).Where(static element => element.Name.LocalName == "TrayIcon").Select(element => (file.Path, element))))
        {
            output.ReportDiagnostic(Diagnostic.Create(Diagnostics.DesktopCall, At(path, tray), "TrayIcon", "a tray icon and its native menu are the desktop's, and the browser shows none; put what it offers on a page"));
        }
    }

    /// <summary>The desktop's calls in the code of the app's pages and controls, windows aside.</summary>
    private static IEnumerable<(SyntaxNode Node, string Call, string Reason)> InCode(Compilation compilation, INamedTypeSymbol interactive, INamedTypeSymbol? window, System.Threading.CancellationToken cancellationToken)
    {
        foreach (var tree in compilation.SyntaxTrees.Where(tree => tree.GetText(cancellationToken).ToString() is var text && Names.Any(name => text.IndexOf(name, StringComparison.Ordinal) >= 0)))
        {
            var model = compilation.GetSemanticModel(tree);
            var types = tree.GetRoot(cancellationToken).DescendantNodes().OfType<ClassDeclarationSyntax>()
                .Where(type => model.GetDeclaredSymbol(type, cancellationToken) is { } owner && StyleSelectors.Is(owner, interactive) && (window is null || !StyleSelectors.Is(owner, window)));
            foreach (var node in types.SelectMany(static type => type.DescendantNodes()))
            {
                if (Judge(model, window, node) is { } found)
                {
                    yield return (node, found.Call, found.Reason);
                }
            }
        }
    }

    private static (string Call, string Reason)? Judge(SemanticModel model, INamedTypeSymbol? window, SyntaxNode node) => node switch
    {
        ObjectCreationExpressionSyntax creation when window is not null && model.GetTypeInfo(creation).Type is INamedTypeSymbol created && StyleSelectors.Is(created, window) =>
            ("new " + created.Name + "()", "the web shows one page in the visitor's tab and opens no second window; show its content as a page to navigate to, or as an overlay of this one"),
        AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax target } when model.GetSymbolInfo(target).Symbol is IPropertySymbol { Name: "ImplicitAnimations" } property && InComposition(property.ContainingType) =>
            (property.ContainingType.Name + "." + property.Name, Composited),
        InvocationExpressionSyntax invocation when model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method && Reason(method) is { } reason && !Asked(model, invocation, method) =>
            (method.ContainingType.Name + "." + method.Name + "()", reason),
        _ => null,
    };

    private static bool Asked(SemanticModel model, SyntaxNode call, IMethodSymbol method) =>
        method.ContainingType.ContainingNamespace?.ToDisplayString() == Storage
        && call.FirstAncestorOrSelf<MemberDeclarationSyntax>() is { } member
        && member.DescendantNodes().OfType<IdentifierNameSyntax>().Any(name => name.Identifier.ValueText is "CanOpen" or "CanSave" or "CanPickFolder"
            && model.GetSymbolInfo(name).Symbol is IPropertySymbol { ContainingType.ContainingNamespace: var space } && space.ToDisplayString() == Storage);

    private static string? Reason(IMethodSymbol method) => (method.ContainingType?.ContainingNamespace?.ToDisplayString(), method.Name) switch
    {
        ("Avalonia.Platform.Storage", "OpenFilePickerAsync" or "OpenFolderPickerAsync") =>
            $"{Runs}, which has no window of the visitor's to open a file dialog in, so it finds no file; a FilePicker lets the visitor choose a file the post sends",
        ("Avalonia.Platform.Storage", "SaveFilePickerAsync") =>
            $"{Runs}, which has no window of the visitor's to open a save dialog in, so nothing is saved or offered to the visitor",
        ("Avalonia.Animation", "RunAsync") =>
            $"{Runs}, so the animation plays on the server's copy of the page and the browser shows at most where it ends; declare the motion in XAML (Style.Animations, Transitions, a:Web motion), which the browser plays",
        (Composition, "StartAnimation") => Composited,
        ("Avalonia.Controls.ApplicationLifetimes", "Shutdown" or "TryShutdown") =>
            $"{Runs}, and a visitor's tab is no process of the app's to end; navigate away instead",
        _ => null,
    };

    private static bool InComposition(INamedTypeSymbol? type) => type?.ContainingNamespace?.ToDisplayString() == Composition;

    private static Location At(string file, XElement element)
    {
        var line = (IXmlLineInfo)element;
        var start = line.HasLineInfo() ? new LinePosition(line.LineNumber - 1, line.LinePosition - 1) : default;
        return Location.Create(file, default, new LinePositionSpan(start, new LinePosition(start.Line, start.Character + element.Name.LocalName.Length + 1)));
    }
}
