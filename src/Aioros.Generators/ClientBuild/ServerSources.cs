using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Aioros.Generators.ClientBuild;

/// <summary>
/// The server files a client build leaves out of its compilation (<c>*.Loader.cs</c>, <c>*.Server.cs</c>, <c>Server/</c>),
/// which MSBuild passes back as additional files marked <c>AiorosServerSource</c>. The generators parse them into an
/// analysis-only compilation: the loaders' signatures, the <c>AddServerFunction</c> registrations and the attributes of the
/// implementations bind, so the client gets the same stubs, codecs and contracts as the server, while the bodies, whose
/// server-only types do not resolve, are never compiled.
/// </summary>
internal sealed class ServerSources(bool clientBuild, ImmutableArray<(string Path, string Text)> files) : IEquatable<ServerSources>
{
    private const string Metadata = "build_metadata.AdditionalFiles.AiorosServerSource";

    public bool ClientBuild { get; } = clientBuild;

    public ImmutableArray<(string Path, string Text)> Files { get; } = files;

    public static IncrementalValueProvider<ServerSources> Provider(IncrementalGeneratorInitializationContext context) =>
        context.AdditionalTextsProvider
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Where(static pair => pair.Right.GetOptions(pair.Left).TryGetValue(Metadata, out var value) && string.Equals(value, "true", StringComparison.OrdinalIgnoreCase))
            .Select(static (pair, cancellationToken) => (pair.Left.Path, Text: pair.Left.GetText(cancellationToken)?.ToString() ?? string.Empty))
            .Collect()
            .Combine(context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
                options.GlobalOptions.TryGetValue("build_property.AiorosClientBuild", out var value) && string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)))
            .Select(static (pair, _) => new ServerSources(pair.Right, pair.Right ? pair.Left : []));

    /// <summary>The same server files as an analyzer sees them, so that it judges the registrations they hold in a client build too.</summary>
    public static ServerSources Read(AnalyzerOptions options, CancellationToken cancellationToken)
    {
        var clientBuild = options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue("build_property.AiorosClientBuild", out var value) && string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
        return new ServerSources(clientBuild, clientBuild
            ? [.. options.AdditionalFiles
                .Where(file => options.AnalyzerConfigOptionsProvider.GetOptions(file).TryGetValue(Metadata, out var marked) && string.Equals(marked, "true", StringComparison.OrdinalIgnoreCase))
                .Select(file => (file.Path, file.GetText(cancellationToken)?.ToString() ?? string.Empty))]
            : []);
    }

    /// <summary>The compilation with the server files added for analysis; the compilation itself outside a client build.</summary>
    public Compilation Augment(Compilation compilation)
    {
        if (Files.IsDefaultOrEmpty)
        {
            return compilation;
        }

        var options = compilation.SyntaxTrees.FirstOrDefault()?.Options as CSharpParseOptions ?? CSharpParseOptions.Default;
        return compilation.AddSyntaxTrees(Files.Select(file => CSharpSyntaxTree.ParseText(file.Text, options, file.Path)));
    }

    /// <summary>Where a generator working on <paramref name="augmented"/> writes, reporting only what lies in <paramref name="compilation"/>.</summary>
    public static GeneratorOutput Output(SourceProductionContext context, Compilation compilation, Compilation augmented) =>
        new(context, ReferenceEquals(compilation, augmented) ? null : compilation);

    public bool Equals(ServerSources? other) =>
        other is not null && ClientBuild == other.ClientBuild && Files.SequenceEqual(other.Files);

    public override bool Equals(object? obj) => Equals(obj as ServerSources);

    public override int GetHashCode() => Files.Length * 2 + (ClientBuild ? 1 : 0);
}
