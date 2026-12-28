using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// Which calls of the app's own methods always return objects they create: a method no override can replace whose every
/// return is an object created there (Boxlot's inventory, whose <c>Seed()</c> builds its rooms anew for each model), so
/// its result is as new as a <c>new</c> written in place. A return that also stores what it returns, one through a
/// virtual method, one the app's source does not hold, or one deeper than a few calls proves nothing.
/// </summary>
internal sealed class CreatingCalls(Func<SyntaxTree, Compilation?> owning, int depth)
{
    private const int Deepest = 4;

    /// <summary>Whether the call always returns an object it creates, or no object.</summary>
    public bool Created(InvocationExpressionSyntax call) =>
        Returns(call) is { } returns && returns.All(value => value is not AssignmentExpressionSyntax && CreatedMembers.Created(value, Deeper()));

    /// <summary>Whether the call always returns a collection whose every item is an object it creates.</summary>
    public bool Fresh(InvocationExpressionSyntax call) =>
        Returns(call) is { } returns && returns.All(value => value is not AssignmentExpressionSyntax
            && owning(value.SyntaxTree) is { } compilation && CreatedMembers.Fresh(value, compilation.GetSemanticModel(value.SyntaxTree), Deeper()));

    private CreatingCalls Deeper() => new(owning, depth + 1);

    private List<ExpressionSyntax>? Returns(InvocationExpressionSyntax call)
    {
        if (depth >= Deepest || owning(call.SyntaxTree) is not { } compilation
            || compilation.GetSemanticModel(call.SyntaxTree).GetSymbolInfo(call).Symbol is not IMethodSymbol method
            || method.IsVirtual || method.IsAbstract || method.IsExtern || (method.IsOverride && !method.ContainingType.IsSealed)
            || method.DeclaringSyntaxReferences.Length != 1)
        {
            return null;
        }

        var (arrow, block) = method.DeclaringSyntaxReferences[0].GetSyntax() switch
        {
            MethodDeclarationSyntax declared => (declared.ExpressionBody, declared.Body),
            LocalFunctionStatementSyntax local => (local.ExpressionBody, local.Body),
            _ => (null, null),
        };
        if (arrow is not null)
        {
            return [arrow.Expression];
        }

        if (block is null)
        {
            return null;
        }

        var returns = block.DescendantNodes(static node => node is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax))
            .OfType<ReturnStatementSyntax>().ToList();
        return returns.Count > 0 && returns.TrueForAll(static statement => statement.Expression is not null) ? [.. returns.Select(static statement => statement.Expression!)] : null;
    }
}
