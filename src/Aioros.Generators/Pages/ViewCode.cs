using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using static Aioros.Generators.Pages.ViewSymbols;

namespace Aioros.Generators.Pages;

/// <summary>
/// Reads code for the view-only proof (<see cref="ViewCommands"/>): every operation a body runs, the calls followed into
/// the app's code with what each argument is (the visitor's own object or one it was given, a delegate and where it was
/// created), the base library's members it may run (<see cref="ViewLibrary"/>), its writes (<see cref="ViewWrites"/>)
/// and what it owns (<see cref="ViewOwners"/>).
/// </summary>
internal sealed class ViewCode
{
    public const int Deepest = 24;

    private static readonly HashSet<OperationKind> Refused =
    [
        OperationKind.Await, OperationKind.Lock, OperationKind.EventAssignment, OperationKind.DynamicInvocation, OperationKind.DynamicMemberReference,
        OperationKind.DynamicObjectCreation, OperationKind.DynamicIndexerAccess, OperationKind.FunctionPointerInvocation, OperationKind.AddressOf,
        OperationKind.RaiseEvent, OperationKind.DeconstructionAssignment,
    ];

    private readonly HashSet<string> _following = new(StringComparer.Ordinal);

    private readonly Dictionary<string, bool> _methods = new(StringComparer.Ordinal);

    private readonly Compilation _app;

    private List<INamedTypeSymbol>? _types;

    public ViewCode(Compilation app, CancellationToken cancellationToken)
    {
        _app = app;
        Cancellation = cancellationToken;
        Writes = new ViewWrites(this);
        Owners = new ViewOwners(this);
        Listeners = new ViewListeners(this);
    }

    public CancellationToken Cancellation { get; }

    public ViewWrites Writes { get; }

    public ViewOwners Owners { get; }

    public ViewListeners Listeners { get; }

    public IEnumerable<SyntaxTree> Trees => _app.SyntaxTrees;

    public IEnumerable<string> References => _app.ReferencedAssemblyNames.Select(identity => identity.Name);

    public SemanticModel Semantic(SyntaxTree tree) => _app.GetSemanticModel(tree);

    public Compilation? Owning(SyntaxTree tree) => _app.ContainsSyntaxTree(tree) ? _app : null;

    /// <summary>Whether a method of the app only changes the view, run on an object the visitor owns or not, with these arguments.</summary>
    public bool Method(IMethodSymbol method, ViewScope caller, Dictionary<int, ViewBound> arguments, bool owned = true)
    {
        var original = method.OriginalDefinition.PartialImplementationPart ?? method.OriginalDefinition;
        if (original.IsExtern || caller.Depth > Deepest)
        {
            return false;
        }

        if (Accessor(original))
        {
            return true;
        }

        if (Body(original) is not { } body)
        {
            return original.IsPartialDefinition;
        }

        var key = original.ToDisplayString() + "|" + owned + "|" + string.Join(",", arguments.OrderBy(pair => pair.Key).Select(pair => pair.Value.Owned + (pair.Value.Given is null ? string.Empty : "d")));
        var remembered = arguments.Values.All(bound => bound.Given is null);
        if (remembered && _methods.TryGetValue(key, out var known))
        {
            return known;
        }

        if (!_following.Add(key))
        {
            return true;
        }

        try
        {
            var runs = Runs(body, new ViewScope { This = owned, Type = original.ContainingType, Parameters = arguments, Owner = original, Body = body, Depth = caller.Depth + 1 });
            if (remembered && _following.Count == 1)
            {
                _methods[key] = runs;
            }

            return runs;
        }
        finally
        {
            _following.Remove(key);
        }
    }

    private IOperation? Body(IMethodSymbol method) =>
        method.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax(Cancellation))
            .Where(syntax => syntax is BaseMethodDeclarationSyntax { Body: not null } or BaseMethodDeclarationSyntax { ExpressionBody: not null } or AccessorDeclarationSyntax or ArrowExpressionClauseSyntax)
            .Where(syntax => _app.ContainsSyntaxTree(syntax.SyntaxTree))
            .Select(syntax => Semantic(syntax.SyntaxTree).GetOperation(syntax, Cancellation))
            .FirstOrDefault(operation => operation is not null);

    /// <summary>
    /// Whether a delegate a body was given only changes the view: a lambda read in the scope that created it, its
    /// parameters given <paramref name="arguments"/>, or a method group called on its target; and whether what it
    /// returns is an object it creates.
    /// </summary>
    public bool Delegated(IOperation target, ViewScope home, Dictionary<int, ViewBound> arguments, out bool creates)
    {
        creates = false;
        switch (target)
        {
            case IAnonymousFunctionOperation lambda:
                var scope = new ViewScope { This = home.This, Type = home.Type, Parameters = arguments, Owner = lambda.Symbol.OriginalDefinition, Body = lambda.Body, Outer = home, Depth = home.Depth + 1 };
                creates = lambda.Body.Descendants().OfType<IReturnOperation>().Select(returned => returned.ReturnedValue).OfType<IOperation>().All(value => Owners.Own(value, scope) && Owners.Fresh(value));
                return Runs(lambda.Body, scope);
            case IMethodReferenceOperation reference when InApp(reference.Method) && reference.Method.ContainingType.TypeKind != TypeKind.Interface:
                creates = Owners.Creates(reference.Method);
                var owned = reference.Method.IsStatic || Owners.Receiver(reference.Instance, home);
                return Implementations(reference.Method).All(method => Method(method, home, arguments, owned));
            default:
                return false;
        }
    }

    /// <summary>Whether an operation and everything it contains only change the view.</summary>
    public bool Runs(IOperation? operation, ViewScope scope)
    {
        Cancellation.ThrowIfCancellationRequested();
        if (operation is null)
        {
            return true;
        }

        if (Refused.Contains(operation.Kind))
        {
            return false;
        }

        return operation switch
        {
            IInvalidOperation invalid => Writes.Unbound(invalid, scope),
            IInvocationOperation invocation => Calls(invocation, scope),
            IObjectCreationOperation creation => Writes.Creates(creation, scope),
            ISimpleAssignmentOperation assignment => Writes.Writes(assignment.Target, scope, assignment.Value) && Runs(assignment.Value, scope),
            IAssignmentOperation compound => Writes.Writes(compound.Target, scope, null) && Writes.Reads(compound.Target, scope) && Runs(compound.Value, scope),
            IIncrementOrDecrementOperation step => Writes.Writes(step.Target, scope, null) && Writes.Reads(step.Target, scope),
            IPropertyReferenceOperation or IFieldReferenceOperation or IArrayElementReferenceOperation => Writes.Reads(operation, scope),
            IAnonymousFunctionOperation lambda => Delegated(lambda, scope, [], out _),
            ILocalFunctionOperation => true,
            _ => operation.ChildOperations.All(child => Runs(child, scope)),
        };
    }

    /// <summary>Whether a call only changes the view: the app's code followed with its arguments, a delegate it was given read where it was created, or a member of the base library this receiver may run (<see cref="ViewLibrary"/>).</summary>
    private bool Calls(IInvocationOperation invocation, ViewScope scope)
    {
        var delegates = invocation.Arguments.Select(argument => Unwrapped(argument.Value)).Where(IsDelegate).OfType<IOperation>().ToList();
        if (!invocation.Arguments.Where(argument => !Passes(argument, delegates)).All(argument => Passed(argument, scope)) || !Runs(invocation.Instance, scope))
        {
            return false;
        }

        return invocation.TargetMethod.MethodKind switch
        {
            MethodKind.DelegateInvoke => Invoked(invocation, scope, out _),
            MethodKind.LocalFunction => delegates.Count == 0 && Local(invocation, scope),
            _ when InApp(invocation.TargetMethod) => App(invocation, scope, delegates),
            _ => Library(invocation, scope, delegates),
        };
    }

    private static bool Passes(IArgumentOperation argument, List<IOperation> delegates) => Unwrapped(argument.Value) is { } value && delegates.Contains(value);

    private bool Passed(IArgumentOperation argument, ViewScope scope) =>
        Runs(argument.Value, scope) && (argument.Parameter?.RefKind is null or RefKind.None or RefKind.In or RefKind.RefReadOnlyParameter || Writes.Writes(argument.Value, scope, null));

    private bool App(IInvocationOperation invocation, ViewScope scope, List<IOperation> delegates)
    {
        var method = invocation.TargetMethod;
        if (method.ContainingType.TypeKind == TypeKind.Interface)
        {
            return false;
        }

        var arguments = invocation.Arguments.Where(argument => argument.Parameter is not null).ToDictionary(argument => argument.Parameter!.Ordinal, argument => Bound(argument, scope, delegates));
        var owned = method.IsStatic || Owners.Receiver(invocation.Instance, scope);
        return Implementations(method).All(implementation => Method(implementation, scope, arguments, owned));
    }

    private ViewBound Bound(IArgumentOperation argument, ViewScope scope, List<IOperation> delegates) => Unwrapped(argument.Value) switch
    {
        { } value when delegates.Contains(value) => new ViewBound(true, value, scope),
        IParameterReferenceOperation passed when scope.Parameter(passed.Parameter) is { Given: not null } given => given,
        _ => new ViewBound(Owners.Own(argument.Value, scope), null, null),
    };

    private bool Library(IInvocationOperation invocation, ViewScope scope, List<IOperation> delegates)
    {
        var method = invocation.TargetMethod;
        var source = invocation.Instance ?? invocation.Arguments.FirstOrDefault(argument => !Passes(argument, delegates))?.Value;
        var items = source is null || Owners.Own(source, scope);
        var notifies = scope.This && invocation.Instance is null or IInstanceReferenceOperation && scope.Type is { } type && Writes.Quiet(type);
        return ViewLibrary.Runs(method, method.IsStatic ? items : Owners.Receiver(invocation.Instance, scope), notifies)
            && (!ViewLibrary.Changes(method) || source?.Type is not { } changed || Listeners.Heard(changed, null))
            && delegates.All(value => Delegated(value, scope, Items(value, items), out _));
    }

    /// <summary>The parameters of a delegate a library call runs over a source's items: each given what the source is.</summary>
    private static Dictionary<int, ViewBound> Items(IOperation value, bool owned) =>
        (value is IAnonymousFunctionOperation lambda ? lambda.Symbol.Parameters : ((IMethodReferenceOperation)value).Method.Parameters)
            .ToDictionary(parameter => parameter.Ordinal, _ => new ViewBound(owned, null, null));

    /// <summary>Whether a delegate a body invokes only changes the view: a parameter or a local given a lambda or a method group, read with the invocation's arguments.</summary>
    public bool Invoked(IInvocationOperation invocation, ViewScope scope, out bool creates)
    {
        creates = false;
        var (target, home) = Unwrapped(invocation.Instance) switch
        {
            IParameterReferenceOperation parameter when scope.Parameter(parameter.Parameter) is { Given: { } given, Home: { } created } => (given, created),
            ILocalReferenceOperation local when ViewOwners.Values(local.Local, scope).Take(2).ToList() is { Count: 1 } only && IsDelegate(Unwrapped(only[0])) => (Unwrapped(only[0]), scope),
            _ => ((IOperation?)null, (ViewScope?)null),
        };
        if (target is null || home is null)
        {
            return false;
        }

        var arguments = invocation.Arguments.Where(argument => argument.Parameter is not null).ToDictionary(argument => argument.Parameter!.Ordinal, argument => new ViewBound(Owners.Own(argument.Value, scope), null, null));
        return Delegated(target, home, arguments, out creates);
    }

    private bool Local(IInvocationOperation invocation, ViewScope scope)
    {
        var function = invocation.TargetMethod.OriginalDefinition;
        var declaration = scope.Body?.Descendants().OfType<ILocalFunctionOperation>().FirstOrDefault(local => SymbolEqualityComparer.Default.Equals(local.Symbol, function));
        var key = "local|" + function.ToDisplayString();
        if (declaration is null || scope.Depth > Deepest || !_following.Add(key))
        {
            return declaration is not null && scope.Depth <= Deepest;
        }

        try
        {
            var arguments = invocation.Arguments.Where(argument => argument.Parameter is not null).ToDictionary(argument => argument.Parameter!.Ordinal, argument => new ViewBound(Owners.Own(argument.Value, scope), null, null));
            var inner = new ViewScope { This = scope.This, Type = scope.Type, Parameters = arguments, Owner = function, Body = declaration, Outer = scope, Depth = scope.Depth + 1 };
            return declaration.ChildOperations.All(child => Runs(child, inner));
        }
        finally
        {
            _following.Remove(key);
        }
    }

    /// <summary>The app's code a call may run: the method itself, or every override of it in the app when it is abstract or virtual.</summary>
    public IEnumerable<IMethodSymbol> Implementations(IMethodSymbol method)
    {
        var original = method.OriginalDefinition;
        var overridable = (original.IsAbstract || original.IsVirtual || original.IsOverride) && !original.IsSealed && original.MethodKind == MethodKind.Ordinary;
        var found = overridable ? AppTypes().SelectMany(type => type.GetMembers(original.Name).OfType<IMethodSymbol>()).Where(candidate => Overrides(candidate, original)).ToList() : [];
        return original.IsAbstract ? found : found.Prepend(original);
    }

    private static bool Overrides(IMethodSymbol candidate, IMethodSymbol method)
    {
        for (var current = candidate.OverriddenMethod; current is not null; current = current.OverriddenMethod)
        {
            if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, method))
            {
                return true;
            }
        }

        return false;
    }

    private List<INamedTypeSymbol> AppTypes() => _types ??= [.. Types(_app.Assembly.GlobalNamespace)];

    private static IEnumerable<INamedTypeSymbol> Types(INamespaceSymbol space) =>
        space.GetTypeMembers().SelectMany(Nested).Concat(space.GetNamespaceMembers().SelectMany(Types));

    private static IEnumerable<INamedTypeSymbol> Nested(INamedTypeSymbol type) => new[] { type }.Concat(type.GetTypeMembers().SelectMany(Nested));
}
