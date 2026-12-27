using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// What a type's code does when one of its members changes: the members its change hooks write, following the calls
/// they make to the type's own methods. A hook is a toolkit's partial <c>On{Member}Changed</c> or
/// <c>On{Member}Changing</c>, or a handler the type subscribes to the <c>PropertyChanged</c> of an object of another
/// type, which hooks every member holding that type or a list of it. A member whose hooks build another one that the
/// web cannot carry is restored through its setter, so the hooks build it again (<see cref="SnapshotCode"/>); so is a
/// member the type's own code observes through ReactiveUI (<c>this.WhenAnyValue(x => x.Member)</c>, <c>WhenAny</c>,
/// <c>ObservableForProperty</c>), whose pipeline builds what never travels: an <c>ObservableAsPropertyHelper</c>, a
/// command's can-execute, a subscription.
/// </summary>
internal sealed class ChangeHooks
{
    private static readonly HashSet<string> Verbs = new(StringComparer.Ordinal)
    {
        "Add", "AddRange", "Insert", "InsertRange", "Remove", "RemoveAt", "RemoveAll", "RemoveRange", "Clear", "Move", "Sort", "Reverse",
    };

    private static readonly HashSet<string> Observers = new(StringComparer.Ordinal) { "WhenAnyValue", "WhenAny", "ObservableForProperty" };

    private readonly Dictionary<string, HashSet<string>> _byMember = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _byType = new(StringComparer.Ordinal);
    private readonly Dictionary<IMethodSymbol, List<(SyntaxNode Body, SemanticModel Semantic)>> _methods = new(SymbolEqualityComparer.Default);
    private readonly HashSet<string> _received = new(StringComparer.Ordinal);
    private readonly HashSet<string> _observed = new(StringComparer.Ordinal);
    private readonly INamedTypeSymbol _type;

    private ChangeHooks(INamedTypeSymbol type) => _type = type;

    /// <summary>Reads the hooks of <paramref name="type"/>'s own declarations, each bound in the compilation that holds its tree.</summary>
    public static ChangeHooks Of(INamedTypeSymbol type, Func<SyntaxTree, Compilation?> compilation)
    {
        var hooks = new ChangeHooks(type);
        var bodies = new List<(SyntaxNode Node, SemanticModel Semantic)>();
        foreach (var declaration in type.DeclaringSyntaxReferences.Select(static reference => reference.GetSyntax()).OfType<TypeDeclarationSyntax>())
        {
            if (compilation(declaration.SyntaxTree) is not { } owner)
            {
                continue;
            }

            var semantic = owner.GetSemanticModel(declaration.SyntaxTree);
            foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>().Where(static method => method.Body is not null || method.ExpressionBody is not null))
            {
                if (semantic.GetDeclaredSymbol(method) is { } symbol)
                {
                    hooks.Method(symbol.PartialDefinitionPart ?? symbol).Add((method, semantic));
                }
            }

            bodies.Add((declaration, semantic));
        }

        foreach (var method in hooks._methods.Keys.ToList())
        {
            if (Hooked(method.Name) is { } member)
            {
                Add(hooks._byMember, member, hooks.Writes(method));
            }
            else if (method is { Name: "Receive", Parameters.Length: 1, DeclaredAccessibility: Accessibility.Public })
            {
                hooks._received.UnionWith(hooks.Writes(method));
            }
        }

        foreach (var (node, semantic) in bodies)
        {
            hooks.Read(node, semantic);
        }

        return hooks;
    }

    /// <summary>The names of the members the hooks of <paramref name="member"/> of type <paramref name="type"/> write, empty for one without hooks.</summary>
    public IReadOnlyCollection<string> Builds(string member, ITypeSymbol type)
    {
        var built = new HashSet<string>(StringComparer.Ordinal);
        if (_byMember.TryGetValue(member, out var own))
        {
            built.UnionWith(own);
        }

        if ((GraphTypes.Item(type) ?? type) is INamedTypeSymbol held && _byType.TryGetValue(held.OriginalDefinition.ToDisplayString(), out var observed))
        {
            built.UnionWith(observed);
        }

        return built;
    }

    /// <summary>Whether the loader's <c>Receive(data)</c> writes the member, through the methods it calls: data every post gives again.</summary>
    public bool Received(string member) => _received.Contains(member);

    /// <summary>Whether the type's own code observes the member through ReactiveUI, a pipeline that builds what never travels.</summary>
    public bool Observed(string member) => _observed.Contains(member);

    private List<(SyntaxNode Body, SemanticModel Semantic)> Method(IMethodSymbol symbol)
    {
        if (!_methods.TryGetValue(symbol, out var bodies))
        {
            _methods[symbol] = bodies = [];
        }

        return bodies;
    }

    private void Read(SyntaxNode declaration, SemanticModel semantic)
    {
        foreach (var invocation in declaration.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (invocation.Expression is MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name.Identifier.ValueText: var name } && Observers.Contains(name)
                && (semantic.GetSymbolInfo(invocation).Symbol ?? semantic.GetSymbolInfo(invocation).CandidateSymbols.FirstOrDefault()) is IMethodSymbol { ContainingNamespace: { } space }
                && space.ToDisplayString().StartsWith("ReactiveUI", StringComparison.Ordinal))
            {
                _observed.UnionWith(invocation.ArgumentList.Arguments.Select(static argument => argument.Expression).OfType<SimpleLambdaExpressionSyntax>().Select(Observed).OfType<string>());
            }
        }

        foreach (var subscription in declaration.DescendantNodes().OfType<AssignmentExpressionSyntax>().Where(static assignment => assignment.IsKind(SyntaxKind.AddAssignmentExpression)))
        {
            if (subscription.Left is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "PropertyChanged" } access
                && semantic.GetTypeInfo(access.Expression).Type is INamedTypeSymbol observed && !SymbolEqualityComparer.Default.Equals(observed, _type))
            {
                Add(_byType, observed.OriginalDefinition.ToDisplayString(), Handler(subscription.Right, semantic));
            }
        }
    }

    /// <summary>The member a property selector <c>x => x.Member</c> (or <c>x => x.Member.Inner</c>) starts at, or nothing for another lambda.</summary>
    private static string? Observed(SimpleLambdaExpressionSyntax selector)
    {
        var body = selector.ExpressionBody;
        while (body is MemberAccessExpressionSyntax { Expression: MemberAccessExpressionSyntax inner })
        {
            body = inner;
        }

        return body is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax root, Name: var member } && root.Identifier.ValueText == selector.Parameter.Identifier.ValueText
            ? member.Identifier.ValueText
            : null;
    }

    private static string? Hooked(string method)
    {
        foreach (var suffix in (string[])["Changed", "Changing"])
        {
            if (method.Length > 2 + suffix.Length && method.StartsWith("On", StringComparison.Ordinal) && method.EndsWith(suffix, StringComparison.Ordinal))
            {
                return method.Substring(2, method.Length - 2 - suffix.Length);
            }
        }

        return null;
    }

    private HashSet<string> Handler(ExpressionSyntax handler, SemanticModel semantic)
    {
        var written = new HashSet<string>(StringComparer.Ordinal);
        if (handler is AnonymousFunctionExpressionSyntax lambda)
        {
            Body(lambda, semantic, written, new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default));
        }
        else if (semantic.GetSymbolInfo(handler).Symbol is IMethodSymbol method)
        {
            written.UnionWith(Writes(method));
        }

        return written;
    }

    private HashSet<string> Writes(IMethodSymbol method)
    {
        var written = new HashSet<string>(StringComparer.Ordinal);
        Follow(method, written, new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default));
        return written;
    }

    private void Follow(IMethodSymbol method, HashSet<string> written, HashSet<IMethodSymbol> seen)
    {
        var definition = method.PartialDefinitionPart ?? method.OriginalDefinition;
        if (!seen.Add(definition) || !_methods.TryGetValue(definition, out var bodies))
        {
            return;
        }

        foreach (var (body, semantic) in bodies)
        {
            Body(body, semantic, written, seen);
        }
    }

    private void Body(SyntaxNode body, SemanticModel semantic, HashSet<string> written, HashSet<IMethodSymbol> seen)
    {
        foreach (var node in body.DescendantNodes())
        {
            switch (node)
            {
                case AssignmentExpressionSyntax assignment when !assignment.IsKind(SyntaxKind.AddAssignmentExpression) || assignment.Left is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "PropertyChanged" }:
                    Note(assignment.Left, written);
                    break;
                case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: var verb } access } when Verbs.Contains(verb):
                    Note(access.Expression, written);
                    break;
                case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } invocation when semantic.GetSymbolInfo(invocation).Symbol is IMethodSymbol { IsStatic: false, IsExtensionMethod: false, ReturnsVoid: true } called && !SymbolEqualityComparer.Default.Equals(called.ContainingType?.OriginalDefinition, _type.OriginalDefinition):
                    Note(access.Expression, written);
                    break;
                case InvocationExpressionSyntax invocation when semantic.GetSymbolInfo(invocation).Symbol is IMethodSymbol called && SymbolEqualityComparer.Default.Equals(called.ContainingType?.OriginalDefinition, _type.OriginalDefinition):
                    Follow(called, written, seen);
                    break;
            }
        }
    }

    private static void Note(ExpressionSyntax target, HashSet<string> written)
    {
        switch (target)
        {
            case IdentifierNameSyntax identifier:
                written.Add(identifier.Identifier.ValueText);
                break;
            case MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: var name }:
                written.Add(name.Identifier.ValueText);
                break;
            case ElementAccessExpressionSyntax element:
                Note(element.Expression, written);
                break;
        }
    }

    private static void Add(Dictionary<string, HashSet<string>> map, string key, IEnumerable<string> names)
    {
        if (!map.TryGetValue(key, out var set))
        {
            map[key] = set = new HashSet<string>(StringComparer.Ordinal);
        }

        set.UnionWith(names);
    }
}
