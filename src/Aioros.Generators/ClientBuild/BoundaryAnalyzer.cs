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
/// files, or of an assembly only the server references bring, and a client reference that brings a server reference
/// anyway. It runs in every build, so the editor shows it while the code is written rather than when the installer is
/// built. A warning, and an error once the app declares that it ships a client installer (<c>AiorosClient</c>).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BoundaryAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor ServerOnlyInClient = new(
        "AIOROS049",
        "Client code uses server-only code",
        "'{0}' uses '{1}', which is server-only ({2}); it does not exist in the installed client. Call it through a server function, or move this code into a server file (*.Server.cs, *.Loader.cs or the Server/ folder).",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor ServerReferenceLeaks = new(
        "AIOROS050",
        "A client reference brings a server reference",
        "'{0}' is referenced with Aioros=\"Server\", but the client reference '{1}' depends on it ({2}), so the installed client still carries it; mark '{1}' Aioros=\"Server\" too, or remove its dependency on '{0}'",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(ServerOnlyInClient, ServerReferenceLeaks);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var boundary = ServerBoundary.Read(start.Compilation, start.Options, start.CancellationToken);
            var severity = Severity(start.Options);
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

            if (boundary.Active)
            {
                start.RegisterSemanticModelAction(model => Analyze(model, boundary, severity));
            }
        });
    }

    internal static DiagnosticSeverity Severity(AnalyzerOptions options) => Severity(options.AnalyzerConfigOptionsProvider.GlobalOptions);

    /// <summary>
    /// The severity of a diagnostic the client switch (<c>AiorosClient</c>) raises: an error when it is <c>true</c>, which
    /// the build makes it for an app that declares its client and server boundary, a warning otherwise.
    /// </summary>
    internal static DiagnosticSeverity Severity(AnalyzerConfigOptions options) =>
        options.TryGetValue("build_property.AiorosClient", out var client) && string.Equals(client, "true", StringComparison.OrdinalIgnoreCase)
            ? DiagnosticSeverity.Error
            : DiagnosticSeverity.Warning;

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
                || boundary.Find(symbol) is not { } found
                || ContractAnalyzer.InContract(name, context.SemanticModel, context.CancellationToken))
            {
                continue;
            }

            var location = name.GetLocation();
            if (reported.Add((location.GetLineSpan().StartLinePosition.Line, found.Why)))
            {
                context.ReportDiagnostic(Diagnostic.Create(ServerOnlyInClient, location, severity, null, null, Owner(name), found.Name, found.Why));
            }
        }
    }

    private static string Owner(SyntaxNode node) =>
        node.Ancestors().OfType<BaseTypeDeclarationSyntax>().FirstOrDefault()?.Identifier.ValueText
        ?? node.Ancestors().OfType<DelegateDeclarationSyntax>().FirstOrDefault()?.Identifier.ValueText
        ?? Path.GetFileName(node.SyntaxTree.FilePath);
}
