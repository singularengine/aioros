using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Aioros.Generators.Pages;

/// <summary>
/// The projects an app references, as the build passes them to the generators (<c>Aioros.targets</c>): each project's
/// compiler arguments (an additional file marked <c>AiorosReferencedProject</c>) and its C# sources (marked
/// <c>AiorosReferencedSource</c>), both with the project's path. Each is bound in a compilation of its own, as the
/// project's compiler bound it: its preprocessor symbols, language version, nullable context and global usings, against
/// the app's references the project names, never with the app's code. A project's compilation is built the first time
/// the proof of a command reaches one of its types, and kept while the projects and the app's references are unchanged.
/// </summary>
internal sealed class ReferencedProjects : IEquatable<ReferencedProjects>
{
    private const string Metadata = "build_metadata.AdditionalFiles.";

    private static readonly string[] Generated = ["CS0103", "CS0117", "CS1061", "CS0759", "CS8050", "CS8795", "CS9248"];

    private static readonly string[] Read = ["define", "d", "langversion", "nullable", "unsafe", "checked", "features", "reference", "r", "out", "target", "t", "platform"];

    private readonly ImmutableArray<Project> _projects;

    private readonly ImmutableArray<(MetadataReference Reference, string Name)> _references;

    private ImmutableDictionary<string, Compilation?> _compilations = ImmutableDictionary<string, Compilation?>.Empty;

    private ReferencedProjects(ImmutableArray<Project> projects, ImmutableArray<(MetadataReference Reference, string Name)> references)
    {
        _projects = projects;
        _references = references;
    }

    public static ReferencedProjects None { get; } = new([], []);

    /// <summary>The referenced projects and the app's references by assembly name, in an incremental step of their own.</summary>
    public static IncrementalValueProvider<ReferencedProjects> Provider(IncrementalGeneratorInitializationContext context)
    {
        var files = context.AdditionalTextsProvider.Combine(context.AnalyzerConfigOptionsProvider)
            .Select(static (pair, cancellationToken) => Describe(pair.Left, pair.Right.GetOptions(pair.Left), cancellationToken))
            .Where(static entry => entry.Project.Length > 0)
            .Collect();
        var references = context.CompilationProvider.Select(static (compilation, _) => References(compilation));
        return files.Combine(references).Select(static (pair, _) => new ReferencedProjects(Projects(pair.Left), pair.Right));
    }

    /// <summary>
    /// The compilation of the referenced project that builds the assembly of this name, or nothing when no referenced
    /// project with sources builds it or its arguments cannot be read.
    /// </summary>
    public Compilation? Compilation(string assembly, CancellationToken cancellationToken)
    {
        if (_compilations.TryGetValue(assembly, out var known))
        {
            return known;
        }

        var built = _projects.FirstOrDefault(project => project.Assembly == assembly) is { } found ? Build(found, cancellationToken) : null;
        return ImmutableInterlocked.GetOrAdd(ref _compilations, assembly, built);
    }

    /// <summary>Whether a referenced project builds the assembly of this name, so its code is read from the project's sources and never judged by the assembly.</summary>
    public bool Builds(string assembly) => _projects.Any(project => project.Assembly == assembly);

    /// <summary>The compilations of the referenced projects that reference the assembly of this name: the code that may implement or override its members.</summary>
    public IEnumerable<Compilation> Referencing(string assembly, CancellationToken cancellationToken) =>
        _projects.Where(project => project.Names.Contains(assembly, StringComparer.OrdinalIgnoreCase))
            .Select(project => Compilation(project.Assembly, cancellationToken))
            .OfType<Compilation>();

    /// <summary>The built compilation of a referenced project that holds this tree.</summary>
    public Compilation? Owning(SyntaxTree tree) =>
        _compilations.Values.OfType<Compilation>().FirstOrDefault(compilation => compilation.ContainsSyntaxTree(tree));

    public bool Equals(ReferencedProjects? other) =>
        other is not null && _projects.SequenceEqual(other._projects)
        && _references.Length == other._references.Length && _references.Zip(other._references, (left, right) => ReferenceEquals(left.Reference, right.Reference)).All(same => same);

    public override bool Equals(object? obj) => Equals(obj as ReferencedProjects);

    public override int GetHashCode() => _projects.Length;

    private CSharpCompilation? Build(Project project, CancellationToken cancellationToken)
    {
        var arguments = CSharpCommandLineParser.Default.Parse(project.Switches, project.Directory, sdkDirectory: null);
        if (arguments.Errors.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
        {
            return null;
        }

        var parse = arguments.ParseOptions.WithDocumentationMode(DocumentationMode.None);
        var compilation = CSharpCompilation.Create(
            project.Assembly,
            project.Sources.Select(source => CSharpSyntaxTree.ParseText(source.Text, parse, source.Path, cancellationToken: cancellationToken)),
            _references.Where(reference => reference.Name != project.Assembly && project.Names.Contains(reference.Name, StringComparer.OrdinalIgnoreCase)).Select(reference => reference.Reference),
            arguments.CompilationOptions.WithOutputKind(OutputKind.DynamicallyLinkedLibrary).WithMainTypeName(null));
        return compilation.GetDeclarationDiagnostics(cancellationToken).Any(Misbound) ? null : compilation;
    }

    /// <summary>
    /// Whether an error is not one a project's compilation has only because the members its other generators write are
    /// missing (a name, member or partial part another generator writes, or an initializer on a partial property it implements: <c>CS0103</c>, <c>CS0117</c>, <c>CS1061</c>, <c>CS8050</c>,
    /// <c>CS0759</c>, <c>CS8795</c>, <c>CS9248</c>): the code that names those does not bind, and the proof does not
    /// follow it. Any other error means the generator does not bind the project as its compiler did.
    /// </summary>
    public static bool Misbound(Diagnostic diagnostic) => diagnostic.Severity == DiagnosticSeverity.Error && !Generated.Contains(diagnostic.Id);

    private static ImmutableArray<(MetadataReference Reference, string Name)> References(Compilation compilation) =>
        [.. compilation.References
            .Select(reference => (Reference: reference, Name: (compilation.GetAssemblyOrModuleSymbol(reference) as IAssemblySymbol)?.Name ?? string.Empty))
            .Where(reference => reference.Name.Length > 0)];

    private static (string Project, string? Path, string Text) Describe(AdditionalText text, AnalyzerConfigOptions options, CancellationToken cancellationToken)
    {
        if (options.TryGetValue(Metadata + "AiorosReferencedProject", out var project) && project.Length > 0)
        {
            return (project, null, text.GetText(cancellationToken)?.ToString() ?? string.Empty);
        }

        return options.TryGetValue(Metadata + "AiorosReferencedSource", out var source) && source.Length > 0 && text.Path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
            ? (source, text.Path, text.GetText(cancellationToken)?.ToString() ?? string.Empty)
            : (string.Empty, null, string.Empty);
    }

    private static ImmutableArray<Project> Projects(ImmutableArray<(string Project, string? Path, string Text)> entries) =>
        [.. entries.Where(entry => entry.Path is null)
            .GroupBy(entry => entry.Project, StringComparer.Ordinal)
            .Select(group => (Path: group.Key, Arguments: Arguments(group.First().Text)))
            .Where(project => Output(project.Arguments).Length > 0)
            .Select(project => new Project(
                Output(project.Arguments),
                System.IO.Path.GetDirectoryName(project.Path) ?? string.Empty,
                project.Arguments,
                [.. project.Arguments.Where(argument => Switch(argument) is "reference" or "r").SelectMany(Values).Select(System.IO.Path.GetFileNameWithoutExtension).OfType<string>()],
                [.. entries.Where(entry => entry.Path is not null && entry.Project == project.Path).Select(entry => (entry.Path!, entry.Text)).OrderBy(entry => entry.Item1, StringComparer.Ordinal)]))
            .OrderBy(project => project.Assembly, StringComparer.Ordinal)];

    /// <summary>The compiler arguments the generator reads, one per line as the build writes them: those that shape parsing and binding, never one that names a file to open.</summary>
    private static ImmutableArray<string> Arguments(string text) =>
        [.. text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(line => line.Trim()).Where(line => Read.Contains(Switch(line), StringComparer.Ordinal))];

    private static string Switch(string argument) =>
        argument.Length > 1 && argument[0] is '/' or '-' ? argument.Substring(1).Split(':', '+', '-')[0].ToLowerInvariant() : string.Empty;

    private static IEnumerable<string> Values(string argument) =>
        argument.IndexOf(':') is var colon and > 0
            ? argument.Substring(colon + 1).Split(',', ';').Select(value => value.Trim('"')).Select(value => value.IndexOf('=') is var equals and > 0 ? value.Substring(equals + 1) : value).Where(value => value.Length > 0)
            : [];

    private static string Output(ImmutableArray<string> arguments) =>
        arguments.Where(argument => Switch(argument) == "out").SelectMany(Values).Select(System.IO.Path.GetFileNameWithoutExtension).LastOrDefault() ?? string.Empty;

    private sealed class Project(string assembly, string directory, ImmutableArray<string> arguments, ImmutableArray<string> references, ImmutableArray<(string Path, string Text)> sources) : IEquatable<Project>
    {
        public string Assembly { get; } = assembly;

        public string Directory { get; } = directory;

        public ImmutableArray<string> Switches { get; } = arguments;

        public ImmutableArray<string> Names { get; } = references;

        public ImmutableArray<(string Path, string Text)> Sources { get; } = sources;

        public bool Equals(Project? other) =>
            other is not null && Assembly == other.Assembly && Directory == other.Directory && Switches.SequenceEqual(other.Switches) && Sources.SequenceEqual(other.Sources);

        public override bool Equals(object? obj) => Equals(obj as Project);

        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Assembly);
    }
}
