using System;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// Reads of properties another generator writes, which do not bind in the generator's compilation: where a name is
/// written, and what an expression binds to once those reads name the fields the generated getters return.
/// </summary>
internal static class GeneratedReads
{
    /// <summary>
    /// The member an expression reaches once every unbound name it reads on the model itself, bare or after
    /// <c>this.</c>, is replaced by the field <paramref name="field"/> names for it; nothing when the expression is
    /// written, reads no such name, or still does not bind.
    /// </summary>
    public static ISymbol? Bind(SemanticModel model, ExpressionSyntax expression, Func<string, string?> field, CancellationToken cancellationToken)
    {
        if (Assigned(expression))
        {
            return null;
        }

        var reads = expression.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>()
            .Where(name => Own(name) && !Assigned(name) && !SyntaxFacts.IsInTypeOnlyContext(name) && Unbound(model.GetSymbolInfo(name, cancellationToken)))
            .Select(name => (name, field: field(name.Identifier.ValueText)))
            .Where(read => read.field is not null)
            .ToDictionary(read => read.name, read => read.field!);
        return reads.Count == 0
            ? null
            : model.GetSpeculativeSymbolInfo(expression.SpanStart, expression.ReplaceNodes(reads.Keys, (name, _) => SyntaxFactory.IdentifierName(reads[name]).WithTriviaFrom(name)), SpeculativeBindingOption.BindAsExpression).Symbol;
    }

    /// <summary>
    /// Whether a name binds to nothing in the generator's compilation, or only to a type or a namespace, which a member
    /// of the model's type of the same name hides where the generated property exists (<c>Status</c> beside a type
    /// <c>Status</c>); a local, a parameter or a type parameter comes first and keeps its name.
    /// </summary>
    private static bool Unbound(SymbolInfo info) =>
        (info.Symbol is null ? info.CandidateSymbols : [info.Symbol]).All(symbol => symbol is INamedTypeSymbol or INamespaceSymbol);

    /// <summary>Whether a name is read on the model itself: bare, the receiver of a member access, or after <c>this.</c>.</summary>
    private static bool Own(IdentifierNameSyntax name) =>
        name.Parent is not MemberAccessExpressionSyntax access || access.Expression == name || access.Expression is ThisExpressionSyntax;

    /// <summary>Whether an expression is written where it stands: assigned, incremented, deconstructed into, or passed or taken by reference.</summary>
    public static bool Assigned(ExpressionSyntax expression)
    {
        SyntaxNode node = expression.Parent is MemberAccessExpressionSyntax access && access.Name == expression ? access : expression;
        while (true)
        {
            switch (node.Parent)
            {
                case ParenthesizedExpressionSyntax or TupleExpressionSyntax:
                    node = node.Parent;
                    continue;
                case ArgumentSyntax { Parent: TupleExpressionSyntax tuple }:
                    node = tuple;
                    continue;
                case ArgumentSyntax argument:
                    return !argument.RefKindKeyword.IsKind(SyntaxKind.None);
                case AssignmentExpressionSyntax assignment:
                    return assignment.Left == node;
                case PrefixUnaryExpressionSyntax prefix:
                    return prefix.IsKind(SyntaxKind.PreIncrementExpression) || prefix.IsKind(SyntaxKind.PreDecrementExpression);
                case PostfixUnaryExpressionSyntax postfix:
                    return postfix.IsKind(SyntaxKind.PostIncrementExpression) || postfix.IsKind(SyntaxKind.PostDecrementExpression);
                case RefExpressionSyntax:
                    return true;
                default:
                    return false;
            }
        }
    }
}
