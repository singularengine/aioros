using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// The members a type is given rather than builds: those its code only ever assigns from a parameter (a service a
/// constructor takes, the data a loader's <c>Receive</c> hands it), a static member (a shared instance) or a member of
/// one of those. An object a model is given may be shared with other requests, so a snapshot never writes into one;
/// one its own code builds is its own.
/// </summary>
internal sealed class GivenMembers
{
    private readonly Dictionary<ISymbol, (bool Given, bool Static)> _members = new(SymbolEqualityComparer.Default);

    private GivenMembers()
    {
    }

    /// <summary>Reads the assignments of <paramref name="type"/>'s own declarations, each bound in the compilation that holds its tree.</summary>
    public static GivenMembers Of(INamedTypeSymbol type, Func<SyntaxTree, Compilation?> compilation)
    {
        var given = new GivenMembers();
        foreach (var declaration in type.DeclaringSyntaxReferences.Select(static reference => reference.GetSyntax()).OfType<TypeDeclarationSyntax>())
        {
            if (compilation(declaration.SyntaxTree) is not { } owner)
            {
                continue;
            }

            var semantic = owner.GetSemanticModel(declaration.SyntaxTree);
            given.Read(semantic, declaration);
        }

        return given;
    }

    /// <summary>Whether every value the type's code assigns to the member (a field, or a property by its symbol) is given, and there is at least one.</summary>
    public bool Given(ISymbol member) => _members.TryGetValue(member.OriginalDefinition, out var given) && given.Given;

    /// <summary>Whether the member is given and one of its values comes from a static member: an instance every request shares.</summary>
    public bool Shared(ISymbol member) => _members.TryGetValue(member.OriginalDefinition, out var given) && given is { Given: true, Static: true };

    private void Read(SemanticModel semantic, TypeDeclarationSyntax declaration)
    {
        foreach (var node in declaration.DescendantNodes())
        {
            switch (node)
            {
                case AssignmentExpressionSyntax assignment when assignment.IsKind(SyntaxKind.SimpleAssignmentExpression):
                    Note(semantic, assignment.Left, assignment.Right);
                    break;
                case AssignmentExpressionSyntax assignment:
                    Note(semantic, assignment.Left, null);
                    break;
                case VariableDeclaratorSyntax { Initializer: { } initializer } variable when variable.Parent?.Parent is FieldDeclarationSyntax && semantic.GetDeclaredSymbol(variable) is IFieldSymbol field:
                    Note(field, Given(semantic, initializer.Value));
                    break;
                case PropertyDeclarationSyntax { Initializer: { } initializer } property when semantic.GetDeclaredSymbol(property) is { } symbol:
                    Note(symbol, Given(semantic, initializer.Value));
                    break;
            }
        }
    }

    private void Note(SemanticModel semantic, ExpressionSyntax target, ExpressionSyntax? value)
    {
        if (target is IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax }
            && semantic.GetSymbolInfo(target).Symbol is { IsStatic: false } symbol and (IFieldSymbol or IPropertySymbol))
        {
            Note(symbol, value is null ? Source.None : Given(semantic, value));
        }
    }

    private void Note(ISymbol member, Source source)
    {
        var key = member.OriginalDefinition;
        var before = _members.TryGetValue(key, out var known) ? known : (Given: true, Static: false);
        _members[key] = (before.Given && source != Source.None, before.Static || source == Source.Static);
    }

    private static Source Given(SemanticModel semantic, ExpressionSyntax value) => value switch
    {
        ParenthesizedExpressionSyntax parenthesized => Given(semantic, parenthesized.Expression),
        CastExpressionSyntax cast => Given(semantic, cast.Expression),
        PostfixUnaryExpressionSyntax suppressed when suppressed.IsKind(SyntaxKind.SuppressNullableWarningExpression) => Given(semantic, suppressed.Operand),
        BinaryExpressionSyntax coalesced when coalesced.IsKind(SyntaxKind.CoalesceExpression) && coalesced.Right is ThrowExpressionSyntax => Given(semantic, coalesced.Left),
        IdentifierNameSyntax or MemberAccessExpressionSyntax => semantic.GetSymbolInfo(value).Symbol switch
        {
            IParameterSymbol => Source.Parameter,
            IFieldSymbol { IsStatic: true } or IPropertySymbol { IsStatic: true } => Source.Static,
            IFieldSymbol or IPropertySymbol when value is MemberAccessExpressionSyntax access => Given(semantic, access.Expression),
            _ => Source.None,
        },
        _ => Source.None,
    };

    private enum Source
    {
        None,
        Parameter,
        Static,
    }
}
