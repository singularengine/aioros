using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using static Aioros.Generators.Pages.ViewSymbols;

namespace Aioros.Generators.Pages;

/// <summary>
/// Which values view-only code (<see cref="ViewCode"/>) owns: the model a command runs on, what it creates, the members of
/// an owned object that hold only objects their type's own code creates there (<see cref="CreatedMembers"/>), an item of
/// an owned collection, and a local or parameter given only such values. A parameter a constructor or <c>Receive</c>
/// hands over, a static member or a method's result from outside the app is given, and may be another request's, so a
/// command never writes into it. A value or a string owns nothing to write into, and counts as owned.
/// </summary>
internal sealed class ViewOwners(ViewCode code)
{
    private static readonly HashSet<OperationKind> Made =
    [
        OperationKind.ObjectCreation, OperationKind.ArrayCreation, OperationKind.CollectionExpression, OperationKind.AnonymousObjectCreation, OperationKind.Literal,
        OperationKind.InterpolatedString, OperationKind.DefaultValue, OperationKind.DelegateCreation, OperationKind.AnonymousFunction, OperationKind.With,
        OperationKind.TypeOf, OperationKind.NameOf,
    ];

    private readonly HashSet<ISymbol> _valuing = new(SymbolEqualityComparer.Default);

    private readonly Dictionary<ISymbol, bool> _owned = new(SymbolEqualityComparer.Default);

    /// <summary>Whether the visitor owns a value.</summary>
    public bool Own(IOperation? value, ViewScope scope)
    {
        if (value is null || value.Type is { IsValueType: true } || value.Type?.SpecialType == SpecialType.System_String || Made.Contains(value.Kind))
        {
            return true;
        }

        return value switch
        {
            IConversionOperation conversion => Own(conversion.Operand, scope),
            IParenthesizedOperation parenthesized => Own(parenthesized.Operand, scope),
            IInstanceReferenceOperation => scope.This,
            IParameterReferenceOperation parameter => scope.Parameter(parameter.Parameter)?.Owned ?? false,
            ILocalReferenceOperation local => Valued(local.Local, scope),
            IFieldReferenceOperation field => !field.Field.IsStatic && Receiver(field.Instance, scope) && (!InApp(field.Field) || Owned(field.Field)),
            IPropertyReferenceOperation property => Member(property, scope),
            IArrayElementReferenceOperation element => Own(element.ArrayReference, scope),
            IInvocationOperation invocation => Result(invocation, scope),
            _ => Combined(value, scope),
        };
    }

    private bool Member(IPropertyReferenceOperation property, ViewScope scope) =>
        property.Property.IsIndexer ? Receiver(property.Instance, scope)
        : !property.Property.IsStatic && Receiver(property.Instance, scope) && (!InApp(property.Property) || Owned(property.Property));

    private bool Combined(IOperation value, ViewScope scope) => value switch
    {
        IConditionalOperation conditional => Own(conditional.WhenTrue, scope) && Own(conditional.WhenFalse, scope),
        ICoalesceOperation coalesce => Own(coalesce.Value, scope) && Own(coalesce.WhenNull, scope),
        ISwitchExpressionOperation switched => switched.Arms.All(arm => Own(arm.Value, scope)),
        IConditionalAccessOperation access => Own(access.Operation, scope) && Own(access.WhenNotNull, scope),
        IConditionalAccessInstanceOperation instance => Own(Accessed(instance), scope),
        ISimpleAssignmentOperation assignment => Own(assignment.Value, scope),
        _ => false,
    };

    /// <summary>Whether the object a member is read from or a method runs on is the visitor's own: the code's own object, or an owned value.</summary>
    public bool Receiver(IOperation? instance, ViewScope scope) =>
        instance is null or IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance or InstanceReferenceKind.ImplicitReceiver } ? scope.This : Own(instance, scope);

    /// <summary>Whether a value is a fresh object, never one held elsewhere: a value, a string, or a creation.</summary>
    public bool Fresh(IOperation value) =>
        value.Type is { IsValueType: true } || value.Type?.SpecialType == SpecialType.System_String || value.Syntax is not ExpressionSyntax expression || CreatedMembers.Created(expression, new CreatingCalls(code.Owning, 0));

    /// <summary>Whether a method of the app always returns an object it creates.</summary>
    public bool Creates(IMethodSymbol method) =>
        method.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax(code.Cancellation)).OfType<MethodDeclarationSyntax>()
            .All(declaration => Returns(declaration).All(value => CreatedMembers.Created(value, new CreatingCalls(code.Owning, 0))));

    private static IEnumerable<ExpressionSyntax> Returns(MethodDeclarationSyntax declaration) =>
        declaration.ExpressionBody is { } arrow ? [arrow.Expression]
        : declaration.Body?.DescendantNodes().OfType<ReturnStatementSyntax>().Select(statement => statement.Expression).OfType<ExpressionSyntax>() ?? [];

    private static IOperation? Accessed(IOperation instance)
    {
        for (var current = instance.Parent; current is not null; current = current.Parent)
        {
            if (current is IConditionalAccessOperation access)
            {
                return access.Operation;
            }
        }

        return null;
    }

    /// <summary>Whether what a call returns is the visitor's own: an object the app's method always creates, or what a library call makes of owned receivers and arguments.</summary>
    private bool Result(IInvocationOperation invocation, ViewScope scope)
    {
        var method = invocation.TargetMethod;
        if (method.MethodKind == MethodKind.DelegateInvoke)
        {
            return code.Invoked(invocation, scope, out var creates) && creates;
        }

        if (InApp(method))
        {
            return invocation.Syntax is InvocationExpressionSyntax call && new CreatingCalls(code.Owning, 0).Created(call);
        }

        return (invocation.Instance is null || Own(invocation.Instance, scope))
            && invocation.Arguments.All(argument => IsDelegate(Unwrapped(argument.Value)) || Own(argument.Value, scope));
    }

    /// <summary>Whether every value a local is given (its initializer, its assignments, the collection a loop takes it from, the value a pattern declares it from) is owned.</summary>
    private bool Valued(ILocalSymbol local, ViewScope scope)
    {
        if (!_valuing.Add(local))
        {
            return true;
        }

        try
        {
            var home = Home(local, scope);
            var values = Values(local, scope).ToList();
            return values.Count > 0 && values.All(value => Own(value, home));
        }
        finally
        {
            _valuing.Remove(local);
        }
    }

    private static ViewScope Home(ILocalSymbol local, ViewScope scope)
    {
        for (var current = scope; current is not null; current = current.Outer)
        {
            if (current.Body?.DescendantsAndSelf().Any(operation => Declares(operation, local)) == true)
            {
                return current;
            }
        }

        return scope;
    }

    private static bool Declares(IOperation operation, ILocalSymbol local) => operation switch
    {
        IVariableDeclaratorOperation declarator => SymbolEqualityComparer.Default.Equals(declarator.Symbol, local),
        IForEachLoopOperation loop => loop.Locals.Contains(local, SymbolEqualityComparer.Default),
        IDeclarationPatternOperation pattern => SymbolEqualityComparer.Default.Equals(pattern.DeclaredSymbol, local),
        _ => false,
    };

    /// <summary>The values a local is given in the body that declares it; an <c>out</c> argument is given by the call's receiver.</summary>
    public static IEnumerable<IOperation> Values(ILocalSymbol local, ViewScope scope) =>
        Home(local, scope).Body?.DescendantsAndSelf().Select(operation => Given(operation, local)).OfType<IOperation>() ?? [];

    private static IOperation? Given(IOperation operation, ILocalSymbol local) => operation switch
    {
        IVariableDeclaratorOperation declarator when SymbolEqualityComparer.Default.Equals(declarator.Symbol, local) => declarator.GetVariableInitializer()?.Value,
        ISimpleAssignmentOperation { Target: ILocalReferenceOperation target } assignment when SymbolEqualityComparer.Default.Equals(target.Local, local) => assignment.Value,
        IForEachLoopOperation loop when loop.Locals.Contains(local, SymbolEqualityComparer.Default) => loop.Collection,
        IDeclarationPatternOperation { Parent: IIsPatternOperation matched } pattern when SymbolEqualityComparer.Default.Equals(pattern.DeclaredSymbol, local) => matched.Value,
        IDeclarationExpressionOperation { Expression: ILocalReferenceOperation reference, Parent.Parent: IInvocationOperation call } when SymbolEqualityComparer.Default.Equals(reference.Local, local) => call.Instance ?? call,
        _ => null,
    };

    /// <summary>
    /// Whether a member of the app holds only what its type's own code creates there (<see cref="CreatedMembers"/>): code
    /// outside the type cannot set it, and every value the type's code puts in it is an object created in place.
    /// </summary>
    private bool Owned(ISymbol member)
    {
        if (!_owned.TryGetValue(member.OriginalDefinition, out var owned))
        {
            _owned[member.OriginalDefinition] = owned = member switch
            {
                IFieldSymbol field => field.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal) && Created(field),
                IPropertySymbol property => property.SetMethod is not { DeclaredAccessibility: Accessibility.Public, IsInitOnly: false } && Created(property),
                _ => false,
            };
        }

        return owned;
    }

    private bool Created(ISymbol member)
    {
        var declarations = member.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax(code.Cancellation)).ToList();
        if (declarations.Any(syntax => syntax is PropertyDeclarationSyntax { ExpressionBody: not null }
            || syntax is PropertyDeclarationSyntax { AccessorList: { } accessors } && accessors.Accessors.Any(accessor => accessor.Body is not null || accessor.ExpressionBody is not null)))
        {
            return false;
        }

        var values = declarations.Select(syntax => syntax switch
            {
                VariableDeclaratorSyntax variable => variable.Initializer?.Value,
                PropertyDeclarationSyntax property => property.Initializer?.Value,
                _ => null,
            })
            .OfType<ExpressionSyntax>()
            .Concat(member.ContainingType.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax(code.Cancellation))
                .SelectMany(declaration => declaration.DescendantNodes().OfType<AssignmentExpressionSyntax>())
                .Where(assignment => code.Semantic(assignment.SyntaxTree).GetSymbolInfo(assignment.Left, code.Cancellation).Symbol is { } target && SymbolEqualityComparer.Default.Equals(target.OriginalDefinition, member.OriginalDefinition))
                .Select(assignment => assignment.Right))
            .ToList();
        var calls = new CreatingCalls(code.Owning, 0);
        return values.Count > 0 && values.All(value => CreatedMembers.Created(value, calls));
    }
}
