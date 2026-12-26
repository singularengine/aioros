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
/// Avalonia whose purpose is to run what other code registers (a messenger's <c>Send</c>, an interaction's <c>Handle</c>,
/// a subject's <c>OnNext</c>, a task's completion, a token's cancellation), and the dynamic operations, bound at run time.
/// </summary>
/// <remarks>
/// <see cref="Dispatching"/> lists each such member by the documentation ID of its declaring type, its names, and the
/// assemblies that may declare it, so a type of the same name in the app is not taken for it. A library member that
/// overrides or implements a listed member (<c>Subject&lt;T&gt;.OnNext</c> implements <c>IObserver&lt;T&gt;.OnNext</c>)
/// hands off as the member it implements; a member of the code itself is followed as the command's own code.
/// </remarks>
internal static class Handoffs
{
    private static readonly string[] Runtime = ["System.Runtime", "System.Private.CoreLib", "netstandard", "mscorlib"];

    private static readonly string[] Completions = ["SetResult", "TrySetResult", "SetException", "TrySetException", "SetCanceled", "TrySetCanceled", "SetFromTask", "TrySetFromTask"];

    private static readonly (string[] Assemblies, string Type, string[] Members)[] Dispatching =
    [
        (["CommunityToolkit.Mvvm"], "T:CommunityToolkit.Mvvm.Messaging.IMessenger", ["Send"]),
        (["CommunityToolkit.Mvvm"], "T:CommunityToolkit.Mvvm.Messaging.IMessengerExtensions", ["Send"]),
        (["CommunityToolkit.Mvvm"], "T:CommunityToolkit.Mvvm.ComponentModel.ObservableRecipient", ["Broadcast"]),
        (["Microsoft.Toolkit.Mvvm"], "T:Microsoft.Toolkit.Mvvm.Messaging.IMessenger", ["Send"]),
        (["Microsoft.Toolkit.Mvvm"], "T:Microsoft.Toolkit.Mvvm.Messaging.IMessengerExtensions", ["Send"]),
        (["Microsoft.Toolkit.Mvvm"], "T:Microsoft.Toolkit.Mvvm.ComponentModel.ObservableRecipient", ["Broadcast"]),
        (["GalaSoft.MvvmLight"], "T:GalaSoft.MvvmLight.Messaging.IMessenger", ["Send"]),
        (["GalaSoft.MvvmLight"], "T:GalaSoft.MvvmLight.ViewModelBase", ["Broadcast"]),
        (["ReactiveUI"], "T:ReactiveUI.IInteraction`2", ["Handle"]),
        (["ReactiveUI"], "T:ReactiveUI.Interaction`2", ["Handle"]),
        (["ReactiveUI.Binding"], "T:ReactiveUI.Binding.IInteraction`2", ["Handle"]),
        (["ReactiveUI.Binding"], "T:ReactiveUI.Binding.Interaction`2", ["Handle"]),
        (["ReactiveUI"], "T:ReactiveUI.IMessageBus", ["SendMessage"]),
        (["Prism", "Prism.Events"], "T:Prism.Events.PubSubEvent", ["Publish"]),
        (["Prism", "Prism.Events"], "T:Prism.Events.PubSubEvent`1", ["Publish"]),
        (["MediatR"], "T:MediatR.ISender", ["Send", "CreateStream"]),
        (["MediatR"], "T:MediatR.IPublisher", ["Publish"]),
        (["MediatR"], "T:MediatR.IMediator", ["Send", "Publish", "CreateStream"]),
        (Runtime, "T:System.IObserver`1", ["OnNext", "OnError", "OnCompleted"]),
        (Runtime, "T:System.IProgress`1", ["Report"]),
        (Runtime, "T:System.Threading.Tasks.TaskCompletionSource", Completions),
        (Runtime, "T:System.Threading.Tasks.TaskCompletionSource`1", Completions),
        (Runtime, "T:System.Threading.CancellationTokenSource", ["Cancel", "CancelAsync", "CancelAfter"]),
        (Runtime, "T:System.Threading.SynchronizationContext", ["Post", "Send"]),
        (["System.Threading.Channels"], "T:System.Threading.Channels.ChannelWriter`1", ["WriteAsync", "TryWrite", "Complete", "TryComplete"]),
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

    /// <summary>Whether a method is one of the library members that run what other code registers, or a library member that overrides or implements one.</summary>
    public static bool Dispatches(IMethodSymbol method)
    {
        var original = (method.ReducedFrom ?? method).OriginalDefinition;
        return Dispatching.Any(handoff => handoff.Members.Contains(original.Name)) && Contracts(original).Any(Listed);
    }

    private static bool Listed(IMethodSymbol method) =>
        method.ContainingType is { } type && DocumentationCommentId.CreateDeclarationId(type) is { } id
        && Dispatching.Any(handoff => handoff.Type == id && handoff.Members.Contains(method.Name) && handoff.Assemblies.Contains(type.ContainingAssembly?.Name));

    private static IEnumerable<IMethodSymbol> Contracts(IMethodSymbol method)
    {
        if (method.ContainingAssembly is ISourceAssemblySymbol || method.ContainingType is not { } type)
        {
            return [method];
        }

        var chain = new List<IMethodSymbol> { method };
        for (var overridden = method.OverriddenMethod; overridden is not null; overridden = overridden.OverriddenMethod)
        {
            chain.Add(overridden.OriginalDefinition);
        }

        return chain.Concat(type.AllInterfaces.SelectMany(contract => contract.GetMembers(method.Name)).OfType<IMethodSymbol>()
            .Where(member => type.FindImplementationForInterfaceMember(member) is IMethodSymbol implementation && chain.Contains(implementation.OriginalDefinition, SymbolEqualityComparer.Default))
            .Select(member => member.OriginalDefinition));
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
