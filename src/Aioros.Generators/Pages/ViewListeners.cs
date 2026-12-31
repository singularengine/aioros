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
/// Who hears a change a view-only command makes (<see cref="ViewCommands"/>): the handlers the app's code subscribes,
/// wherever it subscribes them, to the change events of the object that changes, the properties and objects ReactiveUI,
/// DynamicData and Rx observe, and a library base whose change notification the generator cannot read.
/// </summary>
internal sealed class ViewListeners(ViewCode code)
{
    private static readonly string[] Events = ["PropertyChanged", "PropertyChanging", "CollectionChanged"];

    private static readonly string[] Observers = ["ReactiveUI", "DynamicData", "System.Reactive"];

    private static readonly string[] Notifiers = ["CommunityToolkit.Mvvm.ComponentModel", "System.Collections.ObjectModel"];

    private List<(ITypeSymbol Receiver, AssignmentExpressionSyntax Assignment, INamedTypeSymbol Home)>? _subscriptions;

    private (HashSet<IPropertySymbol> Properties, List<ITypeSymbol> Objects)? _observed;

    /// <summary>Whether changing this object, or this property of it, is heard only by code that changes the view.</summary>
    public bool Heard(ITypeSymbol type, string? property)
    {
        if (Chain(type).Any(current => !InApp(current) && Notifying(current) && !Notifiers.Contains(current.ContainingNamespace?.ToDisplayString(), StringComparer.Ordinal)))
        {
            return false;
        }

        var (properties, objects) = Observed();
        return !objects.Any(observed => Related(type, observed))
            && (property is null || !properties.Any(observed => observed.Name == property && Related(type, observed.ContainingType)))
            && Subscriptions().Where(subscription => Related(type, subscription.Receiver)).All(subscription => code.Writes.Handled(subscription.Assignment, ViewScope.Root(subscription.Home)));
    }

    private static bool Notifying(INamedTypeSymbol type) =>
        type.AllInterfaces.Append(type).Any(contract => contract.ToDisplayString() is "System.ComponentModel.INotifyPropertyChanged" or "System.Collections.Specialized.INotifyCollectionChanged");

    private static bool Related(ITypeSymbol subject, ITypeSymbol other) =>
        other is ITypeParameterSymbol || other.SpecialType == SpecialType.System_Object || Derives(subject, other) || Derives(other, subject);

    private static bool Derives(ITypeSymbol type, ITypeSymbol other) =>
        Chain(type).Any(current => SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, other.OriginalDefinition))
        || type.AllInterfaces.Any(contract => SymbolEqualityComparer.Default.Equals(contract.OriginalDefinition, other.OriginalDefinition));

    private List<(ITypeSymbol Receiver, AssignmentExpressionSyntax Assignment, INamedTypeSymbol Home)> Subscriptions() => _subscriptions ??= [..
        from tree in code.Trees
        from assignment in tree.GetRoot(code.Cancellation).DescendantNodes().OfType<AssignmentExpressionSyntax>()
        where assignment.IsKind(SyntaxKind.AddAssignmentExpression) && Events.Contains(Name(assignment.Left), StringComparer.Ordinal)
        let semantic = code.Semantic(tree)
        let home = semantic.GetEnclosingSymbol(assignment.SpanStart, code.Cancellation)?.ContainingType
        where home is not null
        let subscription = semantic.GetOperation(assignment, code.Cancellation) as IEventAssignmentOperation
        where subscription?.EventReference is not null
        select (Receiver(subscription.EventReference as IEventReferenceOperation, home), assignment, home)];

    private static ITypeSymbol Receiver(IEventReferenceOperation? reference, INamedTypeSymbol home) =>
        reference?.Instance is { Type: { } type } and not IInstanceReferenceOperation ? type : home;

    private (HashSet<IPropertySymbol> Properties, List<ITypeSymbol> Objects) Observed()
    {
        if (_observed is { } known)
        {
            return known;
        }

        var properties = new HashSet<IPropertySymbol>(SymbolEqualityComparer.Default);
        var objects = new List<ITypeSymbol>();
        var observing = code.References.Any(name => Observers.Any(observer => name.StartsWith(observer, StringComparison.Ordinal)));
        var invocations = observing ? code.Trees.SelectMany(Invocations) : [];
        foreach (var invocation in invocations.Where(invocation => Observers.Any(observer => invocation.TargetMethod.ContainingAssembly?.Name.StartsWith(observer, StringComparison.Ordinal) == true)))
        {
            Observe(invocation, properties, objects);
        }

        _observed = (properties, objects);
        return (properties, objects);
    }

    private IEnumerable<IInvocationOperation> Invocations(SyntaxTree tree) =>
        tree.GetRoot(code.Cancellation).DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Select(syntax => code.Semantic(tree).GetOperation(syntax, code.Cancellation)).OfType<IInvocationOperation>();

    private static void Observe(IInvocationOperation invocation, HashSet<IPropertySymbol> properties, List<ITypeSymbol> objects)
    {
        var trees = invocation.Arguments.Where(argument => argument.Parameter?.Type is INamedTypeSymbol { Name: "Expression" } parameter
            && parameter.ContainingNamespace?.ToDisplayString() == "System.Linq.Expressions").ToList();
        if (trees.Count > 0)
        {
            properties.UnionWith(trees.SelectMany(argument => argument.Value.Descendants()).OfType<IPropertyReferenceOperation>().Select(read => read.Property.OriginalDefinition));
            return;
        }

        objects.AddRange(invocation.Arguments.Select(argument => argument.Value).Prepend(invocation.Instance).OfType<IOperation>()
            .Select(value => Unwrapped(value)?.Type).OfType<INamedTypeSymbol>().Where(Notifying));
    }
}
