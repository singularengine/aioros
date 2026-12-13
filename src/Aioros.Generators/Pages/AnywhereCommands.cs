using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Aioros.Generators.Pages;

/// <summary>
/// Finds the commands a page's <c>Command</c> bindings name that run on any thread: their bodies, read from the app's
/// code with the lambdas they create (a command's lambda is its body), create or touch no Avalonia object, dispatcher or
/// platform service, and call no code of an assembly that references Avalonia unless its type carries
/// <c>[AnyThread]</c> (<c>Aioros.Markup</c>), as androidx's lint reads a library's <c>@AnyThread</c>. A path read through
/// such a library type needs the attribute too. A referenced project whose sources the build passes is read from them, in
/// its own compilation (<see cref="ReferencedProjects"/>). What cannot be followed is not listed, so the engine runs it.
/// </summary>
internal sealed partial class AnywhereCommands(Compilation app, ReferencedProjects? projects = null, CancellationToken cancellationToken = default)
{
    private const string AnyThread = "Aioros.Markup.AnyThreadAttribute";

    private const string ServerFunctions = "Aioros.Functions.ServerFunctionsAttribute";

    private static readonly string[] PlatformNamespaces = ["Avalonia.Media.Imaging", "Avalonia.Platform", "Avalonia.Threading"];

    private readonly ReferencedProjects _projects = projects ?? ReferencedProjects.None;

    private readonly Dictionary<ISymbol, bool> _known = new(SymbolEqualityComparer.Default);

    private readonly Dictionary<SyntaxTree, bool> _readable = [];

    /// <summary>The planned paths, in order, of the commands that run on any thread among the <c>Command</c> bindings of a route's page, its layouts and the views placed in them.</summary>
    public List<string> Of(Aioros.Routing.Files.FileRoute route, IReadOnlyList<PlacedView> views, IReadOnlyDictionary<string, (string Path, string Text)> sources)
    {
        var files = route.Layouts.Append(route.Source).Concat(views.Select(view => view.Source)).Where(sources.ContainsKey).Select(source => XamlPage.Parse(sources[source].Text)).ToList();
        return [.. files.SelectMany(file => file.CommandBindings()).Select(binding => Runs(binding.DataType, binding.Path))
            .Concat(files.SelectMany(file => file.PageCommandBindings()).Select(binding => Runs(binding.DataType, binding.Path) is { } path ? "^" + binding.Depth.ToString(System.Globalization.CultureInfo.InvariantCulture) + "." + path : null))
            .OfType<string>().Distinct(StringComparer.Ordinal).OrderBy(path => path, StringComparer.Ordinal)];
    }

    /// <summary>The path a command binding is planned with (a method's ends with <c>()</c>) when its command runs on any thread.</summary>
    public string? Runs(string dataType, string path)
    {
        if (app.GetTypeByMetadataName(dataType) is not ITypeSymbol found)
        {
            return null;
        }

        var type = Code(found);
        var parts = path.Split('.');
        for (var index = 0; index < parts.Length - 1; index++)
        {
            if (Property(type, parts[index]) is not { } property || !Reads(property))
            {
                return null;
            }

            type = Code(property.Type);
        }

        var last = parts[parts.Length - 1];
        if (Property(type, last) is { } command)
        {
            return Executes(command) ? path : null;
        }

        return Members(type).OfType<IMethodSymbol>().FirstOrDefault(method => method.Name == last && !method.IsStatic && method.DeclaredAccessibility == Accessibility.Public && method.Parameters.Length <= 1) is { } target
            && Calls(target)
            ? path + "()"
            : Modeled(type, last) == true ? path : null;
    }

    private static IPropertySymbol? Property(ITypeSymbol type, string name) =>
        Members(type).OfType<IPropertySymbol>().FirstOrDefault(property => property.Name == name && !property.IsStatic && property.DeclaredAccessibility == Accessibility.Public);

    private static IEnumerable<ISymbol> Members(ITypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            foreach (var member in current.GetMembers())
            {
                yield return member;
            }
        }
    }

    /// <summary>Whether reading a property on the way to a command touches nothing of Avalonia: the app's getter is read, another assembly's type is judged as a whole.</summary>
    private bool Reads(IPropertySymbol property) =>
        property.GetMethod is { } getter ? Calls(getter) : Free(property.ContainingType);

    /// <summary>Whether what a command property runs touches nothing of Avalonia: its initializer, its expression body and what the type's constructors assign to it.</summary>
    private bool Executes(IPropertySymbol property)
    {
        if (!InApp(property))
        {
            return Lost(property) is { } modeled ? modeled : Free(property.ContainingType);
        }

        var bodies = property.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax(cancellationToken)).OfType<PropertyDeclarationSyntax>()
            .Select(declaration => (SyntaxNode?)declaration.Initializer?.Value ?? declaration.ExpressionBody?.Expression)
            .OfType<SyntaxNode>()
            .Concat(Assigned(property))
            .ToList();
        return bodies.Count > 0 && !bodies.Any(Touches);
    }

    private IEnumerable<SyntaxNode> Assigned(IPropertySymbol property) =>
        property.ContainingType.Constructors.SelectMany(constructor => constructor.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax(cancellationToken)))
            .SelectMany(constructor => constructor.DescendantNodes().OfType<AssignmentExpressionSyntax>())
            .Where(assignment => Model(assignment.SyntaxTree).GetSymbolInfo(assignment.Left, cancellationToken).Symbol is { } target && SymbolEqualityComparer.Default.Equals(target, property))
            .Select(assignment => (SyntaxNode)assignment.Right);

    /// <summary>
    /// Whether what calling a method runs touches nothing of Avalonia: the app's code, or a referenced project's read from
    /// its sources, is followed; a member of a project's assembly its sources do not declare is one another generator
    /// writes, followed where the generator models it (<see cref="Modeled"/>) and refused otherwise; another assembly's
    /// type is judged as a whole.
    /// </summary>
    private bool Calls(IMethodSymbol method)
    {
        var original = (method.ReducedFrom ?? method).OriginalDefinition;
        return InApp(original) ? Follows(Implemented(original))
            : Lost(original) is { } modeled ? modeled
            : Free(original.ContainingType);
    }

    /// <summary>
    /// Whether a member of a referenced project's assembly, read from the project's sources, touches nothing of
    /// Avalonia; nothing when no referenced project builds its assembly, the project cannot be read, or its type is <c>[AnyThread]</c>, judged by <see cref="Free"/> instead.
    /// </summary>
    private bool? Lost(ISymbol member)
    {
        if (member.ContainingType is not { } type || Marked(type) || Project(member.ContainingAssembly) is not { } project)
        {
            return null;
        }

        if (Map(member, project) is { } code)
        {
            return code switch
            {
                IMethodSymbol method => Follows(Implemented(method)),
                IPropertySymbol property => Executes(property),
                _ => true,
            };
        }

        return Map(type, project) is ITypeSymbol declared && Modeled(declared, member is IMethodSymbol { AssociatedSymbol: { } associated } ? associated.Name : member.Name, member is not IMethodSymbol { MethodKind: MethodKind.PropertyGet }) == true;
    }

    private bool Follows(IMethodSymbol code)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Quiet(code.ContainingType) && ((Accessor(code) && Changes(code)) || Framework(code.ContainingType) || Known(code, () => code.IsAbstract
            ? Implementations(code) is { Count: > 0 } implementations && implementations.All(Calls)
            : (Declared(code) ? !code.DeclaringSyntaxReferences.Any(reference => Touches(reference.GetSyntax(cancellationToken))) : Initializes(code.ContainingType))
                && (!Overridable(code) || Implementations(code).All(Calls))));
    }

    private static bool Overridable(IMethodSymbol method) => (method.IsVirtual || method.IsOverride || method.IsAbstract) && !method.IsSealed;

    /// <summary>The accessor of a partial property's implementation where the app writes one, whose body is what runs.</summary>
    private static IMethodSymbol Implemented(IMethodSymbol method) =>
        method.AssociatedSymbol is IPropertySymbol { PartialImplementationPart: { } implementation }
            ? (method.MethodKind == MethodKind.PropertyGet ? implementation.GetMethod : implementation.SetMethod) ?? method
            : method;

    private HashSet<string>? _navigators;

    /// <summary>
    /// Whether a type is an interface Aioros implements, whose calls run on any thread without an implementation in the
    /// app to read: a navigation interface registered with <c>AddNavigation&lt;T&gt;()</c>, which Aioros implements on
    /// the page's <c>INavigator</c>, and a <c>[ServerFunctions]</c> interface, whose implementation answers remote callers
    /// on the server's own threads.
    /// </summary>
    private bool Framework(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Interface
        && ((_navigators ??= [.. Navigation.NavigationDeclaration.Registered(app, cancellationToken).Select(Id).OfType<string>()]).Contains(Id(type) ?? string.Empty)
            || type.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == ServerFunctions));

    /// <summary>Whether a method has a declaration of its own to read; a primary, record or implicit constructor has its type's instead.</summary>
    private static bool Declared(IMethodSymbol method) =>
        method.MethodKind != MethodKind.Constructor || method.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax() is ConstructorDeclarationSyntax);

    /// <summary>Whether a type's field and property initializers, which a constructor without a body of its own runs, touch nothing of Avalonia.</summary>
    private bool Initializes(INamedTypeSymbol type) =>
        !type.GetMembers().Any(member => member switch
        {
            IFieldSymbol field => field.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax(cancellationToken) is VariableDeclaratorSyntax { Initializer.Value: { } value } && Touches(value)),
            IPropertySymbol property => property.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax(cancellationToken) is PropertyDeclarationSyntax { Initializer.Value: { } value } && Touches(value)),
            _ => false,
        });

    private readonly Dictionary<Compilation, List<INamedTypeSymbol>> _types = [];

    /// <summary>
    /// The implementations of an interface member, or the overrides of an abstract or virtual one, in the code that may
    /// declare them: the app's and that of the referenced projects that reference the member's assembly.
    /// </summary>
    private List<IMethodSymbol> Implementations(IMethodSymbol method)
    {
        var assembly = method.ContainingAssembly;
        var compilations = new[] { app }.Concat(Owner(assembly) is { } owner ? [owner] : []).Concat(_projects.Referencing(assembly.Name, cancellationToken)).Distinct();
        return [.. compilations.SelectMany(compilation => Map(method, compilation) is IMethodSymbol mapped ? Declarations(compilation, mapped) : [])
            .Where(implementation => !implementation.IsAbstract && !SymbolEqualityComparer.Default.Equals(implementation.OriginalDefinition, method.OriginalDefinition))
            .Distinct<IMethodSymbol>(SymbolEqualityComparer.Default)];
    }

    private IEnumerable<IMethodSymbol> Declarations(Compilation compilation, IMethodSymbol method)
    {
        if (!_types.TryGetValue(compilation, out var types))
        {
            _types[compilation] = types = [.. Types(compilation.Assembly.GlobalNamespace)];
        }

        return types
            .Select(type => method.ContainingType.TypeKind == TypeKind.Interface
                ? type.FindImplementationForInterfaceMember(method) as IMethodSymbol
                : type.GetMembers(method.Name).OfType<IMethodSymbol>().FirstOrDefault(candidate => Overrides(candidate, method)))
            .OfType<IMethodSymbol>();
    }

    private static bool Overrides(IMethodSymbol candidate, IMethodSymbol method)
    {
        for (var current = candidate.OverriddenMethod; current is not null; current = current.OverriddenMethod)
        {
            if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, method.OriginalDefinition))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<INamedTypeSymbol> Types(INamespaceSymbol space) =>
        space.GetTypeMembers().SelectMany(Nested).Concat(space.GetNamespaceMembers().SelectMany(Types));

    private static IEnumerable<INamedTypeSymbol> Nested(INamedTypeSymbol type) => new[] { type }.Concat(type.GetTypeMembers().SelectMany(Nested));

    /// <summary>
    /// An accessor without a body of its own (an auto property's, a record's positional property's, or a partial
    /// property's that another generator implements): it reads or writes its field and raises its change.
    /// </summary>
    private static bool Accessor(IMethodSymbol method) =>
        method.MethodKind is MethodKind.PropertyGet or MethodKind.PropertySet
        && !method.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax() is AccessorDeclarationSyntax { Body: not null } or AccessorDeclarationSyntax { ExpressionBody: not null } or ArrowExpressionClauseSyntax);

    private bool Known(ISymbol symbol, Func<bool> find) => Once(_known, symbol, find);

    private static bool Once(Dictionary<ISymbol, bool> found, ISymbol symbol, Func<bool> find)
    {
        if (found.TryGetValue(symbol, out var known))
        {
            return known;
        }

        found[symbol] = true;
        return found[symbol] = find();
    }

    private bool Touches(SyntaxNode node) =>
        !Readable(node.SyntaxTree) || Model(node.SyntaxTree).GetOperation(node, cancellationToken) is not { } operation || Touches(operation);

    private bool Touches(IOperation operation)
    {
        var found = operation switch
        {
            IObjectCreationOperation creation => !Free(creation.Type) || (creation.Constructor is { } constructor && !Calls(constructor)),
            IInvocationOperation invocation => !Calls(invocation.TargetMethod) || !Free(invocation.TargetMethod.ReturnType) || !Dispatches(invocation),
            IPropertyReferenceOperation property => !Accessed(property),
            IFieldReferenceOperation field => !InApp(field.Field) && !Free(field.Field.ContainingType),
            IEventReferenceOperation reference => !InApp(reference.Event) && !Free(reference.Event.ContainingType),
            IMethodReferenceOperation reference => !Calls(reference.Method),
            IAwaitOperation awaited => Waits(awaited.Operation),
            IInvalidOperation invalid => !Unbound(invalid),
            _ => false,
        };
        return found || HandsOff(operation) || operation.ChildOperations.Any(Touches);
    }

    /// <summary>
    /// Whether a call another assembly's virtual member dispatches touches nothing of Avalonia: on the model itself
    /// (<c>this</c>, <c>base</c> or no receiver), it runs the app's or a referenced project's override in its type chain;
    /// a call that raises a change (<c>OnPropertyChanged</c>, <c>SetProperty</c>) runs what the model's change runs (<see cref="Notifies"/>),
    /// and one that validates the model runs its validation attributes (<see cref="Validates"/>).
    /// </summary>
    private bool Dispatches(IInvocationOperation invocation)
    {
        var method = invocation.TargetMethod;
        if (InApp(method) || invocation.Instance is not (null or IInstanceReferenceOperation) || method.IsStatic)
        {
            return true;
        }

        var receiver = invocation.Instance?.Type ?? method.ContainingType;
        return (!Overridable(method) || Running(method, receiver).All(Calls)) && (!Raises(method) || Notifies(Code(receiver))) && Validates(invocation, Code(receiver));
    }

    /// <summary>Whether what a property reference runs touches nothing of Avalonia: its setter where it is assigned, its getter where it is read, both where it is changed in place.</summary>
    private bool Accessed(IPropertyReferenceOperation reference) => reference.Parent switch
    {
        ISimpleAssignmentOperation assignment when assignment.Target == reference => Through(reference.Property.SetMethod, reference.Property),
        IAssignmentOperation assignment when assignment.Target == reference => Through(reference.Property.GetMethod, reference.Property) && Through(reference.Property.SetMethod, reference.Property),
        IIncrementOrDecrementOperation => Through(reference.Property.GetMethod, reference.Property) && Through(reference.Property.SetMethod, reference.Property),
        _ => Through(reference.Property.GetMethod, reference.Property),
    };

    private bool Through(IMethodSymbol? accessor, IPropertySymbol property) => accessor is not null ? Calls(accessor) : Free(property.ContainingType);

    /// <summary>
    /// Whether an awaited task is one the command does not start, so the command waits on another post (a
    /// <c>TaskCompletionSource</c>'s task, a task held in a field or property): only the engine answers a post while its
    /// command waits on the visitor ("Posts that wait on the user"); a task a call returns is the command's own work.
    /// </summary>
    private static bool Waits(IOperation operation)
    {
        while (true)
        {
            switch (operation)
            {
                case IConversionOperation conversion:
                    operation = conversion.Operand;
                    continue;
                case IInvocationOperation { TargetMethod.Name: "ConfigureAwait", Instance: { } instance }:
                    operation = instance;
                    continue;
                case IFieldReferenceOperation or IPropertyReferenceOperation:
                    return true;
                default:
                    return false;
            }
        }
    }

    /// <summary>
    /// Whether a type of another assembly cannot reach Avalonia's thread: one of Avalonia's values (not an
    /// <c>AvaloniaObject</c>, outside its platform namespaces), a type of an assembly that references no Avalonia and that
    /// no referenced project builds, or one marked <c>[AnyThread]</c>, it or a type holding it; the app's own types, and a
    /// referenced project's whose sources declare them, are judged by their code instead, and any other type of a
    /// referenced project, whose code the generator cannot read as the project's compiler did, is not.
    /// </summary>
    private bool Free(ITypeSymbol? type)
    {
        if (type is null || type is ITypeParameterSymbol || InApp(type))
        {
            return true;
        }

        if (type is IArrayTypeSymbol array)
        {
            return Free(array.ElementType);
        }

        if (type is INamedTypeSymbol { IsGenericType: true } generic && !generic.TypeArguments.All(Free))
        {
            return false;
        }

        if (IsAvaloniaAssembly(type.ContainingAssembly))
        {
            return !IsAvaloniaObject(type) && !InPlatform(type);
        }

        return Marked(type) || (type.ContainingAssembly is { } assembly && _projects.Builds(assembly.Name)
            ? Project(assembly) is { } project && Map(type, project) is not null
            : !ReferencesAvalonia(type.ContainingAssembly));
    }

    private static bool Marked(ITypeSymbol type)
    {
        for (var current = (ITypeSymbol?)type.OriginalDefinition; current is not null; current = current.ContainingType)
        {
            if (current.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == AnyThread))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAvaloniaAssembly(IAssemblySymbol? assembly) =>
        assembly?.Name is { } name && (name == "Avalonia" || name.StartsWith("Avalonia.", StringComparison.Ordinal));

    private readonly Dictionary<IAssemblySymbol, bool> _reaching = new(SymbolEqualityComparer.Default);

    /// <summary>Whether an assembly references Avalonia, itself or through an assembly it references.</summary>
    private bool ReferencesAvalonia(IAssemblySymbol? assembly)
    {
        if (assembly is null)
        {
            return false;
        }

        if (_reaching.TryGetValue(assembly, out var reaches))
        {
            return reaches;
        }

        _reaching.Add(assembly, false);
        reaches = assembly.Modules.Any(module => module.ReferencedAssemblySymbols.Any(referenced => IsAvaloniaAssembly(referenced) || ReferencesAvalonia(referenced)));
        _reaching[assembly] = reaches;
        return reaches;
    }

    private static bool IsAvaloniaObject(ITypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.ToDisplayString() == "Avalonia.AvaloniaObject")
            {
                return true;
            }
        }

        return false;
    }

    private static bool InPlatform(ITypeSymbol type) =>
        type.ContainingNamespace?.ToDisplayString() is { } name && PlatformNamespaces.Any(platform => name == platform || name.StartsWith(platform + ".", StringComparison.Ordinal));
}
