using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// Which calls of the app's own methods always return objects they create: a method no override can replace whose every
/// return is an object created there, written in place or held by a local nothing else holds (Boxlot's inventory, whose
/// <c>Seed()</c> builds its rooms anew for each model, and Mend's cafe, whose tables are filled in locals first), so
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

    /// <summary>
    /// Whether a name is a local that holds an object it creates: declared with one, never assigned again, and otherwise
    /// only the receiver of its own members (<c>electrics.Repairs.Add(...)</c>), so nothing else can be holding it.
    /// </summary>
    public bool Local(IdentifierNameSyntax name)
    {
        if (owning(name.SyntaxTree) is not { } compilation
            || compilation.GetSemanticModel(name.SyntaxTree).GetSymbolInfo(name).Symbol is not ILocalSymbol local
            || local.DeclaringSyntaxReferences.Length != 1
            || local.DeclaringSyntaxReferences[0].GetSyntax() is not VariableDeclaratorSyntax { Initializer.Value: { } initial } declarator
            || !CreatedMembers.Created(initial, this)
            || declarator.FirstAncestorOrSelf<SyntaxNode>(static node => node is BlockSyntax or ArrowExpressionClauseSyntax) is not { } body)
        {
            return false;
        }

        var semantic = compilation.GetSemanticModel(name.SyntaxTree);
        return body.DescendantNodes().OfType<IdentifierNameSyntax>()
            .Where(use => use != name && use.Identifier.ValueText == local.Name && SymbolEqualityComparer.Default.Equals(semantic.GetSymbolInfo(use).Symbol, local))
            .All(static use => use.Parent is MemberAccessExpressionSyntax access && access.Expression == use);
    }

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
