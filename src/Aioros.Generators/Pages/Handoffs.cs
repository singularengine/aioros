using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Aioros.Generators.Pages;

/// <summary>
/// The operations that hand off to code registered elsewhere, which a call's target does not show: a delegate's
/// <c>Invoke</c>, which belongs to the delegate type whatever the delegate holds, the members of the libraries without
/// Avalonia that run the handlers other code registers (a messenger's <c>Send</c>, an interaction's <c>Handle</c>), and
/// the dynamic operations, bound at run time.
/// </summary>
internal static class Handoffs
{
    private static readonly (string Assembly, string Type, string Member)[] Dispatching =
    [
        ("CommunityToolkit.Mvvm", "T:CommunityToolkit.Mvvm.Messaging.IMessenger", "Send"),
        ("CommunityToolkit.Mvvm", "T:CommunityToolkit.Mvvm.Messaging.IMessengerExtensions", "Send"),
        ("CommunityToolkit.Mvvm", "T:CommunityToolkit.Mvvm.Messaging.WeakReferenceMessenger", "Send"),
        ("CommunityToolkit.Mvvm", "T:CommunityToolkit.Mvvm.Messaging.StrongReferenceMessenger", "Send"),
        ("CommunityToolkit.Mvvm", "T:CommunityToolkit.Mvvm.ComponentModel.ObservableRecipient", "Broadcast"),
        ("ReactiveUI", "T:ReactiveUI.IInteraction`2", "Handle"),
        ("ReactiveUI", "T:ReactiveUI.Interaction`2", "Handle"),
        ("ReactiveUI", "T:ReactiveUI.IMessageBus", "SendMessage"),
        ("ReactiveUI", "T:ReactiveUI.MessageBus", "SendMessage"),
    ];

    /// <summary>
    /// Whether an operation runs code the generator cannot follow whatever its operands: a dynamic operation, a call to a
    /// library member that runs handlers registered elsewhere (<see cref="Dispatches"/>), and a delegate's member that runs
    /// it other than <c>Invoke</c> (<c>DynamicInvoke</c>, <c>BeginInvoke</c>).
    /// </summary>
    public static bool Refused(IOperation operation) => operation switch
    {
        IDynamicInvocationOperation or IDynamicMemberReferenceOperation or IDynamicObjectCreationOperation or IDynamicIndexerAccessOperation => true,
        IInvocationOperation invocation => Dispatches(invocation.TargetMethod) || Indirect(invocation.TargetMethod),
        IMethodReferenceOperation reference => Indirect(reference.Method),
        _ => false,
    };

    /// <summary>
    /// Whether an operation runs a delegate value, which runs only what the body creates (<c>handler()</c>,
    /// <c>handler?.Invoke()</c>, <c>handler.Invoke</c> as a method group, the delegate handed to another assembly's
    /// method, which runs it there), and the value, or nothing where the delegate is not in the body.
    /// </summary>
    public static bool Runs(IOperation operation, out IOperation? value)
    {
        (var runs, value) = operation switch
        {
            IInvocationOperation { TargetMethod.MethodKind: MethodKind.DelegateInvoke } invocation => (true, invocation.Instance),
            IMethodReferenceOperation { Method.MethodKind: MethodKind.DelegateInvoke } reference => (true, reference.Instance),
            IArgumentOperation { Parameter: { Type.TypeKind: TypeKind.Delegate, ContainingAssembly: not ISourceAssemblySymbol } } argument => (true, argument.Value),
            _ => (false, (IOperation?)null),
        };
        return runs;
    }

    /// <summary>Whether a method is one of the library members that run the handlers other code registers.</summary>
    public static bool Dispatches(IMethodSymbol method)
    {
        var original = (method.ReducedFrom ?? method).OriginalDefinition;
        return original.ContainingType is { } type && DocumentationCommentId.CreateDeclarationId(type) is { } id
            && Dispatching.Any(handoff => handoff.Member == original.Name && handoff.Type == id && handoff.Assembly == type.ContainingAssembly?.Name);
    }

    /// <summary>Whether a method is a delegate's that runs it: its <c>Invoke</c>, <c>BeginInvoke</c> or <c>DynamicInvoke</c>.</summary>
    public static bool Delegated(IMethodSymbol method) =>
        method.ContainingType?.TypeKind == TypeKind.Delegate || method.OriginalDefinition.ToDisplayString().StartsWith("System.Delegate.DynamicInvoke(", StringComparison.Ordinal);

    private static bool Indirect(IMethodSymbol method) => method.MethodKind != MethodKind.DelegateInvoke && Delegated(method);

    /// <summary>The code a delegate is created from, a lambda's, a local function's or a method group's, or nothing when it is not created there.</summary>
    public static IOperation? Handler(IOperation operation) => operation switch
    {
        IDelegateCreationOperation creation => Handler(creation.Target),
        IConversionOperation conversion => Handler(conversion.Operand),
        IAnonymousFunctionOperation or IMethodReferenceOperation => operation,
        _ => null,
    };

    /// <summary>A delegate value without its conversions and parentheses, the receiver of a conditional access (<c>handler?.Invoke()</c>) as the value it reads.</summary>
    public static IOperation? Unwrapped(IOperation? operation) => operation switch
    {
        IConversionOperation conversion => Unwrapped(conversion.Operand),
        IParenthesizedOperation parenthesized => Unwrapped(parenthesized.Operand),
        IConditionalAccessInstanceOperation instance when Access(instance) is { } access => Unwrapped(access.Operation),
        _ => operation,
    };

    /// <summary>Whether a value holds no delegate (<c>null</c>, <c>default</c>), so it runs nothing.</summary>
    public static bool Empty(IOperation operation) => operation is IDefaultValueOperation or { ConstantValue: { HasValue: true, Value: null } };

    private static IConditionalAccessOperation? Access(IOperation operation)
    {
        for (var current = operation.Parent; current is not null; current = current.Parent)
        {
            if (current is IConditionalAccessOperation access && access.WhenNotNull.Descendants().Contains(operation))
            {
                return access;
            }
        }

        return null;
    }

    /// <summary>The local a delegate value reads, with the values the body that declares it gives it, none when it is also written another way (an <c>out</c> or <c>ref</c> argument, a deconstruction).</summary>
    public static ISymbol? Local(IOperation operation, out IEnumerable<IOperation> values)
    {
        values = operation is ILocalReferenceOperation reference ? Assignments(reference) : [];
        return (operation as ILocalReferenceOperation)?.Local;
    }

    /// <summary>
    /// The parameter a delegate value reads, with the arguments the calls of its method give it, where every call is in
    /// sight: a private method or a method of the app itself (no other assembly calls into the app) that cannot be
    /// overridden or called through an interface, only ever invoked directly by its name; none when its method is referenced another way
    /// (a method group, <c>nameof</c>, a name that does not bind) or can be called from code out of sight.
    /// </summary>
    public static ISymbol? Parameter(IOperation operation, Compilation app, out IEnumerable<IOperation> values, CancellationToken cancellationToken)
    {
        values = [];
        if (operation is not IParameterReferenceOperation { Parameter: { ContainingSymbol: IMethodSymbol method } parameter })
        {
            return null;
        }

        if (Scope(method.OriginalDefinition, app, cancellationToken) is { } scope && method.ContainingAssembly is ISourceAssemblySymbol source
            && Arguments(method.OriginalDefinition, parameter.OriginalDefinition, scope, source.Compilation, cancellationToken) is { } arguments)
        {
            values = arguments;
        }

        return parameter;
    }

    private static IEnumerable<SyntaxNode>? Scope(IMethodSymbol method, Compilation app, CancellationToken cancellationToken) => method switch
    {
        { MethodKind: not MethodKind.Ordinary } or { IsVirtual: true } or { IsOverride: true } or { IsAbstract: true } => null,
        _ when !method.ExplicitInterfaceImplementations.IsEmpty || method.ContainingType.AllInterfaces.Any(contract => contract.GetMembers(method.Name).Any(member => SymbolEqualityComparer.Default.Equals(method.ContainingType.FindImplementationForInterfaceMember(member), method))) => null,
        { DeclaredAccessibility: Accessibility.Private } => method.ContainingType.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax(cancellationToken)),
        _ when SymbolEqualityComparer.Default.Equals(method.ContainingAssembly, app.Assembly) => app.SyntaxTrees.Select(tree => tree.GetRoot(cancellationToken)),
        _ => null,
    };

    private static List<IOperation>? Arguments(IMethodSymbol method, IParameterSymbol parameter, IEnumerable<SyntaxNode> scope, Compilation compilation, CancellationToken cancellationToken)
    {
        var values = new List<IOperation>();
        foreach (var name in scope.SelectMany(node => node.DescendantNodes().OfType<SimpleNameSyntax>()).Where(name => name.Identifier.ValueText == method.Name))
        {
            var model = compilation.GetSemanticModel(name.SyntaxTree);
            if (model.GetSymbolInfo(name, cancellationToken).Symbol is { } bound && !SymbolEqualityComparer.Default.Equals(bound.OriginalDefinition, method))
            {
                continue;
            }

            var call = name.Parent is MemberAccessExpressionSyntax access && access.Name == name ? access.Parent : name.Parent;
            if (call is not InvocationExpressionSyntax invocation || (invocation.Expression != name && invocation.Expression != name.Parent)
                || model.GetOperation(invocation, cancellationToken) is not IInvocationOperation called
                || called.Arguments.FirstOrDefault(argument => SymbolEqualityComparer.Default.Equals(argument.Parameter?.OriginalDefinition, parameter)) is not { } supplied)
            {
                return null;
            }

            values.Add(supplied.Value);
        }

        return values;
    }

    private static List<IOperation> Assignments(ILocalReferenceOperation reference)
    {
        var root = (IOperation)reference;
        while (root.Parent is { } parent)
        {
            root = parent;
        }

        var values = new List<IOperation>();
        foreach (var operation in root.Descendants())
        {
            switch (operation)
            {
                case IVariableDeclaratorOperation declarator when SymbolEqualityComparer.Default.Equals(declarator.Symbol, reference.Local) && declarator.Initializer is { } initializer:
                    values.Add(initializer.Value);
                    break;
                case IAssignmentOperation { Target: ILocalReferenceOperation target } assignment when SymbolEqualityComparer.Default.Equals(target.Local, reference.Local):
                    values.Add(assignment.Value);
                    break;
                case ILocalReferenceOperation other when SymbolEqualityComparer.Default.Equals(other.Local, reference.Local)
                    && (other.IsDeclaration || other.Parent is IArgumentOperation { Parameter.RefKind: not RefKind.None and not RefKind.In } or ITupleOperation):
                    return [];
            }
        }

        return values;
    }
}
