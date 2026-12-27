using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// What a type's own code changes once an instance is constructed: the fields and properties it assigns, steps or passes
/// by reference, and the collections it changes in place, in its methods, accessors, local functions and in the lambdas
/// its constructors and initializers create (a command's body, a handler), never in the constructors and initializers
/// themselves. A member changed only while the instance is built holds what it was built with, which a model created
/// again for the next post holds too; one changed afterwards is the state the desktop's instance keeps between clicks.
/// A name that binds to nothing is a property another generator writes from a field (CommunityToolkit.Mvvm's
/// <c>[ObservableProperty]</c>), kept by its name.
/// </summary>
internal sealed class StateWrites
{
    private static readonly HashSet<string> Verbs = new(StringComparer.Ordinal)
    {
        "Add", "AddRange", "Insert", "InsertRange", "Remove", "RemoveAt", "RemoveAll", "RemoveRange", "RemoveWhere", "Clear", "Move",
        "Sort", "Reverse", "Push", "Pop", "TryPop", "Enqueue", "Dequeue", "TryDequeue", "TryAdd", "TryRemove", "UnionWith", "ExceptWith", "IntersectWith", "SymmetricExceptWith",
    };

    private readonly HashSet<ISymbol> _assigned = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ISymbol> _changed = new(SymbolEqualityComparer.Default);
    private readonly HashSet<string> _assignedNames = new(StringComparer.Ordinal);
    private readonly HashSet<string> _changedNames = new(StringComparer.Ordinal);
    private readonly HashSet<ISymbol> _creating = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<ISymbol, List<ExpressionSyntax>> _built = new(SymbolEqualityComparer.Default);

    private StateWrites()
    {
    }

    /// <summary>Reads the writes of <paramref name="type"/>'s own declarations, each bound in the compilation that holds its tree.</summary>
    public static StateWrites Of(INamedTypeSymbol type, Func<SyntaxTree, Compilation?> compilation)
    {
        var writes = new StateWrites();
        foreach (var declaration in type.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax()).OfType<TypeDeclarationSyntax>())
        {
            if (compilation(declaration.SyntaxTree) is not { } owner)
            {
                continue;
            }

            var semantic = owner.GetSemanticModel(declaration.SyntaxTree);
            foreach (var member in declaration.Members)
            {
                writes.Read(semantic, member);
            }
        }

        return writes;
    }

    /// <summary>Whether the type's code assigns the member after construction, by its symbol or, for a generated property, its name.</summary>
    public bool Assigns(ISymbol member) => _assigned.Contains(member) || _assignedNames.Contains(member.Name);

    /// <summary>Whether the type's code changes the collection the member holds in place after construction.</summary>
    public bool Changes(ISymbol member) => _changed.Contains(member) || _changedNames.Contains(member.Name);

    /// <summary>Whether the type's code adds to the collection the member holds an object it creates there (<c>_all.Add(new Tally(…))</c>, or a local it created), so the collection owns its items (GENERATOR-692).</summary>
    public bool Creates(ISymbol member) => _creating.Contains(member);

    /// <summary>Whether the type's code assigns a property another generator writes, by the property's name.</summary>
    public bool AssignsNamed(string name) => _assignedNames.Contains(name);

    /// <summary>Whether the type's code changes in place the collection a property another generator writes holds, by the property's name.</summary>
    public bool ChangesNamed(string name) => _changedNames.Contains(name);

    /// <summary>
    /// Whether the member is given its own new instance whenever the type's code assigns it while the instance is built
    /// (<c>Board { get; } = new()</c>, <c>_board = new Board(…)</c> in a constructor), so a model created again owns a
    /// new one too; not for one assigned from a parameter, a service or a shared instance, nor for one never assigned.
    /// </summary>
    public bool Owns(ISymbol member) =>
        _built.TryGetValue(member, out var values) && values.Count > 0
        && values.TrueForAll(static value => value is ObjectCreationExpressionSyntax or ImplicitObjectCreationExpressionSyntax or CollectionExpressionSyntax);

    private void Read(SemanticModel semantic, MemberDeclarationSyntax member)
    {
        switch (member)
        {
            case ConstructorDeclarationSyntax constructor:
                Built(semantic, constructor);
                Deferred(semantic, constructor);
                break;
            case MethodDeclarationSyntax { Identifier.ValueText: "Receive", ParameterList.Parameters.Count: 1 } receive when receive.Modifiers.Any(SyntaxKind.PublicKeyword):
                Built(semantic, receive);
                Deferred(semantic, receive);
                break;
            case FieldDeclarationSyntax field:
                foreach (var variable in field.Declaration.Variables.Where(static variable => variable.Initializer is not null))
                {
                    if (semantic.GetDeclaredSymbol(variable) is { } symbol)
                    {
                        Note(symbol, variable.Initializer!.Value);
                    }

                    Deferred(semantic, variable.Initializer!);
                }

                break;
            case PropertyDeclarationSyntax property:
                if (property.Initializer is { } initializer)
                {
                    if (semantic.GetDeclaredSymbol(property) is { } symbol)
                    {
                        Note(symbol, initializer.Value);
                    }

                    Deferred(semantic, initializer);
                }

                Writes(semantic, property, property.Initializer);
                break;
            case BaseTypeDeclarationSyntax:
                break;
            default:
                Writes(semantic, member, null);
                break;
        }
    }

    private void Note(ISymbol member, ExpressionSyntax value)
    {
        if (!_built.TryGetValue(member, out var values))
        {
            _built[member] = values = [];
        }

        values.Add(value);
    }

    /// <summary>
    /// What a constructor gives its members as it builds the instance, or the loader's <c>Receive(data)</c> as it gives the
    /// model new data (<c>LoaderDefinition.Receive</c>), outside the lambdas they create: the loaders' data, not state.
    /// </summary>
    private void Built(SemanticModel semantic, BaseMethodDeclarationSyntax constructor)
    {
        foreach (var assignment in constructor.DescendantNodes(static node => !Function(node)).OfType<AssignmentExpressionSyntax>().Where(static assignment => assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)))
        {
            if (Target(semantic, assignment.Left) is { } symbol)
            {
                Note(symbol, assignment.Right);
            }
        }
    }

    /// <summary>The writes inside the lambdas, anonymous methods and local functions a constructor or an initializer creates, which run after it.</summary>
    private void Deferred(SemanticModel semantic, SyntaxNode node)
    {
        foreach (var function in node.DescendantNodes().Where(Function).Where(function => !function.Ancestors().TakeWhile(ancestor => ancestor != node).Any(Function)))
        {
            Writes(semantic, function, null);
        }
    }

    private static bool Function(SyntaxNode node) => node is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax;

    private void Writes(SemanticModel semantic, SyntaxNode node, SyntaxNode? skipped)
    {
        foreach (var write in node.DescendantNodes(child => child != skipped))
        {
            switch (write)
            {
                case AssignmentExpressionSyntax assignment:
                    Assigned(semantic, assignment.Left);
                    break;
                case PrefixUnaryExpressionSyntax step when step.IsKind(SyntaxKind.PreIncrementExpression) || step.IsKind(SyntaxKind.PreDecrementExpression):
                    Assigned(semantic, step.Operand);
                    break;
                case PostfixUnaryExpressionSyntax step when step.IsKind(SyntaxKind.PostIncrementExpression) || step.IsKind(SyntaxKind.PostDecrementExpression):
                    Assigned(semantic, step.Operand);
                    break;
                case ArgumentSyntax { RefKindKeyword.RawKind: (int)SyntaxKind.RefKeyword or (int)SyntaxKind.OutKeyword } argument:
                    Assigned(semantic, argument.Expression);
                    break;
                case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: var verb } access } invocation when Verbs.Contains(verb):
                    Changed(semantic, access.Expression);
                    if (invocation.ArgumentList.Arguments.Any(argument => Created(semantic, argument.Expression)) && Target(semantic, access.Expression) is { } owner)
                    {
                        _creating.Add(owner);
                    }

                    break;
            }
        }
    }

    private void Assigned(SemanticModel semantic, ExpressionSyntax target)
    {
        switch (target)
        {
            case ElementAccessExpressionSyntax element:
                Changed(semantic, element.Expression);
                return;
            case MemberAccessExpressionSyntax { Expression: not ThisExpressionSyntax and not BaseExpressionSyntax } access when semantic.GetSymbolInfo(access.Expression).Symbol is IFieldSymbol { Type.IsValueType: true } or IPropertySymbol { Type.IsValueType: true }:
                Assigned(semantic, access.Expression);
                return;
            case FieldExpressionSyntax field when field.FirstAncestorOrSelf<PropertyDeclarationSyntax>() is { } property && semantic.GetDeclaredSymbol(property) is { } owner:
                _assigned.Add(owner);
                return;
        }

        if (Target(semantic, target) is { } symbol)
        {
            _assigned.Add(symbol);
        }
        else if (Unbound(semantic, target) is { } name)
        {
            _assignedNames.Add(name);
        }
    }

    private void Changed(SemanticModel semantic, ExpressionSyntax collection)
    {
        if (Target(semantic, collection) is { } symbol)
        {
            _changed.Add(symbol);
        }
        else if (Unbound(semantic, collection) is { } name)
        {
            _changedNames.Add(name);
        }
    }

    /// <summary>Whether an expression is an object created there, or a local initialized with one.</summary>
    private static bool Created(SemanticModel semantic, ExpressionSyntax value) => value switch
    {
        ObjectCreationExpressionSyntax or ImplicitObjectCreationExpressionSyntax => true,
        IdentifierNameSyntax when semantic.GetSymbolInfo(value).Symbol is ILocalSymbol local =>
            local.DeclaringSyntaxReferences.Select(static reference => reference.GetSyntax()).OfType<VariableDeclaratorSyntax>().Any(static declarator => declarator.Initializer?.Value is ObjectCreationExpressionSyntax or ImplicitObjectCreationExpressionSyntax),
        _ => false,
    };

    /// <summary>The instance field or property of this object an expression names (<c>Count</c>, <c>this.Count</c>, <c>_count</c>).</summary>
    private static ISymbol? Target(SemanticModel semantic, ExpressionSyntax target) =>
        target is IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax or BaseExpressionSyntax }
        && semantic.GetSymbolInfo(target).Symbol is { IsStatic: false } symbol and (IFieldSymbol or IPropertySymbol)
            ? symbol.OriginalDefinition
            : null;

    /// <summary>The name an expression of this object gives when it binds to nothing: a property another generator writes.</summary>
    private static string? Unbound(SemanticModel semantic, ExpressionSyntax target) =>
        semantic.GetSymbolInfo(target) is { Symbol: null, CandidateSymbols.IsEmpty: true }
            ? target switch
            {
                IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
                MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: var name } => name.Identifier.ValueText,
                _ => null,
            }
            : null;
}
