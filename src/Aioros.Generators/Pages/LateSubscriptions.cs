using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// The event handlers a type's own code subscribes after an instance is built (decision "An event handler subscribed
/// after construction is a limit"): a <c>+=</c> on an event in a method, an accessor, a command's or a handler's lambda,
/// or a local function, which the web's view model, built again for every post and restored as data, never runs again.
/// Code that runs while the instance is built subscribes again on every post: a constructor, an initializer, a private
/// method only they call, and a handler the constructor attaches to a list's <c>CollectionChanged</c>, which the restore
/// raises as it adds the list's items through the list's own methods. A constructor with parameters of a type the code
/// creates after it is built does not run on the web, which creates the restored object without it, so its
/// subscriptions are reported where such a creation exists.
/// </summary>
internal sealed class LateSubscriptions
{
    private readonly List<(Location At, string Event, string Member)> _late = [];
    private readonly List<(INamedTypeSymbol Type, Location At, string Event, string Member)> _built = [];
    private readonly HashSet<ISymbol> _created = new(SymbolEqualityComparer.Default);

    private LateSubscriptions()
    {
    }

    /// <summary>The subscriptions <paramref name="type"/>'s code makes after it is built, as warnings to report.</summary>
    public IEnumerable<(Location At, string Event, string Member)> Late => _late;

    /// <summary>The subscriptions in <paramref name="type"/>'s constructors with parameters, which only count where code creates the type after it is built.</summary>
    public IEnumerable<(INamedTypeSymbol Type, Location At, string Event, string Member)> Built => _built;

    /// <summary>The types the code creates after the instance is built.</summary>
    public IReadOnlyCollection<ISymbol> Created => _created;

    /// <summary>The subscriptions of a type's code, <paramref name="replayed"/> naming the members whose change hooks the restore runs again.</summary>
    public static LateSubscriptions Of(INamedTypeSymbol type, Func<SyntaxTree, Compilation?> compilation, ISet<string> replayed)
    {
        var found = new LateSubscriptions();
        var declarations = type.DeclaringSyntaxReferences.Select(static reference => reference.GetSyntax()).OfType<TypeDeclarationSyntax>().ToList();
        var semantics = declarations.Select(declaration => compilation(declaration.SyntaxTree)?.GetSemanticModel(declaration.SyntaxTree)).ToList();
        var building = Building(type, declarations, semantics, replayed);
        for (var index = 0; index < declarations.Count; index++)
        {
            if (semantics[index] is { } semantic)
            {
                found.Read(type, declarations[index], semantic, building);
            }
        }

        return found;
    }

    /// <summary>The code that runs while an instance is built: constructors, initializers, list handlers they attach, and the private methods only those call.</summary>
    private static HashSet<SyntaxNode> Building(INamedTypeSymbol type, List<TypeDeclarationSyntax> declarations, List<SemanticModel?> semantics, ISet<string> replayed)
    {
        var methods = new Dictionary<IMethodSymbol, MethodDeclarationSyntax>(SymbolEqualityComparer.Default);
        var roots = new HashSet<SyntaxNode>();
        for (var index = 0; index < declarations.Count; index++)
        {
            if (semantics[index] is { } semantic)
            {
                roots.UnionWith(declarations[index].Members.SelectMany(member => Roots(member, semantic, methods, replayed)));
            }
        }

        foreach (var root in roots.ToList())
        {
            roots.UnionWith(ListHandlers(root, semantics, declarations));
        }

        var references = References(type, declarations, semantics);
        var building = new HashSet<IMethodSymbol>(methods.Keys.Where(Private), SymbolEqualityComparer.Default);
        for (var changed = true; changed;)
        {
            var runs = new HashSet<SyntaxNode>(roots.Concat(building.Select(method => (SyntaxNode)methods[method])));
            changed = building.RemoveWhere(method => references.FindAll(reference => SymbolEqualityComparer.Default.Equals(reference.Method, method)) is var calls && (calls.Count == 0 || !calls.TrueForAll(call => InBuilding(call.At, runs)))) > 0;
        }

        roots.UnionWith(building.Select(method => methods[method]));
        return roots;
    }

    /// <summary>What a member of the type adds to the code that builds an instance, its methods noted.</summary>
    private static IEnumerable<SyntaxNode> Roots(MemberDeclarationSyntax member, SemanticModel semantic, Dictionary<IMethodSymbol, MethodDeclarationSyntax> methods, ISet<string> replayed)
    {
        if (member.Modifiers.Any(SyntaxKind.StaticKeyword))
        {
            return [];
        }

        if (Replayed(member, replayed))
        {
            return [member];
        }

        switch (member)
        {
            case ConstructorDeclarationSyntax:
            case MethodDeclarationSyntax { Identifier.ValueText: "Receive", ParameterList.Parameters.Count: 1 } when member.Modifiers.Any(SyntaxKind.PublicKeyword):
                return [member];
            case FieldDeclarationSyntax field:
                return field.Declaration.Variables.Select(static variable => variable.Initializer).OfType<SyntaxNode>();
            case PropertyDeclarationSyntax { Initializer: { } initializer }:
                return [initializer];
            case MethodDeclarationSyntax method when semantic.GetDeclaredSymbol(method) is { } symbol:
                methods[symbol] = method;
                return [];
            default:
                return [];
        }
    }

    /// <summary>A replayed member's own setter, or its toolkit change hook (<c>OnDayChanged</c>, <c>OnDayChanging</c>), which the restore runs again.</summary>
    private static bool Replayed(MemberDeclarationSyntax member, ISet<string> replayed) => member switch
    {
        PropertyDeclarationSyntax property => replayed.Contains(property.Identifier.ValueText),
        MethodDeclarationSyntax { Identifier.ValueText: var name } when name.StartsWith("On", StringComparison.Ordinal) =>
            (name.EndsWith("Changed", StringComparison.Ordinal) && replayed.Contains(name.Substring(2, name.Length - 9)))
            || (name.EndsWith("Changing", StringComparison.Ordinal) && replayed.Contains(name.Substring(2, name.Length - 10))),
        _ => false,
    };

    /// <summary>A method that only the type's own code can call: private, with no attribute a generator reads, and no partial hook a generator calls.</summary>
    private static bool Private(IMethodSymbol method) =>
        method.DeclaredAccessibility == Accessibility.Private && method.GetAttributes().Length == 0 && !method.IsPartialDefinition && method.PartialDefinitionPart is null;

    /// <summary>Where the type's code names each of its own methods.</summary>
    private static List<(IMethodSymbol Method, SyntaxNode At)> References(INamedTypeSymbol type, List<TypeDeclarationSyntax> declarations, List<SemanticModel?> semantics)
    {
        var references = new List<(IMethodSymbol Method, SyntaxNode At)>();
        for (var index = 0; index < declarations.Count; index++)
        {
            var semantic = semantics[index];
            references.AddRange(declarations[index].DescendantNodes().OfType<SimpleNameSyntax>()
                .Select(name => (Method: semantic?.GetSymbolInfo(name).Symbol as IMethodSymbol, At: (SyntaxNode)name))
                .Where(found => found.Method is { MethodKind: MethodKind.Ordinary } method && SymbolEqualityComparer.Default.Equals(method.ContainingType, type))
                .Select(static found => (found.Method!.OriginalDefinition, found.At)));
        }

        return references;
    }

    /// <summary>The handlers a construction root attaches to a list's <c>CollectionChanged</c>: its lambdas, run again as the restore adds the list's items.</summary>
    private static IEnumerable<SyntaxNode> ListHandlers(SyntaxNode root, List<SemanticModel?> semantics, List<TypeDeclarationSyntax> declarations)
    {
        var semantic = semantics[declarations.FindIndex(declaration => declaration.SyntaxTree == root.SyntaxTree)];
        return root.DescendantNodes(static node => !Function(node)).OfType<AssignmentExpressionSyntax>()
            .Where(assignment => assignment.IsKind(SyntaxKind.AddAssignmentExpression) && semantic?.GetSymbolInfo(assignment.Left).Symbol is IEventSymbol { Name: "CollectionChanged" })
            .Select(static assignment => assignment.Right).OfType<AnonymousFunctionExpressionSyntax>();
    }

    private static bool Function(SyntaxNode node) => node is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax;

    private void Read(INamedTypeSymbol type, TypeDeclarationSyntax declaration, SemanticModel semantic, HashSet<SyntaxNode> building)
    {
        foreach (var node in declaration.DescendantNodes(node => node == declaration || node is not BaseTypeDeclarationSyntax))
        {
            switch (node)
            {
                case AssignmentExpressionSyntax assignment when assignment.IsKind(SyntaxKind.AddAssignmentExpression) && semantic.GetSymbolInfo(assignment.Left).Symbol is IEventSymbol subscribed && !Viewed(subscribed):
                    Subscribed(type, assignment, subscribed, building);
                    break;
                case BaseObjectCreationExpressionSyntax creation when !InBuilding(creation, building) && semantic.GetTypeInfo(creation).Type is INamedTypeSymbol created:
                    _created.Add(created.OriginalDefinition);
                    break;
            }
        }
    }

    /// <summary>An event of Avalonia's, a view's, which the model subscribes to as the view is handed to it, again on every post.</summary>
    private static bool Viewed(IEventSymbol subscribed) =>
        subscribed.ContainingType.ContainingNamespace?.ToDisplayString() is { } space && (space == "Avalonia" || space.StartsWith("Avalonia.", StringComparison.Ordinal));

    private void Subscribed(INamedTypeSymbol type, AssignmentExpressionSyntax assignment, IEventSymbol subscribed, HashSet<SyntaxNode> building)
    {
        var name = subscribed.ContainingType.Name + "." + subscribed.Name;
        var member = type.Name + "." + Container(assignment);
        if (!InBuilding(assignment, building))
        {
            _late.Add((Located(assignment), name, member));
        }
        else if (Enclosing(assignment) is ConstructorDeclarationSyntax { ParameterList.Parameters.Count: > 0 })
        {
            _built.Add((type, Located(assignment), name, member));
        }
    }

    /// <summary>Whether a node runs while the instance is built: inside a construction root, outside any function it creates that is not one of them.</summary>
    private static bool InBuilding(SyntaxNode node, HashSet<SyntaxNode> building)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (building.Contains(current))
            {
                return true;
            }

            if (Function(current) || current is MemberDeclarationSyntax)
            {
                return false;
            }
        }

        return false;
    }

    private static SyntaxNode? Enclosing(SyntaxNode node) =>
        node.Ancestors().FirstOrDefault(static ancestor => Function(ancestor) || ancestor is MemberDeclarationSyntax);

    /// <summary>The member a subscription is in, as its declaration names it.</summary>
    private static string Container(SyntaxNode node) => node.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault() switch
    {
        MethodDeclarationSyntax method => method.Identifier.ValueText,
        ConstructorDeclarationSyntax constructor => constructor.Identifier.ValueText,
        PropertyDeclarationSyntax property => property.Identifier.ValueText,
        FieldDeclarationSyntax field => field.Declaration.Variables.First().Identifier.ValueText,
        _ => "?",
    };

    private static Location Located(SyntaxNode node) =>
        Location.Create(node.SyntaxTree.FilePath, node.Span, node.SyntaxTree.GetLineSpan(node.Span).Span);
}
