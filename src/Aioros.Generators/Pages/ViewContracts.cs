using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Aioros.Generators.Pages;

/// <summary>
/// View contracts: a page whose <c>x:DataType</c> is an interface marked <c>[ViewContract]</c> takes the app's one
/// hand-written implementation as its model. In design builds (<c>AiorosDesign</c>) it also gets a mock of the contract,
/// read from scenario JSON by the codecs <see cref="DataCodecs"/> writes, and the contract's <c>[DesignData]</c> fakes, the
/// way Avalonia's <c>Design.DataContext</c> and WPF's <c>d:DesignInstance</c> give a view data that never ships.
/// </summary>
internal sealed class ViewContracts(SourceProductionContext output, Compilation compilation, DataShapes shapes, bool design, IReadOnlyDictionary<string, (string Path, string Text)> scenarios)
{
    public const string Namespace = "Aioros.Generated.Design";
    public const string Suffix = ".scenarios.json";

    private const string ContractAttribute = "Aioros.Pages.ViewContractAttribute";
    private const string FakeAttribute = "Aioros.Pages.DesignDataAttribute";
    private const string MockAttribute = "Aioros.Pages.GeneratedMockAttribute";
    private const string Command = "System.Windows.Input.ICommand";
    private const string Element = "global::System.Text.Json.JsonElement";
    private const string Default = "default";

    private readonly Dictionary<string, INamedTypeSymbol> _contracts = new(StringComparer.Ordinal);
    private readonly Dictionary<INamedTypeSymbol, (string Name, string Code)?> _mocks = new(SymbolEqualityComparer.Default);
    private readonly List<DataShape> _shapes = [];
    private readonly HashSet<string> _unimplemented = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (JsonNode? Root, JsonNode? Error)> _parsed = new(StringComparer.Ordinal);
    private List<INamedTypeSymbol>? _types;

    /// <summary>The data shapes the mocks read, for <see cref="DataCodecs"/> to write their readers.</summary>
    public IEnumerable<DataShape> Shapes => _shapes;

    public const string DesignFile = ".Design.cs";

    /// <summary>The app's view contracts, once every <c>[DesignData]</c> class declared outside a <c>*.Design.cs</c> file is refused (<c>AIOROS039</c>).</summary>
    public static ViewContracts Create(SourceProductionContext output, Compilation compilation, DataShapes shapes, bool design, IEnumerable<(string Path, string Text)> scenarios, string directory)
    {
        var contracts = new ViewContracts(output, compilation, shapes, design, scenarios.GroupBy(file => PageRegistryGenerator.Relative(file.Path, directory), StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal));
        foreach (var fake in contracts.Types().Where(type => type.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == FakeAttribute)))
        {
            foreach (var location in fake.Locations.Where(location => location.IsInSource && !location.SourceTree.FilePath.EndsWith(DesignFile, StringComparison.OrdinalIgnoreCase)))
            {
                output.ReportDiagnostic(Diagnostic.Create(Diagnostics.FakeOutsideDesignFile, location, fake.ToDisplayString(), location.SourceTree!.FilePath));
            }
        }

        return contracts;
    }

    public static bool Is(INamedTypeSymbol? type) =>
        type is { TypeKind: TypeKind.Interface } && type.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == ContractAttribute);

    /// <summary>Whether a type is design data: a <c>[DesignData]</c> fake or a generated mock, never a page's model.</summary>
    public static bool Designed(ITypeSymbol type) =>
        type.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() is FakeAttribute or MockAttribute);

    /// <summary>The page's model for a contract: its one hand-written implementation, or none with a warning naming why.</summary>
    public INamedTypeSymbol? Model(string source, Location at, INamedTypeSymbol contract)
    {
        _contracts[source] = contract;
        var implementations = Implementing(contract).Where(type => !Designed(type)).ToList();
        if (implementations.Count == 1)
        {
            return implementations[0];
        }

        if (implementations.Count == 0)
        {
            _unimplemented.Add(source);
        }

        output.ReportDiagnostic(implementations.Count == 0
            ? Diagnostic.Create(Diagnostics.NoContractImplementation, at, source, contract.ToDisplayString())
            : Diagnostic.Create(Diagnostics.SeveralContractImplementations, at, source, contract.ToDisplayString(), string.Join(", ", implementations.Select(type => type.ToDisplayString()).OrderBy(name => name, StringComparer.Ordinal))));
        return null;
    }

    /// <summary>Checks a contract page's <c>default</c> scenario in a design build: its JSON, its members and their kinds, and that the page has something to render on.</summary>
    public void Check(string source, Location at, bool implemented)
    {
        if (!design || !_contracts.TryGetValue(source, out var contract))
        {
            return;
        }

        var file = ScenarioFile(source);
        var scenario = scenarios.TryGetValue(file, out var found) ? Scenario(found, contract) : null;
        if (scenario is null && !implemented)
        {
            output.ReportDiagnostic(Diagnostic.Create(Diagnostics.NoDesignData, at, source, contract.ToDisplayString(), file));
        }
    }

    /// <summary>
    /// The model of a contract page with no implementation in a design build: the mock of its <c>default</c> scenario's
    /// <c>page</c> data, so the page runs before its view model exists; none outside design builds or without that data.
    /// </summary>
    public string? Fallback(string source)
    {
        if (!design || !_unimplemented.Contains(source) || !_contracts.TryGetValue(source, out var contract)
            || !scenarios.TryGetValue(ScenarioFile(source), out var file)
            || Parsed(file).Root?.Member("scenarios")?.Member(Default)?.Member("page") is not { Kind: JsonKind.Object } page
            || Mock(contract) is not { } mock)
        {
            return null;
        }

        var json = file.Text.Substring(page.Offset, page.Length);
        return "static _ => global::" + Namespace + ".DesignData.Read(@\"" + json.Replace("\"", "\"\"") + "\", global::" + Namespace + "." + mock + ".Read)";
    }

    /// <summary>The <c>Design</c> initializer of a page or layout bound to a contract, in design builds only.</summary>
    public string? Design(string source, Func<INamedTypeSymbol, string> creation)
    {
        if (!design || !_contracts.TryGetValue(source, out var contract) || Mock(contract) is not { } mock)
        {
            return null;
        }

        var fakes = Implementing(contract).Where(type => type.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == FakeAttribute))
            .GroupBy(type => type.Name, StringComparer.Ordinal).Select(group => group.First()).OrderBy(type => type.Name, StringComparer.Ordinal)
            .Select(type => "new global::System.Collections.Generic.KeyValuePair<string, global::System.Func<global::System.IServiceProvider, object?>>(\"" + type.Name + "\", static services => " + creation(type) + ")")
            .ToList();
        return "new global::Aioros.Pages.PageDesign(\"" + contract.ToDisplayString() + "\", global::" + Namespace + "." + mock + ".Read)"
            + (fakes.Count == 0 ? string.Empty : " { Fakes = global::System.Collections.Immutable.ImmutableDictionary.CreateRange(global::System.StringComparer.Ordinal, new[] { " + string.Join(", ", fakes) + " }) }");
    }

    /// <summary>
    /// The mock of every view contract of the app in a design build, bound by a page or not, by the contract's full name, so
    /// a page whose shown text binds a contract its file does not yet bind finds its mock (CONTRACT-20); empty otherwise.
    /// </summary>
    public string Registry()
    {
        const string Empty = "global::System.Collections.Immutable.ImmutableDictionary<string, global::Aioros.Pages.PageDesign>.Empty";
        if (!design)
        {
            return Empty;
        }

        var entries = PageLoaders.Types(compilation.Assembly.GlobalNamespace).Where(type => type.Arity == 0 && Is(type)).Select(contract => (Name: contract.ToDisplayString(), Mock: Mock(contract))).Where(entry => entry.Mock is not null)
            .OrderBy(entry => entry.Name, StringComparer.Ordinal)
            .Select(entry => "new global::System.Collections.Generic.KeyValuePair<string, global::Aioros.Pages.PageDesign>(\"" + entry.Name + "\", new global::Aioros.Pages.PageDesign(\"" + entry.Name + "\", global::" + Namespace + "." + entry.Mock + ".Read))")
            .ToList();
        return entries.Count == 0 ? Empty : "global::System.Collections.Immutable.ImmutableDictionary.CreateRange(global::System.StringComparer.Ordinal, new[] { " + string.Join(", ", entries) + " })";
    }

    /// <summary>The design source: the mocks and the command they share, or none when no contract has a mock in a design build.</summary>
    public string? Emit()
    {
        var mocks = _mocks.Values.Where(mock => mock is not null).Select(mock => mock!.Value).OrderBy(mock => mock.Name, StringComparer.Ordinal).ToList();
        if (mocks.Count == 0)
        {
            return null;
        }

        var code = new StringBuilder("// <auto-generated/>\n#nullable enable\n\nnamespace ").Append(Namespace).Append(";\n");
        code.Append("\n/// <summary>The command of a generated mock: it can always execute and does nothing.</summary>\n");
        code.Append("internal sealed class InertCommand : global::System.Windows.Input.ICommand\n{\n");
        code.Append("    public static InertCommand Instance { get; } = new();\n\n");
        code.Append("    public event global::System.EventHandler? CanExecuteChanged { add { } remove { } }\n\n");
        code.Append("    public bool CanExecute(object? parameter) => true;\n\n");
        code.Append("    public void Execute(object? parameter) { }\n}\n");
        code.Append("\n/// <summary>Builds a mock from scenario data written into the build.</summary>\n");
        code.Append("internal static class DesignData\n{\n");
        code.Append("    public static object? Read(string json, global::System.Func<").Append(Element).Append(", object?> mock)\n    {\n");
        code.Append("        using var document = global::System.Text.Json.JsonDocument.Parse(json);\n");
        code.Append("        return mock(document.RootElement);\n    }\n}\n");
        foreach (var mock in mocks)
        {
            code.Append(mock.Code);
        }

        return code.ToString();
    }

    private string? Mock(INamedTypeSymbol contract)
    {
        if (!_mocks.TryGetValue(contract, out var mock))
        {
            mock = Write(contract);
            _mocks[contract] = mock;
        }

        return mock?.Name;
    }

    private (string Name, string Code)? Write(INamedTypeSymbol contract)
    {
        var members = Members(contract).ToList();
        if (members.Any(member => member is IPropertySymbol { IsIndexer: true } || member.IsStatic))
        {
            return null;
        }

        var name = NameOf(contract);
        var properties = new StringBuilder();
        var reads = new StringBuilder();
        var others = new StringBuilder();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var member in members)
        {
            if (member is IPropertySymbol property && seen.Add(property.Name))
            {
                Property(property, properties, reads);
            }
            else
            {
                Explicit(member, others);
            }
        }

        var code = new StringBuilder("\n/// <summary>A mock of <see cref=\"").Append(contract.ToDisplayString().Replace('<', '{').Replace('>', '}')).Append("\"/> read from scenario data.</summary>\n");
        code.Append("[global::Aioros.Pages.GeneratedMock]\n");
        code.Append("internal sealed class ").Append(name).Append(" : ").Append(Full(contract)).Append("\n{\n");
        code.Append("    private ").Append(name).Append('(').Append(Element).Append(" e)\n    {\n");
        code.Append("        var data = e.ValueKind == global::System.Text.Json.JsonValueKind.Object;\n");
        code.Append(reads).Append("    }\n\n");
        code.Append("    public static object? Read(").Append(Element).Append(" e) => new ").Append(name).Append("(e);\n");
        code.Append(properties).Append(others).Append("}\n");
        return (name, code.ToString());
    }

    private string NameOf(INamedTypeSymbol contract)
    {
        var taken = new HashSet<string>(_mocks.Values.Where(known => known is not null).Select(known => known!.Value.Name), StringComparer.Ordinal);
        var stem = (contract.Name.Length > 1 && contract.Name[0] == 'I' && char.IsUpper(contract.Name[1]) ? contract.Name.Substring(1) : contract.Name) + "Mock";
        var name = stem;
        var index = 2;
        while (taken.Contains(name))
        {
            name = stem + index.ToString(CultureInfo.InvariantCulture);
            index++;
        }

        return name;
    }

    /// <summary>A member the mock implements explicitly: a property another interface already named, a method that throws, an event that keeps no handler.</summary>
    private static void Explicit(ISymbol member, StringBuilder others)
    {
        switch (member)
        {
            case IPropertySymbol property:
                others.Append("\n    ").Append(Type(property.Type)).Append(' ').Append(Full(property.ContainingType)).Append('.').Append(property.Name)
                    .Append(" { get => default!;").Append(property.SetMethod is null ? string.Empty : property.SetMethod.IsInitOnly ? " init { }" : " set { }").Append(" }\n");
                break;
            case IMethodSymbol { MethodKind: MethodKind.Ordinary } method:
                others.Append("\n    ").Append(method.ReturnsVoid ? "void" : Type(method.ReturnType)).Append(' ').Append(Full(method.ContainingType)).Append('.').Append(method.Name)
                    .Append(method.TypeParameters.Length == 0 ? string.Empty : "<" + string.Join(", ", method.TypeParameters.Select(parameter => parameter.Name)) + ">")
                    .Append('(').Append(string.Join(", ", method.Parameters.Select(Parameter))).Append(") => throw new global::System.NotSupportedException();\n");
                break;
            case IEventSymbol @event:
                others.Append("\n    event ").Append(Type(@event.Type)).Append(' ').Append(Full(@event.ContainingType)).Append('.').Append(@event.Name).Append(" { add { } remove { } }\n");
                break;
        }
    }

    private void Property(IPropertySymbol property, StringBuilder properties, StringBuilder reads)
    {
        var setter = property.SetMethod is { IsInitOnly: true } ? " init;" : " set;";
        if (IsCommand(property.Type))
        {
            properties.Append("\n    public ").Append(Type(property.Type)).Append(' ').Append(property.Name).Append(" { get;")
                .Append(property.SetMethod is null ? string.Empty : setter).Append(" } = InertCommand.Instance;\n");
            return;
        }

        properties.Append("\n    public ").Append(Type(property.Type)).Append(' ').Append(property.Name).Append(" { get;").Append(setter).Append(" }\n");
        var shape = shapes.Of(property.Type);
        if (shapes.Problem(property.Type) is not null)
        {
            reads.Append("        ").Append(property.Name).Append(" = default!;\n");
            return;
        }

        if (shape.Kind != ShapeKind.Value)
        {
            _shapes.Add(shape);
        }

        var value = "v" + reads.Length.ToString(CultureInfo.InvariantCulture);
        reads.Append("        ").Append(property.Name).Append(" = data && e.TryGetProperty(\"").Append(DataShapes.Camel(property.Name)).Append("\", out var ").Append(value)
            .Append(") && ").Append(value).Append(".ValueKind != global::System.Text.Json.JsonValueKind.Null ? ")
            .Append(DataCodecs.Read(shape, value, DataCodecs.Class + ".")).Append(" : default!;\n");
    }

    private JsonNode? Scenario((string Path, string Text) file, INamedTypeSymbol contract)
    {
        var (root, error) = Parsed(file);
        if (error is not null)
        {
            Report(file, error, "'" + System.IO.Path.GetFileName(file.Path) + "' is not valid JSON: " + error.Text);
            return null;
        }

        if (root?.Member("scenarios")?.Member(Default) is not { Kind: JsonKind.Object } scenario)
        {
            return null;
        }

        if (scenario.Member("page") is { } page)
        {
            Members(file, page, contract.ToDisplayString(), Members(contract).OfType<IPropertySymbol>().GroupBy(property => DataShapes.Camel(property.Name), StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => (Shape: IsCommand(group.First().Type) ? null : shapes.Of(group.First().Type), Problem: shapes.Problem(group.First().Type)), StringComparer.Ordinal));
        }

        return scenario;
    }

    private void Members((string Path, string Text) file, JsonNode node, string owner, Dictionary<string, (DataShape? Shape, string? Problem)> members)
    {
        if (node.Kind != JsonKind.Object)
        {
            Report(file, node, "'" + owner + "' is an object in scenario data, not " + Describe(node.Kind));
            return;
        }

        foreach (var (name, value) in node.Members)
        {
            if (!members.TryGetValue(name.Text, out var member))
            {
                Report(file, name, "'" + owner + "' has no member '" + name.Text + "'; scenario data name members in camelCase");
            }
            else if (member is { Shape: { } shape, Problem: null })
            {
                Value(file, value, shape, name.Text);
            }
        }
    }

    private void Value((string Path, string Text) file, JsonNode node, DataShape shape, string path)
    {
        if (node.Kind == JsonKind.Null && (shape.Kind == ShapeKind.Nullable || !shape.Type.IsValueType))
        {
            return;
        }

        switch (shape.Kind)
        {
            case ShapeKind.Nullable:
                Value(file, node, shape.Element!, path);
                return;
            case ShapeKind.Sequence when node.Kind == JsonKind.Array:
                for (var index = 0; index < node.Items.Count; index++)
                {
                    Value(file, node.Items[index], shape.Element!, path + "[" + index.ToString(CultureInfo.InvariantCulture) + "]");
                }

                return;
            case ShapeKind.Map when node.Kind == JsonKind.Object:
                foreach (var (name, value) in node.Members)
                {
                    Value(file, value, shape.Element!, path + "." + name.Text);
                }

                return;
            case ShapeKind.Record when node.Kind == JsonKind.Object:
                Members(file, node, path, shape.Parameters.Concat(shape.Settable).GroupBy(member => member.Json, StringComparer.Ordinal)
                    .ToDictionary(group => group.Key, group => ((DataShape?)group.First().Shape, (string?)null), StringComparer.Ordinal));
                return;
            case ShapeKind.Union:
                return;
            case ShapeKind.Value when Expected(shape) == node.Kind:
                return;
        }

        Report(file, node, "'" + path + "' is " + Kind(shape) + " in scenario data, not " + Describe(node.Kind));
    }

    private static JsonKind Expected(DataShape shape) =>
        shape.Type.SpecialType == SpecialType.System_Boolean ? JsonKind.Boolean
            : shape.Type.TypeKind == TypeKind.Enum || shape.Type.SpecialType is >= SpecialType.System_SByte and <= SpecialType.System_Double ? JsonKind.Number
            : JsonKind.String;

    private static string Kind(DataShape shape) => shape.Kind switch
    {
        ShapeKind.Sequence => "a list",
        ShapeKind.Map or ShapeKind.Record => "an object",
        _ => Expected(shape) switch
        {
            JsonKind.Boolean => "a boolean",
            JsonKind.Number => "a number",
            _ => "a string",
        },
    };

    private static string Describe(JsonKind kind) => kind switch
    {
        JsonKind.Object => "an object",
        JsonKind.Array => "a list",
        JsonKind.Number => "a number",
        JsonKind.Boolean => "a boolean",
        JsonKind.Null => "null",
        _ => "a string",
    };

    private void Report((string Path, string Text) file, JsonNode node, string message)
    {
        var start = new LinePosition(node.Line, node.Column);
        output.ReportDiagnostic(Diagnostic.Create(Diagnostics.InvalidScenario, Location.Create(file.Path, new TextSpan(node.Offset, node.Length), new LinePositionSpan(start, start)), message));
    }

    private IEnumerable<INamedTypeSymbol> Implementing(INamedTypeSymbol contract) =>
        Types().Where(type => type.AllInterfaces.Contains(contract, SymbolEqualityComparer.Default));

    private List<INamedTypeSymbol> Types() =>
        _types ??= [.. PageLoaders.Types(compilation.Assembly.GlobalNamespace).Where(type => type.TypeKind == TypeKind.Class && !type.IsAbstract && !type.IsStatic)];

    private (JsonNode? Root, JsonNode? Error) Parsed((string Path, string Text) file)
    {
        if (!_parsed.TryGetValue(file.Path, out var parsed))
        {
            parsed = ScenarioJson.Parse(file.Text);
            _parsed[file.Path] = parsed;
        }

        return parsed;
    }

    private static string ScenarioFile(string source) => System.IO.Path.ChangeExtension(source, null) + Suffix;

    private static IEnumerable<ISymbol> Members(INamedTypeSymbol contract) =>
        new[] { contract }.Concat(contract.AllInterfaces).SelectMany(face => face.GetMembers()).Where(member => member.IsAbstract);

    private static string Parameter(IParameterSymbol parameter) =>
        (parameter.RefKind switch
        {
            RefKind.Ref => "ref ",
            RefKind.Out => "out ",
            RefKind.In => "in ",
            _ => string.Empty,
        }) + Type(parameter.Type) + " " + parameter.Name;

    private static bool IsCommand(ITypeSymbol type) => type.ToDisplayString().TrimEnd('?') == Command;

    private static string Type(ITypeSymbol type) => type.ToDisplayString(DataShape.Annotated);

    private static string Full(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
}
