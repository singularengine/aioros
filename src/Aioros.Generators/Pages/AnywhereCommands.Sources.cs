using System.Linq;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

/// <summary>
/// Where the code a command runs is read: the app's compilation, or the compilation of the referenced project that
/// builds the assembly a symbol comes from (<see cref="ReferencedProjects"/>). A symbol crosses from one to the other by
/// its documentation ID, as Roslyn's own tools carry symbols across compilations.
/// </summary>
internal sealed partial class AnywhereCommands
{
    /// <summary>Whether a symbol is declared in code the generator reads: the app's, or a referenced project's sources.</summary>
    private static bool InApp(ISymbol symbol) => symbol.ContainingAssembly is ISourceAssemblySymbol;

    /// <summary>A type as its code declares it, where the generator reads its code, or the type as the app sees it.</summary>
    private ITypeSymbol Code(ITypeSymbol type) =>
        type is INamedTypeSymbol named && !InApp(named) && !Marked(named) && Project(named.ContainingAssembly) is { } project && Map(named, project) is ITypeSymbol declared
            ? declared
            : type;

    /// <summary>The compilation of the referenced project whose assembly this is, when it references Avalonia (one that does not is judged as a whole).</summary>
    private Compilation? Project(IAssemblySymbol? assembly) =>
        assembly is null || assembly is ISourceAssemblySymbol || IsAvaloniaAssembly(assembly) || !ReferencesAvalonia(assembly)
            ? null
            : _projects.Compilation(assembly.Name, cancellationToken);

    /// <summary>The compilation that declares a symbol of this assembly from source, when the generator reads one.</summary>
    private static Compilation? Owner(IAssemblySymbol assembly) => (assembly as ISourceAssemblySymbol)?.Compilation;

    /// <summary>The symbol that declares the same member in another compilation: the project's own declaration where the compilation is the project's.</summary>
    private static ISymbol? Map(ISymbol symbol, Compilation compilation)
    {
        if (SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, compilation.Assembly))
        {
            return symbol;
        }

        return Id(symbol) is { } id
            ? DocumentationCommentId.GetSymbolsForDeclarationId(id, compilation).FirstOrDefault(candidate => candidate.ContainingAssembly?.Name == symbol.ContainingAssembly?.Name)
            : null;
    }

    private static string? Id(ISymbol symbol) => DocumentationCommentId.CreateDeclarationId(symbol.OriginalDefinition);

    private SemanticModel Model(SyntaxTree tree) =>
        (app.ContainsSyntaxTree(tree) ? app : _projects.Owning(tree) ?? app).GetSemanticModel(tree);

    /// <summary>Whether a referenced project's tree binds, bodies included, as its compiler bound it (<see cref="ReferencedProjects.Misbound"/>); one that does not is not read, so what it declares touches.</summary>
    private bool Readable(SyntaxTree tree)
    {
        if (app.ContainsSyntaxTree(tree))
        {
            return true;
        }

        if (!_readable.TryGetValue(tree, out var readable))
        {
            _readable[tree] = readable = !Model(tree).GetDiagnostics(cancellationToken: cancellationToken)
                .Any(ReferencedProjects.Misbound);
        }

        return readable;
    }
}
