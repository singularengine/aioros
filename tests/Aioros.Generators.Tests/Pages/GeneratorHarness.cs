using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using Aioros.Generators.Pages;
using Aioros.Pages;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Aioros.Generators.Tests.Pages;

internal sealed class GeneratorHarness
{
    private const string Directory = "/app";

    private readonly List<AdditionalText> _files = [];
    private readonly List<(string Code, string Path)> _sources = [];
    private readonly List<string> _generated = [];
    private readonly List<byte[]> _libraries = [];
    private readonly Dictionary<string, string> _referenced = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<string>> _projects = new(StringComparer.Ordinal);
    private readonly List<string> _names = [];
    private readonly List<string> _server = [];
    private readonly List<string> _boundary = [];
    private readonly Dictionary<string, string> _properties = new(StringComparer.Ordinal) { ["build_property.MSBuildProjectDirectory"] = Directory };
    private MetadataImportOptions _imports = MetadataImportOptions.Public;

    /// <summary>
    /// The app's compilation reads its libraries' internal members too, so a referenced project's compilation never
    /// shares the library symbols the app's compilation binds, as the compiler server does not always share them.
    /// </summary>
    public GeneratorHarness ApartFromReferencedProjects()
    {
        _imports = MetadataImportOptions.Internal;
        return this;
    }

    public GeneratorHarness Property(string name, string value)
    {
        _properties["build_property." + name] = value;
        return this;
    }

    public GeneratorHarness Xaml(string path, string body, string? dataType = null, string extra = "")
    {
        var type = dataType is null ? string.Empty : $" x:DataType=\"vm:{dataType}\"";
        _files.Add(new InMemoryText($"{Directory}/{path}", $"""
            <UserControl xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                         xmlns:a="https://aioros.dev" xmlns:vm="using:App.Models"{type}{extra}>
              {body}
            </UserControl>
            """));
        return this;
    }

    /// <summary>A file the app passes to the generators as is, such as a page's <c>Page.scenarios.json</c>.</summary>
    public GeneratorHarness File(string path, string text)
    {
        _files.Add(new InMemoryText($"{Directory}/{path}", text));
        return this;
    }

    public GeneratorHarness Source(string code, string path = "")
    {
        _sources.Add((code, path.Length == 0 ? string.Empty : $"{Directory}/{path}"));
        return this;
    }

    /// <summary>
    /// A server file a client build leaves out of the compilation (<c>*.Loader.cs</c>, <c>*.Server.cs</c>, <c>Server/</c>),
    /// which the build passes to the generators as an additional file marked <c>AiorosServerSource</c>; with the
    /// <c>AiorosClientBuild</c> property the harness sets.
    /// </summary>
    public GeneratorHarness ServerSource(string path, string code)
    {
        var full = $"{Directory}/{path}";
        _files.Add(new InMemoryText(full, code));
        _server.Add(full);
        return Property("AiorosClientBuild", "true");
    }

    /// <summary>
    /// The description of the app's references MSBuild writes for the boundary analyzer, as an additional file marked
    /// <c>AiorosBoundary</c>: <c>reference|assembly|library|marker</c>, <c>edge|parent|child</c> and <c>server|library</c> lines.
    /// </summary>
    public GeneratorHarness Boundary(params string[] lines)
    {
        var full = $"{Directory}/obj/aioros/boundary.txt";
        _files.Add(new InMemoryText(full, string.Join("\n", lines)));
        _boundary.Add(full);
        return this;
    }

    /// <summary>A source file of a project the app references, which the build passes to the generators as an additional file marked <c>AiorosReferencedSource</c> with the project's path.</summary>
    public GeneratorHarness ReferencedSource(string path, string code, string project = "Shop.Modules")
    {
        var full = $"/library/{project}/{path}";
        _files.Add(new InMemoryText(full, code));
        _referenced[full] = $"/library/{project}/{project}.csproj";
        Referenced(project);
        return this;
    }

    /// <summary>
    /// The compiler arguments of a project the app references, which the build passes as an additional file marked
    /// <c>AiorosReferencedProject</c>: its assembly, the references it compiles against (the harness's other libraries and
    /// the framework) and these arguments.
    /// </summary>
    public GeneratorHarness ReferencedProject(string project, params string[] arguments)
    {
        Referenced(project).AddRange(arguments);
        return this;
    }

    private List<string> Referenced(string project)
    {
        if (!_projects.TryGetValue(project, out var arguments))
        {
            _projects[project] = arguments = [$"/out:obj/Debug/{project}.dll", "/nullable:enable", "/langversion:preview"];
        }

        return arguments;
    }

    /// <summary>Code another source generator adds, which the generators under test cannot see but the app compiles with.</summary>
    public GeneratorHarness Generated(string code)
    {
        _generated.Add(code);
        return this;
    }

    /// <summary>An assembly the app references, compiled from this code, whose types the generators see only as metadata.</summary>
    public GeneratorHarness Library(string name, string code, Libraries references = Libraries.All) => Library(name, [code], references);

    /// <summary>An assembly the app references, compiled from these files.</summary>
    public GeneratorHarness Library(string name, string[] files, Libraries references)
    {
        var library = CSharpCompilation.Create(
            name,
            files.Select(code => CSharpSyntaxTree.ParseText(code, cancellationToken: TestContext.Current.CancellationToken)),
            references switch
            {
                Libraries.Framework => Framework(),
                Libraries.Abstractions => Framework().Append(MetadataReference.CreateFromFile(typeof(Aioros.Icons.IIconSet).Assembly.Location)),
                Libraries.FrameworkAndLibraries => Framework().Concat(_libraries.Select(image => MetadataReference.CreateFromImage(image))),
                _ => References(),
            },
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        using var stream = new MemoryStream();
        var emitted = library.Emit(stream, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));
        _libraries.Add(stream.ToArray());
        _names.Add(name);
        return this;
    }

    public GeneratorResult Run()
    {
        var compilation = CSharpCompilation.Create(
            "App",
            _sources.Select(source => CSharpSyntaxTree.ParseText(source.Code, path: source.Path, cancellationToken: TestContext.Current.CancellationToken)),
            References().Concat(_libraries.Select(image => MetadataReference.CreateFromImage(image))),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable, metadataImportOptions: _imports));
        var projects = _projects.Select(project => (Path: $"/library/{project.Key}/obj/aioros.rsp", Project: $"/library/{project.Key}/{project.Key}.csproj", Text: string.Join("\n", project.Value
            .Concat(_names.Where(name => name != project.Key).Select(name => $"/reference:/refs/{name}.dll"))
            .Concat(((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Select(path => "/reference:" + path))
            .Append($"/library/{project.Key}/Model.cs")))).ToList();
        var metadata = Metadata(projects.ToDictionary(project => project.Path, project => ("AiorosReferencedProject", project.Project), StringComparer.Ordinal));

        var driver = CSharpGeneratorDriver.Create(
            [new PageRegistryGenerator().AsSourceGenerator(), new Aioros.Generators.Functions.ServerFunctionGenerator().AsSourceGenerator(), new Aioros.Generators.Navigation.NavigationGenerator().AsSourceGenerator()],
            _files.Concat(projects.Select(project => new InMemoryText(project.Path, project.Text))),
            optionsProvider: new Options(_properties, metadata));
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics, TestContext.Current.CancellationToken);
        output = output.AddSyntaxTrees(_generated.Select(code => CSharpSyntaxTree.ParseText(code, cancellationToken: TestContext.Current.CancellationToken)));
        return new GeneratorResult(output, diagnostics, _libraries);
    }

    private Dictionary<string, (string Name, string Value)> Metadata(Dictionary<string, (string Name, string Value)> metadata)
    {
        foreach (var source in _referenced)
        {
            metadata[source.Key] = ("AiorosReferencedSource", source.Value);
        }

        foreach (var server in _server)
        {
            metadata[server] = ("AiorosServerSource", "true");
        }

        foreach (var boundary in _boundary)
        {
            metadata[boundary] = ("AiorosBoundary", "true");
        }

        return metadata;
    }

    public Task<ImmutableArray<Diagnostic>> AnalyzeAsync() => AnalyzeAsync(new Aioros.Generators.SharedState.SharedStateAnalyzer());

    public async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(DiagnosticAnalyzer analyzer)
    {
        var compilation = CSharpCompilation.Create(
            "App",
            _sources.Select(source => CSharpSyntaxTree.ParseText(source.Code, path: source.Path, cancellationToken: TestContext.Current.CancellationToken)),
            References().Concat(_libraries.Select(image => MetadataReference.CreateFromImage(image))),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        return await compilation
            .WithAnalyzers([analyzer], new AnalyzerOptions([.. _files], new Options(_properties, Metadata(new Dictionary<string, (string Name, string Value)>(StringComparer.Ordinal)))))
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Runs an analyzer over the compilation the generators produced, as the compiler runs analyzers after the generators.</summary>
    public async Task<ImmutableArray<Diagnostic>> AnalyzeGeneratedAsync(DiagnosticAnalyzer analyzer) =>
        await Run().Compilation
            .WithAnalyzers([analyzer], new AnalyzerOptions([.. _files], new Options(_properties, Metadata(new Dictionary<string, (string Name, string Value)>(StringComparer.Ordinal)))))
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);

    /// <summary>The .NET framework alone, without Aioros's assemblies or Avalonia, for a library that references only the abstractions.</summary>
    private static IEnumerable<MetadataReference> Framework() =>
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(path => Path.GetFileName(path) is var file && (file.StartsWith("System.", StringComparison.Ordinal) || file is "netstandard.dll" or "mscorlib.dll"))
            .Select(path => MetadataReference.CreateFromFile(path));

    private static IEnumerable<MetadataReference> References() =>
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path))
            .Append(MetadataReference.CreateFromFile(typeof(PageDefinition).Assembly.Location))
            .Append(MetadataReference.CreateFromFile(typeof(Aioros.Runtime.Functions.ServerFunctionGroup).Assembly.Location));

    private sealed class InMemoryText(string path, string text) : AdditionalText
    {
        public override string Path { get; } = path;

        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(text);
    }

    private sealed class Options(Dictionary<string, string> properties, Dictionary<string, (string Name, string Value)> metadata) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new Values(properties);

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) =>
            metadata.TryGetValue(textFile.Path, out var marked)
                ? new Values(new Dictionary<string, string>(properties, StringComparer.Ordinal) { ["build_metadata.AdditionalFiles." + marked.Name] = marked.Value })
                : GlobalOptions;
    }

    private sealed class Values(Dictionary<string, string> properties) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, out string value) => properties.TryGetValue(key, out value!);
    }
}

internal sealed class GeneratorResult(Compilation compilation, ImmutableArray<Diagnostic> diagnostics, IReadOnlyList<byte[]>? libraries = null)
{
    public Compilation Compilation => compilation;

    public ImmutableArray<Diagnostic> Diagnostics { get; } = diagnostics;

    public IEnumerable<string> Sources => compilation.SyntaxTrees.Select(tree => tree.ToString());

    public ImmutableArray<Diagnostic> WarningsAsErrors() =>
        [.. compilation.WithOptions(compilation.Options.WithGeneralDiagnosticOption(ReportDiagnostic.Error))
            .GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)];

    public Assembly Load()
    {
        using var stream = new MemoryStream();
        var emitted = compilation.Emit(stream, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics));
        stream.Position = 0;
        var context = new AssemblyLoadContext("generated", isCollectible: true);
        foreach (var library in libraries ?? [])
        {
            context.LoadFromStream(new MemoryStream(library));
        }

        return context.LoadFromStream(stream);
    }

    public ImmutableArray<PageDefinition> Pages(out Assembly assembly)
    {
        assembly = Load();
        var registry = assembly.GetType("Aioros.Generated.AiorosPages")!;
        return (ImmutableArray<PageDefinition>)registry.GetProperty("All")!.GetValue(null)!;
    }

    public Type? ApplicationType() =>
        ((Func<Type>?)Load().GetType("Aioros.Generated.AiorosPages")!.GetProperty("ApplicationType")!.GetValue(null))?.Invoke();
}

internal sealed class Services(params object[] services) : IServiceProvider
{
    public object? GetService(Type serviceType) => services.FirstOrDefault(serviceType.IsInstanceOfType);
}

/// <summary>What a library compiled by the harness references: everything the tests load, the abstractions and the framework, or the framework alone.</summary>
public enum Libraries
{
    All,
    Abstractions,
    Framework,

    /// <summary>The .NET framework and the libraries added before, for a library that references another (one built on Avalonia).</summary>
    FrameworkAndLibraries,
}
