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
/// The C# sources of the projects an app references, which the build passes to the generators as additional files
/// marked <c>AiorosReferencedSource</c> (<c>Aioros.targets</c>), read in one semantic model with the app's code: the
/// projects' assemblies are taken out of the app's references and their sources added, so a view model of a referenced
/// project is read as the app's own instead of being judged by its assembly as a whole.
/// </summary>
internal static class ReferencedCode
{
    /// <summary>The additional file's metadata that marks a referenced project's source.</summary>
    public const string Metadata = "build_metadata.AdditionalFiles.AiorosReferencedSource";

    private static readonly string[] Unread = ["CS0012", "CS0101", "CS0104", "CS0111", "CS0121", "CS0229", "CS0234", "CS0246", "CS0433"];

    /// <summary>
    /// The app's compilation with the referenced projects' sources in place of their assemblies, or the app's own when
    /// there are none or when they do not bind faithfully there (a type or namespace not found, an ambiguous or twice
    /// declared name): what the generator cannot read as the project's compiler did is judged by its assembly again.
    /// </summary>
    public static Compilation Merge(Compilation app, ImmutableArray<(string Path, string Text)> sources, CancellationToken cancellationToken)
    {
        if (sources.IsDefaultOrEmpty)
        {
            return app;
        }

        var options = app.SyntaxTrees.FirstOrDefault()?.Options as CSharpParseOptions ?? CSharpParseOptions.Default;
        var trees = sources.Select(source => CSharpSyntaxTree.ParseText(source.Text, options, source.Path, cancellationToken: cancellationToken)).ToList();
        var assemblies = new HashSet<IAssemblySymbol>(trees.SelectMany(tree => Declared(tree, cancellationToken))
            .Select(name => app.GetTypeByMetadataName(name)?.ContainingAssembly)
            .OfType<IAssemblySymbol>()
            .Where(assembly => !SymbolEqualityComparer.Default.Equals(assembly, app.Assembly)), SymbolEqualityComparer.Default);
        if (assemblies.Count == 0)
        {
            return app;
        }

        var merged = app.RemoveReferences(app.References.Where(reference => app.GetAssemblyOrModuleSymbol(reference) is IAssemblySymbol assembly && assemblies.Contains(assembly))).AddSyntaxTrees(trees);
        return trees.Any(tree => merged.GetSemanticModel(tree).GetDiagnostics(cancellationToken: cancellationToken).Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error && Unread.Contains(diagnostic.Id)))
            ? app
            : merged;
    }

    private static IEnumerable<string> Declared(SyntaxTree tree, CancellationToken cancellationToken) =>
        tree.GetRoot(cancellationToken).DescendantNodes(node => node is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
            .OfType<BaseTypeDeclarationSyntax>()
            .Select(MetadataName);

    private static string MetadataName(BaseTypeDeclarationSyntax type)
    {
        var arity = type is TypeDeclarationSyntax { TypeParameterList.Parameters.Count: > 0 and var count } ? "`" + count.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty;
        var space = string.Join(".", type.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(declaration => declaration.Name.ToString()));
        return (space.Length == 0 ? string.Empty : space + ".") + type.Identifier.ValueText + arity;
    }
}
