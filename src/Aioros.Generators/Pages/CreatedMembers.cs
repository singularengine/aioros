using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// Which fields of the graph hold only objects their own type creates: every value any code of the app puts into the field
/// (an initializer, an assignment anywhere, an object initializer) is an object created there (<c>new</c>, a collection
/// expression, an array), and, for a collection, every item any code adds to it is one too. Such an object is as new as
/// the instance that holds it, so a restore may write into it: an object created for a request's models is that
/// request's alone. Anything else (a parameter, a static member, a method's result, an item of another list, a field
/// a two-way binding or a reflection-free serializer could set) proves nothing, and the restore copies it instead.
/// </summary>
internal sealed class CreatedMembers(Compilation app, Func<SyntaxTree, Compilation?> owning)
{
    private static readonly HashSet<string> Adding = new(StringComparer.Ordinal)
    {
        "Add", "Insert", "Push", "Enqueue", "AddFirst", "AddLast", "AddBefore", "AddAfter", "TryAdd", "AddRange", "InsertRange", "UnionWith", "SymmetricExceptWith",
    };

    private static readonly HashSet<string> Ranges = new(StringComparer.Ordinal) { "AddRange", "InsertRange", "UnionWith", "SymmetricExceptWith" };

    private static readonly HashSet<string> Reading = new(StringComparer.Ordinal)
    {
        "Remove", "RemoveAt", "RemoveAll", "RemoveRange", "RemoveWhere", "Clear", "Contains", "ContainsKey", "ContainsValue", "IndexOf", "LastIndexOf", "Move", "Sort",
        "Reverse", "Find", "FindAll", "FindIndex", "FindLast", "FindLastIndex", "Exists", "TrueForAll", "GetEnumerator", "TryGetValue", "Pop", "Dequeue", "Peek",
        "TryPop", "TryDequeue", "TryPeek", "CopyTo", "ToArray", "ConvertAll", "BinarySearch", "TrimExcess", "EnsureCapacity", "GetValueOrDefault", "Equals",
        "GetHashCode", "ToString", "ExceptWith", "IntersectWith", "IsSubsetOf", "IsSupersetOf", "IsProperSubsetOf", "IsProperSupersetOf", "Overlaps", "SetEquals",
        "GetRange", "Slice", "AsReadOnly", "ForEach",
    };

    private static readonly HashSet<string> Passing = new(StringComparer.Ordinal)
    {
        "ToList", "ToArray", "ToHashSet", "ToImmutableArray", "ToImmutableList", "AsEnumerable", "Where", "OrderBy", "OrderByDescending", "ThenBy",
        "ThenByDescending", "Take", "Skip", "TakeWhile", "SkipWhile", "Reverse", "Distinct", "DistinctBy",
    };

    private readonly Dictionary<Compilation, Dictionary<string, List<SimpleNameSyntax>>> _names = [];

    /// <summary>
    /// What the app's code proves of a field's value, the field named by its members (the field, the property it backs,
    /// the property that returns it): 1 when it is always an object created there, 2 when its items are too, 0 otherwise.
    /// </summary>
    public byte Of(INamedTypeSymbol source, ITypeSymbol type, IReadOnlyList<ISymbol> members)
    {
        if (source.IsRecord || type.IsValueType || type.SpecialType == SpecialType.System_String || Cloned(source)
            || members.Any(static member => member is IFieldSymbol { IsImplicitlyDeclared: true, AssociatedSymbol: null } || member is IPropertySymbol property && Settable(property)))
        {
            return 0;
        }

        var all = members.ToList();
        var proof = new Proof(GraphTypes.Item(type) is not null || Map(type), new CreatingCalls(owning, 0));
        foreach (var member in all)
        {
            Initializer(member, all, proof);
            foreach (var (name, semantic) in Occurrences(source, member))
            {
                Used(name, semantic, all, proof);
            }
        }

        return proof.Values == 0 || !proof.Made ? (byte)0 : proof.Items ? (byte)2 : (byte)1;
    }

    private static bool Map(ITypeSymbol type) =>
        type.AllInterfaces.Append(type as INamedTypeSymbol).OfType<INamedTypeSymbol>().Any(static face => face.OriginalDefinition.ToDisplayString() is "System.Collections.Generic.IDictionary<TKey, TValue>");

    private static bool Settable(IPropertySymbol property) =>
        property.SetMethod is { IsInitOnly: false, DeclaredAccessibility: not Accessibility.Private };

    private static bool Cloned(INamedTypeSymbol source) =>
        source.DeclaringSyntaxReferences.Select(static reference => reference.GetSyntax()).Any(static declaration =>
            declaration.DescendantNodes().OfType<IdentifierNameSyntax>().Any(static name => name.Identifier.ValueText == "MemberwiseClone"));

    private void Initializer(ISymbol member, List<ISymbol> members, Proof proof)
    {
        foreach (var declaration in member.DeclaringSyntaxReferences.Select(static reference => reference.GetSyntax()))
        {
            var value = declaration switch
            {
                VariableDeclaratorSyntax variable => variable.Initializer?.Value,
                PropertyDeclarationSyntax property => property.Initializer?.Value,
                _ => null,
            };
            if (value is not null && owning(declaration.SyntaxTree) is { } compilation)
            {
                proof.Put(value, compilation.GetSemanticModel(declaration.SyntaxTree));
            }

            if (declaration is PropertyDeclarationSyntax backed && owning(declaration.SyntaxTree) is { } bound)
            {
                var semantic = bound.GetSemanticModel(declaration.SyntaxTree);
                foreach (var keyword in backed.DescendantNodes().OfType<FieldExpressionSyntax>())
                {
                    Written(keyword, semantic, members, proof);
                }
            }
        }
    }

    private IEnumerable<(SimpleNameSyntax Name, SemanticModel Semantic)> Occurrences(INamedTypeSymbol source, ISymbol member)
    {
        var compilations = new List<Compilation> { app };
        if (source.DeclaringSyntaxReferences.FirstOrDefault() is { } reference && owning(reference.SyntaxTree) is { } own && !ReferenceEquals(own, app))
        {
            compilations.Add(own);
        }

        foreach (var compilation in compilations)
        {
            if (!Names(compilation).TryGetValue(member.Name, out var found))
            {
                continue;
            }

            foreach (var name in found)
            {
                var semantic = compilation.GetSemanticModel(name.SyntaxTree);
                if (semantic.GetSymbolInfo(name).Symbol is { } symbol && Same(symbol, member))
                {
                    yield return (name, semantic);
                }
            }
        }
    }

    private Dictionary<string, List<SimpleNameSyntax>> Names(Compilation compilation)
    {
        if (!_names.TryGetValue(compilation, out var names))
        {
            names = new(StringComparer.Ordinal);
            foreach (var name in compilation.SyntaxTrees.SelectMany(static tree => tree.GetRoot().DescendantNodes().OfType<SimpleNameSyntax>()))
            {
                if (!names.TryGetValue(name.Identifier.ValueText, out var list))
                {
                    names[name.Identifier.ValueText] = list = [];
                }

                list.Add(name);
            }

            _names[compilation] = names;
        }

        return names;
    }

    private static bool Same(ISymbol found, ISymbol member) =>
        SymbolEqualityComparer.Default.Equals(found.OriginalDefinition, member.OriginalDefinition)
        || (found is IPropertySymbol && member is IPropertySymbol && found.Name == member.Name
            && SymbolEqualityComparer.Default.Equals(found.ContainingType?.OriginalDefinition, member.ContainingType?.OriginalDefinition));

    private static void Used(ExpressionSyntax name, SemanticModel semantic, List<ISymbol> members, Proof proof)
    {
        var expression = name.Parent is MemberAccessExpressionSyntax access && access.Name == name ? access : name.Parent is MemberBindingExpressionSyntax binding ? Bound(binding) : name;
        if (expression.Parent is AssignmentExpressionSyntax assignment && assignment.Left == expression)
        {
            Written(expression, semantic, members, proof);
            return;
        }

        if (expression.Parent is ArgumentSyntax { RefKindKeyword.RawKind: not 0 } argument && !argument.RefKindKeyword.IsKind(SyntaxKind.InKeyword))
        {
            proof.Made &= Passed(argument, members, semantic);
            return;
        }

        if (proof.Collection && !Read(expression, semantic, members, proof))
        {
            proof.Items = false;
        }
    }

    private static ExpressionSyntax Bound(MemberBindingExpressionSyntax binding) =>
        binding.Parent is ConditionalAccessExpressionSyntax conditional && conditional.WhenNotNull == binding ? conditional : binding;

    private static void Written(ExpressionSyntax target, SemanticModel semantic, List<ISymbol> members, Proof proof)
    {
        if (target.Parent is not AssignmentExpressionSyntax assignment || assignment.Left != target)
        {
            return;
        }

        if (Setter(target, members) && assignment.Right is IdentifierNameSyntax { Identifier.ValueText: "value" })
        {
            return;
        }

        if (assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) || assignment.IsKind(SyntaxKind.CoalesceAssignmentExpression))
        {
            proof.Put(assignment.Right, semantic);
            return;
        }

        proof.Made = false;
    }

    private static bool Passed(ArgumentSyntax argument, List<ISymbol> members, SemanticModel semantic) =>
        Setter(argument, members) && argument.Parent is ArgumentListSyntax list
        && list.Arguments.Any(static other => other.Expression is IdentifierNameSyntax { Identifier.ValueText: "value" })
        && semantic.GetSymbolInfo(list.Parent!).Symbol is IMethodSymbol { Name: "SetProperty" or "RaiseAndSetIfChanged" or "Set" };

    private static bool Setter(SyntaxNode node, List<ISymbol> members) =>
        node.FirstAncestorOrSelf<AccessorDeclarationSyntax>() is { } accessor
        && (accessor.IsKind(SyntaxKind.SetAccessorDeclaration) || accessor.IsKind(SyntaxKind.InitAccessorDeclaration))
        && Declares(accessor, members);

    private static bool Declares(SyntaxNode node, List<ISymbol> members) =>
        node.FirstAncestorOrSelf<PropertyDeclarationSyntax>() is { } property && members.Exists(member => member is IPropertySymbol && member.Name == property.Identifier.ValueText);

    private static bool Read(ExpressionSyntax expression, SemanticModel semantic, List<ISymbol> members, Proof proof) => expression.Parent switch
    {
        MemberAccessExpressionSyntax access when access.Expression == expression =>
            access.Parent is not InvocationExpressionSyntax call || call.Expression != access || Called(call, access.Name.Identifier.ValueText, semantic, proof),
        ConditionalAccessExpressionSyntax conditional when conditional.Expression == expression =>
            conditional.WhenNotNull is not InvocationExpressionSyntax { Expression: MemberBindingExpressionSyntax member } bound || Called(bound, member.Name.Identifier.ValueText, semantic, proof),
        ElementAccessExpressionSyntax element when element.Expression == expression => Indexed(element, proof),
        ForEachStatementSyntax loop when loop.Expression == expression => true,
        SpreadElementSyntax or IsPatternExpressionSyntax => true,
        BinaryExpressionSyntax binary => binary.IsKind(SyntaxKind.EqualsExpression) || binary.IsKind(SyntaxKind.NotEqualsExpression),
        ArgumentSyntax argument => Copied(argument, semantic),
        ArrowExpressionClauseSyntax or ReturnStatementSyntax => Getter(expression, members),
        LambdaExpressionSyntax lambda => lambda.Parent is ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax call } && Linq(call, semantic),
        _ => false,
    };

    private static bool Linq(InvocationExpressionSyntax call, SemanticModel semantic) =>
        semantic.GetSymbolInfo(call).Symbol is IMethodSymbol { ContainingType: { } extensions } && extensions.ToDisplayString() is "System.Linq.Enumerable" or "System.Linq.Queryable";

    private static bool Indexed(ElementAccessExpressionSyntax element, Proof proof)
    {
        if (element.Parent is AssignmentExpressionSyntax put && put.Left == element)
        {
            proof.Item(put.Right);
        }

        return true;
    }

    private static bool Copied(ArgumentSyntax argument, SemanticModel semantic) =>
        (argument.Parent?.Parent is BaseObjectCreationExpressionSyntax creation && semantic.GetTypeInfo(creation).Type?.ContainingNamespace?.ToDisplayString().StartsWith("System.Collections", StringComparison.Ordinal) == true)
        || argument.Parent?.Parent is InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" } };

    private static bool Getter(SyntaxNode node, List<ISymbol> members) =>
        Declares(node, members) && (node.FirstAncestorOrSelf<AccessorDeclarationSyntax>() is not { } accessor || accessor.IsKind(SyntaxKind.GetAccessorDeclaration));

    private static bool Called(InvocationExpressionSyntax call, string name, SemanticModel semantic, Proof proof)
    {
        if (Adding.Contains(name))
        {
            var arguments = call.ArgumentList.Arguments;
            if (arguments.Count == 0)
            {
                return false;
            }

            var item = arguments[arguments.Count - 1].Expression;
            if (Ranges.Contains(name))
            {
                proof.Items &= Fresh(item, semantic, proof.Calls);
            }
            else
            {
                proof.Item(item);
            }

            return true;
        }

        return Reading.Contains(name) || Linq(call, semantic);
    }

    /// <summary>Whether an expression's value is always an object it creates, or no object.</summary>
    public static bool Created(ExpressionSyntax value, CreatingCalls? calls = null) => value switch
    {
        InvocationExpressionSyntax call => calls?.Created(call) == true,
        IdentifierNameSyntax name => calls?.Local(name) == true,
        BaseObjectCreationExpressionSyntax or ArrayCreationExpressionSyntax or ImplicitArrayCreationExpressionSyntax or CollectionExpressionSyntax or AnonymousObjectCreationExpressionSyntax => true,
        LiteralExpressionSyntax literal => literal.IsKind(SyntaxKind.NullLiteralExpression) || literal.IsKind(SyntaxKind.DefaultLiteralExpression),
        DefaultExpressionSyntax or ThrowExpressionSyntax => true,
        ParenthesizedExpressionSyntax parenthesized => Created(parenthesized.Expression, calls),
        CastExpressionSyntax cast => Created(cast.Expression, calls),
        PostfixUnaryExpressionSyntax suppressed when suppressed.IsKind(SyntaxKind.SuppressNullableWarningExpression) => Created(suppressed.Operand, calls),
        ConditionalExpressionSyntax conditional => Created(conditional.WhenTrue, calls) && Created(conditional.WhenFalse, calls),
        SwitchExpressionSyntax switched => switched.Arms.All(arm => Created(arm.Expression, calls)),
        AssignmentExpressionSyntax assigned when assigned.IsKind(SyntaxKind.SimpleAssignmentExpression) => Created(assigned.Right, calls),
        _ => false,
    };

    /// <summary>Whether every item of a collection an expression builds is an object it creates.</summary>
    public static bool Fresh(ExpressionSyntax value, SemanticModel semantic, CreatingCalls? calls = null) => value switch
    {
        CollectionExpressionSyntax collection => collection.Elements.All(element => element switch
        {
            ExpressionElementSyntax item => Created(item.Expression, calls),
            SpreadElementSyntax spread => Fresh(spread.Expression, semantic, calls),
            _ => false,
        }),
        BaseObjectCreationExpressionSyntax creation => Initialized(creation.Initializer, calls) && (creation.ArgumentList?.Arguments ?? default).All(argument => !Sequence(argument.Expression, semantic) || Fresh(argument.Expression, semantic, calls)),
        ArrayCreationExpressionSyntax array => array.Initializer is null || array.Initializer.Expressions.All(item => Created(item, calls)),
        ImplicitArrayCreationExpressionSyntax implicitArray => implicitArray.Initializer.Expressions.All(item => Created(item, calls)),
        LiteralExpressionSyntax or DefaultExpressionSyntax or ThrowExpressionSyntax => Created(value),
        ParenthesizedExpressionSyntax parenthesized => Fresh(parenthesized.Expression, semantic, calls),
        CastExpressionSyntax cast => Fresh(cast.Expression, semantic, calls),
        PostfixUnaryExpressionSyntax suppressed when suppressed.IsKind(SyntaxKind.SuppressNullableWarningExpression) => Fresh(suppressed.Operand, semantic, calls),
        ConditionalExpressionSyntax conditional => Fresh(conditional.WhenTrue, semantic, calls) && Fresh(conditional.WhenFalse, semantic, calls),
        InvocationExpressionSyntax call => Chained(call, semantic, calls) || calls?.Fresh(call) == true,
        _ => false,
    };

    private static bool Chained(InvocationExpressionSyntax call, SemanticModel semantic, CreatingCalls? calls)
    {
        if (call.Expression is not MemberAccessExpressionSyntax access)
        {
            return false;
        }

        var name = access.Name.Identifier.ValueText;
        if (name is "Empty" && semantic.GetSymbolInfo(call).Symbol is IMethodSymbol { ContainingType: { } empty } && empty.ToDisplayString() is "System.Linq.Enumerable" or "System.Array")
        {
            return true;
        }

        if (name == "Select" && call.ArgumentList.Arguments.Count == 1)
        {
            return call.ArgumentList.Arguments[0].Expression switch
            {
                SimpleLambdaExpressionSyntax { ExpressionBody: { } body } => Created(body, calls),
                ParenthesizedLambdaExpressionSyntax { ExpressionBody: { } body } => Created(body, calls),
                _ => false,
            };
        }

        return Passing.Contains(name) && Fresh(access.Expression, semantic, calls);
    }

    private static bool Sequence(ExpressionSyntax argument, SemanticModel semantic) =>
        semantic.GetTypeInfo(argument).Type is { SpecialType: not SpecialType.System_String } type
        && type.AllInterfaces.Append(type as INamedTypeSymbol).OfType<INamedTypeSymbol>().Any(static face => face.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T || face.SpecialType == SpecialType.System_Collections_IEnumerable);

    private static bool Initialized(InitializerExpressionSyntax? initializer, CreatingCalls? calls) =>
        initializer is null || initializer.Expressions.All(expression => expression switch
        {
            InitializerExpressionSyntax pair when pair.IsKind(SyntaxKind.ComplexElementInitializerExpression) => pair.Expressions.Count > 0 && Created(pair.Expressions[pair.Expressions.Count - 1], calls),
            AssignmentExpressionSyntax { Left: ImplicitElementAccessSyntax } indexed => Created(indexed.Right, calls),
            AssignmentExpressionSyntax => true,
            _ => Created(expression, calls),
        });

    private sealed class Proof(bool collection, CreatingCalls calls)
    {
        public CreatingCalls Calls { get; } = calls;

        public bool Collection { get; } = collection;

        public bool Made { get; set; } = true;

        public bool Items { get; set; } = collection;

        public int Values { get; private set; }

        public void Put(ExpressionSyntax value, SemanticModel semantic)
        {
            Values++;
            Made &= Created(value, Calls) || (Collection && Materialized(value, semantic));
            Items &= Collection && Fresh(value, semantic, Calls);
        }

        public void Item(ExpressionSyntax value) => Items &= Created(value, Calls);

        /// <summary>Whether an expression is a new collection LINQ fills from a sequence (<c>ToList</c>, <c>ToArray</c>, <c>ToHashSet</c>).</summary>
        private static bool Materialized(ExpressionSyntax value, SemanticModel semantic) =>
            value is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ToList" or "ToArray" or "ToHashSet" } } call
            && semantic.GetSymbolInfo(call).Symbol is IMethodSymbol { ContainingType: { } linq } && linq.ToDisplayString() == "System.Linq.Enumerable";
    }
}
