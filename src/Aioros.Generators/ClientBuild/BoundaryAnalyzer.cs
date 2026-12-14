using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Aioros.Generators.ClientBuild;

/// <summary>
/// Reports client code that would not exist in the installed client: a use of a type or member declared only in server
/// files, or of an assembly only the server references bring, a use of a known server-only library, and a client
/// reference that brings a server reference anyway. It runs in every build, so the editor shows it while the code is
/// written rather than when the installer is built. An error in every app; a warning under the transitional
/// <c>&lt;AiorosClient&gt;false&lt;/AiorosClient&gt;</c>, which is itself reported.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BoundaryAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor ServerOnlyInClient = new(
        "AIOROS049",
        "Client code uses server-only code",
        "'{0}' uses '{1}', which is server-only ({2}); it does not exist in the installed client. Call it through a server function, or move this code into a server file (*.Server.cs, *.Loader.cs or the Server/ folder).",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor ServerReferenceLeaks = new(
        "AIOROS050",
        "A client reference brings a server reference",
        "'{0}' is referenced with Aioros=\"Server\", but the client reference '{1}' depends on it ({2}), so the installed client still carries it; mark '{1}' Aioros=\"Server\" too, or remove its dependency on '{0}'",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor ServerLibraryInClient = new(
        "AIOROS061",
        "Client code uses a server-only library",
        "'{0}' uses '{1}' from {2}, a server-only library, which the installed client would carry; move this code into a server file (the Server/ folder, a *.Server.cs file or Program.Server.cs) and reach it through a server function, or mark the package Aioros=\"Client\" if the installed client really uses it, such as a local SQLite database",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor TransitionalSwitch = new(
        "AIOROS062",
        "The client and server boundary is lowered to warnings",
        "<AiorosClient>false</AiorosClient> is transitional: it lowers the client and server boundary's errors (AIOROS046, AIOROS048, AIOROS049, AIOROS050, AIOROS052, AIOROS060, AIOROS061, AIOROS063) to warnings while an app moves to the conventions, and it will be removed at the beta; fix those warnings and remove the property",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor ServerLibraryCarried = new(
        "AIOROS063",
        "A client reference brings a server-only library",
        "{0}, a server-only library, reaches the installed client through {1}, so the installed client would carry it; mark {2} Aioros=\"Server\" if only the server uses it, or Aioros=\"Client\" if the installed client really uses it, such as a local SQLite database",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(ServerOnlyInClient, ServerReferenceLeaks, ServerLibraryInClient, TransitionalSwitch, ServerLibraryCarried);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var boundary = ServerBoundary.Read(start.Compilation, start.Options, start.CancellationToken);
            var severity = Severity(start.Options);
            if (Transitional(start.Options.AnalyzerConfigOptionsProvider.GlobalOptions))
            {
                start.RegisterCompilationEndAction(end => end.ReportDiagnostic(Diagnostic.Create(TransitionalSwitch, Location.None)));
            }

            if (boundary.Closure.Leaks.Count > 0)
            {
                start.RegisterCompilationEndAction(end =>
                {
                    foreach (var (server, path) in boundary.Closure.Leaks)
                    {
                        end.ReportDiagnostic(Diagnostic.Create(ServerReferenceLeaks, Location.None, severity, null, null, server, path.Split(' ')[0], path));
                    }
                });
            }

            if (boundary.Closure.Carried.Count > 0 && Application(start.Options.AnalyzerConfigOptionsProvider.GlobalOptions))
            {
                start.RegisterCompilationEndAction(end =>
                {
                    foreach (var (library, path) in boundary.Closure.Carried)
                    {
                        end.ReportDiagnostic(Diagnostic.Create(ServerLibraryCarried, Location.None, severity, null, null, library, path, path.Split(' ')[0]));
                    }
                });
            }

            if (boundary.Active)
            {
                start.RegisterSemanticModelAction(model => Analyze(model, boundary, severity));
            }
        });
    }

    internal static DiagnosticSeverity Severity(AnalyzerOptions options) => Severity(options.AnalyzerConfigOptionsProvider.GlobalOptions);

    /// <summary>
    /// The severity of a diagnostic the client switch (<c>AiorosClient</c>) governs: an error in every app, and a warning
    /// only when the project sets the transitional <c>&lt;AiorosClient&gt;false&lt;/AiorosClient&gt;</c>.
    /// </summary>
    internal static DiagnosticSeverity Severity(AnalyzerConfigOptions options) =>
        Transitional(options) ? DiagnosticSeverity.Warning : DiagnosticSeverity.Error;

    /// <summary>Whether the project builds an app, which an installed client is built from, rather than a library the app's own build judges.</summary>
    private static bool Application(AnalyzerConfigOptions options) =>
        options.TryGetValue("build_property.OutputType", out var output) && output.Trim() is var kind
        && (string.Equals(kind, "Exe", StringComparison.OrdinalIgnoreCase) || string.Equals(kind, "WinExe", StringComparison.OrdinalIgnoreCase));

    private static bool Transitional(AnalyzerConfigOptions options) =>
        options.TryGetValue("build_property.AiorosClient", out var client) && string.Equals(client.Trim(), "false", StringComparison.OrdinalIgnoreCase);

    private static void Analyze(SemanticModelAnalysisContext context, ServerBoundary boundary, DiagnosticSeverity severity)
    {
        var tree = context.SemanticModel.SyntaxTree;
        if (boundary.IsServerFile(tree))
        {
            return;
        }

        var reported = new HashSet<(int Line, string Why)>();
        foreach (var name in tree.GetRoot(context.CancellationToken).DescendantNodes().OfType<SimpleNameSyntax>())
        {
            if (context.SemanticModel.GetSymbolInfo(name, context.CancellationToken).Symbol is not { } symbol
                || ContractAnalyzer.InContract(name, context.SemanticModel, context.CancellationToken))
            {
                continue;
            }

            var location = name.GetLocation();
            var line = location.GetLineSpan().StartLinePosition.Line;
            if (boundary.Find(symbol) is { } found)
            {
                if (reported.Add((line, found.Why)))
                {
                    context.ReportDiagnostic(Diagnostic.Create(ServerOnlyInClient, location, severity, null, null, Owner(name), found.Name, found.Why));
                }
            }
            else if (boundary.Library(symbol) is { } library
                && !(symbol is IMethodSymbol method && ServerRegistrationAnalyzer.Describe(method) is not null)
                && reported.Add((line, library.Library)))
            {
                context.ReportDiagnostic(Diagnostic.Create(ServerLibraryInClient, location, severity, null, null, Owner(name), library.Name, library.Library));
            }
        }
    }

    private static string Owner(SyntaxNode node) =>
        node.Ancestors().OfType<BaseTypeDeclarationSyntax>().FirstOrDefault()?.Identifier.ValueText
        ?? node.Ancestors().OfType<DelegateDeclarationSyntax>().FirstOrDefault()?.Identifier.ValueText
        ?? Path.GetFileName(node.SyntaxTree.FilePath);
}
