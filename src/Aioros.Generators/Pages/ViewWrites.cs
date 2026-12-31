using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using static Aioros.Generators.Pages.ViewSymbols;

namespace Aioros.Generators.Pages;

/// <summary>
/// What a write of view-only code (<see cref="ViewCode"/>) may reach and what it runs: a member of the visitor's own
/// object, never a static one or one of an object the model was given; a property's setter, its change hooks and the
/// handlers the model's code subscribes to its changes; and the constructors and initializers of the objects it creates.
/// </summary>
internal sealed class ViewWrites(ViewCode code)
{
    private static readonly string[] Broadcasts =
    [
        "CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedRecipientsAttribute",
        "CommunityToolkit.Mvvm.ComponentModel.NotifyDataErrorInfoAttribute",
    ];

    private static readonly string[] Subscriptions = ["PropertyChanged", "PropertyChanging", "CollectionChanged"];

    private readonly Dictionary<ISymbol, bool> _quiet = new(SymbolEqualityComparer.Default);

    private readonly HashSet<string> _building = new(StringComparer.Ordinal);

    /// <summary>Whether a body may write this target: a local, a parameter, or a member of an object the visitor owns, through its setter, which then only changes the view.</summary>
    public bool Writes(IOperation target, ViewScope scope, IOperation? value) => target switch
    {
        ILocalReferenceOperation or IParameterReferenceOperation or IDiscardOperation => true,
        IFieldReferenceOperation field => !field.Field.IsStatic && code.Owners.Receiver(field.Instance, scope) && code.Runs(field.Instance, scope),
        IArrayElementReferenceOperation element => code.Owners.Own(element.ArrayReference, scope) && element.Indices.All(index => code.Runs(index, scope)) && code.Runs(element.ArrayReference, scope),
        IPropertyReferenceOperation property => Property(property, scope, value),
        _ => false,
    };

    private bool Property(IPropertyReferenceOperation property, ViewScope scope, IOperation? value)
    {
        if (property.Property.IsStatic || !code.Owners.Receiver(property.Instance, scope) || !code.Runs(property.Instance, scope) || !property.Arguments.All(argument => code.Runs(argument.Value, scope)))
        {
            return false;
        }

        return InApp(property.Property)
            ? Setter(property.Property, value, scope) && code.Listeners.Heard(property.Instance?.Type ?? property.Property.ContainingType, property.Property.Name)
            : property.Property.IsIndexer && ViewLibrary.Holds(property.Property.ContainingType) && code.Listeners.Heard(property.Property.ContainingType, null);
    }

    /// <summary>Whether reading a member only reads the view: the app's getter followed, a member of the base library's value and collection types, or any field.</summary>
    public bool Reads(IOperation operation, ViewScope scope) => operation switch
    {
        IFieldReferenceOperation field => code.Runs(field.Instance, scope),
        IArrayElementReferenceOperation element => code.Runs(element.ArrayReference, scope) && element.Indices.All(index => code.Runs(index, scope)),
        IPropertyReferenceOperation property => code.Runs(property.Instance, scope) && property.Arguments.All(argument => code.Runs(argument.Value, scope)) && Getter(property, scope),
        _ => true,
    };

    private bool Getter(IPropertyReferenceOperation property, ViewScope scope)
    {
        if (!InApp(property.Property))
        {
            return ViewLibrary.Reads(property.Property);
        }

        return property.Property.ContainingType.TypeKind != TypeKind.Interface && (property.Property.GetMethod is not { } getter || Accessor(getter)
            || code.Method(getter, scope, [], property.Property.IsStatic || code.Owners.Receiver(property.Instance, scope)));
    }

    /// <summary>
    /// Whether assigning a property of the app only changes the view: a setter of its own is followed, and one another
    /// generator writes (an auto property's, CommunityToolkit's <c>[ObservableProperty]</c>) runs the property's change
    /// hooks and its type's change handlers, unless it broadcasts its change or validates it.
    /// </summary>
    private bool Setter(IPropertySymbol property, IOperation? value, ViewScope scope)
    {
        if (property.ContainingType.TypeKind == TypeKind.Interface || property.SetMethod is not { } setter)
        {
            return false;
        }

        if (!Accessor(setter.PartialImplementationPart ?? setter))
        {
            var arguments = new Dictionary<int, ViewBound> { [0] = new(value is null || code.Owners.Own(value, scope), null, null) };
            return code.Method(setter, scope, arguments, code.Owners.Receiver(null, scope));
        }

        return Hooked(property.ContainingType, property.Name, property, scope);
    }

    /// <summary>Whether the change of a generated or auto property runs only view code: its <c>On…Changing</c> and <c>On…Changed</c> hooks and its type's handlers, with no broadcast or validation.</summary>
    private bool Hooked(INamedTypeSymbol type, string name, ISymbol? declared, ViewScope scope) =>
        (declared is null || !Broadcast(declared)) && !Chain(type).Any(Broadcast)
        && Members(type).OfType<IMethodSymbol>().Where(method => method.Name == "On" + name + "Changing" || method.Name == "On" + name + "Changed")
            .Select(method => method.PartialImplementationPart ?? method)
            .All(method => code.Method(method, scope, Arguments(method, false), true))
        && Quiet(type);

    private static bool Broadcast(ISymbol symbol) => symbol.GetAttributes().Any(attribute => Broadcasts.Contains(attribute.AttributeClass?.ToDisplayString(), StringComparer.Ordinal));

    /// <summary>
    /// Whether what runs when the type raises a change only changes the view: the handlers the code of its chain subscribes
    /// to a change event (lambdas or method groups) and its overrides of <c>OnPropertyChanged</c> and <c>OnPropertyChanging</c>.
    /// </summary>
    public bool Quiet(INamedTypeSymbol type)
    {
        if (_quiet.TryGetValue(type.OriginalDefinition, out var known))
        {
            return known;
        }

        _quiet[type.OriginalDefinition] = true;
        var root = ViewScope.Root(type);
        var quiet = Chain(type).Where(InApp).SelectMany(current => current.DeclaringSyntaxReferences)
                .SelectMany(reference => reference.GetSyntax(code.Cancellation).DescendantNodes().OfType<AssignmentExpressionSyntax>())
                .Where(assignment => assignment.IsKind(SyntaxKind.AddAssignmentExpression) && Subscriptions.Contains(Name(assignment.Left), StringComparer.Ordinal))
                .All(assignment => Handled(assignment, root))
            && Chain(type).Where(InApp).SelectMany(current => current.GetMembers().OfType<IMethodSymbol>())
                .Where(method => method.IsOverride && method.Name is "OnPropertyChanged" or "OnPropertyChanging")
                .All(method => code.Method(method, root, Arguments(method, false), true));
        _quiet[type.OriginalDefinition] = quiet;
        return quiet;
    }

    /// <summary>Whether a subscription to a change event hands it a lambda or a method group that only changes the view, read in the scope of the type that subscribes it.</summary>
    public bool Handled(AssignmentExpressionSyntax assignment, ViewScope root) =>
        code.Semantic(assignment.SyntaxTree).GetOperation(assignment, code.Cancellation) is IEventAssignmentOperation { Adds: true } subscription
        && Unwrapped(subscription.HandlerValue) is { } handler && IsDelegate(handler) && code.Delegated(handler, root, [], out _);

    /// <summary>Whether creating an object only changes the view: one of the app's types, whose constructors and initializers are followed, or a value or collection type of the base library.</summary>
    public bool Creates(IObjectCreationOperation creation, ViewScope scope)
    {
        if (!creation.Arguments.All(argument => code.Runs(argument.Value, scope)) || creation.Type is not INamedTypeSymbol type)
        {
            return false;
        }

        var made = new ViewScope { This = true, Type = type, Body = creation, Outer = scope, Depth = scope.Depth + 1 };
        var initialized = creation.Initializer is null || creation.Initializer.Initializers.All(initializer => code.Runs(initializer, made));
        if (!InApp(type))
        {
            return initialized && ViewLibrary.Holds(type);
        }

        return initialized && scope.Depth <= ViewCode.Deepest && Chain(type).Where(InApp).All(current => Built(current, creation, scope));
    }

    private bool Built(INamedTypeSymbol type, IObjectCreationOperation creation, ViewScope scope)
    {
        var key = type.ToDisplayString();
        if (!_building.Add(key))
        {
            return true;
        }

        try
        {
            var made = ViewScope.Root(type);
            var constructors = SymbolEqualityComparer.Default.Equals(type, creation.Type) && creation.Constructor is { } called ? [called] : type.InstanceConstructors.ToList();
            return Initializers(type).All(value => code.Semantic(value.SyntaxTree).GetOperation(value, code.Cancellation) is { } operation && code.Runs(operation, made))
                && constructors.All(constructor => !constructor.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax(code.Cancellation) is ConstructorDeclarationSyntax)
                    || code.Method(constructor, scope, constructor.Parameters.ToDictionary(parameter => parameter.Ordinal, _ => new ViewBound(false, null, null)), true));
        }
        finally
        {
            _building.Remove(key);
        }
    }

    private IEnumerable<SyntaxNode> Initializers(INamedTypeSymbol type) =>
        type.GetMembers().Where(member => !member.IsStatic).SelectMany(member => member.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax(code.Cancellation)))
            .Select(syntax => syntax switch
            {
                VariableDeclaratorSyntax variable => (SyntaxNode?)variable.Initializer?.Value,
                PropertyDeclarationSyntax property => property.Initializer?.Value,
                _ => null,
            })
            .OfType<SyntaxNode>();

    /// <summary>
    /// Whether a name that binds to nothing is a member CommunityToolkit generates on the type whose code is read: the
    /// property of an <c>[ObservableProperty]</c> field, read or assigned with its hooks, or a <c>[RelayCommand]</c>'s
    /// command, read or told its state changed.
    /// </summary>
    public bool Unbound(IInvalidOperation invalid, ViewScope scope)
    {
        if (scope.Type is not { } type)
        {
            return false;
        }

        return invalid.Syntax switch
        {
            IdentifierNameSyntax name => GeneratedName(type, name.Identifier.ValueText),
            AssignmentExpressionSyntax { Left: IdentifierNameSyntax target } when scope.This && ObservedField(type, target.Identifier.ValueText) is { } field =>
                Hooked(type, target.Identifier.ValueText, field, scope) && code.Listeners.Heard(type, target.Identifier.ValueText) && invalid.ChildOperations.All(child => child.Syntax == target || code.Runs(child, scope)),
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax command, Name.Identifier.ValueText: "NotifyCanExecuteChanged" } } =>
                Generated(type, command.Identifier.ValueText) is not null,
            _ => false,
        };
    }
}
