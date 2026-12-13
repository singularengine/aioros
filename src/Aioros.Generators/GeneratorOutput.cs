using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Aioros.Generators;

/// <summary>
/// Where a generator writes its sources and reports its diagnostics. A client build generates against a compilation that
/// also holds the server files it leaves out (<see cref="ClientBuild.ServerSources"/>), and a diagnostic located in one
/// of them belongs to the server build, which compiles the file: Roslyn refuses a location outside the compilation.
/// </summary>
internal readonly struct GeneratorOutput(SourceProductionContext context, Compilation? compiled)
{
    public CancellationToken CancellationToken => context.CancellationToken;

    public static implicit operator GeneratorOutput(SourceProductionContext context) => new(context, null);

    public void AddSource(string hintName, string source) => context.AddSource(hintName, source);

    public void AddSource(string hintName, SourceText source) => context.AddSource(hintName, source);

    public void ReportDiagnostic(Diagnostic diagnostic)
    {
        if (compiled is null || diagnostic.Location.SourceTree is not { } tree || compiled.ContainsSyntaxTree(tree))
        {
            context.ReportDiagnostic(diagnostic);
        }
    }
}
