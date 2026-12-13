using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Access;

/// <summary>
/// An access rule read from an attribute: <c>[AllowAnonymous]</c> (any attribute implementing <c>IAllowAnonymous</c>),
/// or <c>[Authorize]</c> (<c>AuthorizeAttribute</c>, a class deriving from it, or any attribute implementing
/// <c>IAuthorizeData</c>) with the policy, roles and authentication schemes it sets, or the reason they cannot be read.
/// </summary>
internal sealed class AccessRule(bool anonymous, AttributeData data, ISymbol owner, int depth, string? policy, string? roles, string? problem, string? schemes = null)
{
    public bool Anonymous { get; } = anonymous;

    public AttributeData Data { get; } = data;

    public ISymbol Owner { get; } = owner;

    public int Depth { get; } = depth;

    public string? Policy { get; } = policy;

    public string? Roles { get; } = roles;

    public string? Problem { get; } = problem;

    public string? Schemes { get; } = schemes;

    public Location? Location =>
        Data.ApplicationSyntaxReference is { } syntax ? Location.Create(syntax.SyntaxTree, syntax.Span) : Owner.Locations.FirstOrDefault(place => place.IsInSource);
}

/// <summary>
/// Reads access rules the way ASP.NET Core does: its endpoint metadata takes every attribute of the action, the page model
/// or the controller, inherited ones included, and authorization reads those implementing <c>IAuthorizeData</c> and
/// <c>IAllowAnonymous</c> (<c>AuthorizationApplicationModelProvider</c>, <c>AuthorizationPageApplicationModelProvider</c>).
/// A base class's or an overridden method's attribute counts when its <c>AttributeUsage</c> is <c>Inherited</c>. The policy
/// and roles of an attribute deriving from <c>AuthorizeAttribute</c> are read from its constructors when they assign
/// constants or the arguments they are given; anything else is a rule with a problem, never no rule.
/// </summary>
internal static class AccessAttributes
{
    private const string Namespace = "Microsoft.AspNetCore.Authorization.";
    private const string Authorize = Namespace + "AuthorizeAttribute";
    private const string AllowAnonymous = Namespace + "AllowAnonymousAttribute";
    private const string AuthorizeData = Namespace + "IAuthorizeData";
    private const string AnonymousData = Namespace + "IAllowAnonymous";

    private static readonly string[] Named = ["Policy", "Roles", "AuthenticationSchemes"];

    /// <summary>The rules on a type and its base types, or on a method and the methods it overrides, nearest first.</summary>
    public static IEnumerable<AccessRule> Of(ISymbol? symbol, Compilation? compilation)
    {
        var depth = 0;
        for (var current = symbol; current is not null; current = Inherited(current), depth++)
        {
            foreach (var data in current.GetAttributes())
            {
                if ((depth == 0 || IsInherited(data.AttributeClass)) && Read(data, current, depth, compilation) is { } rule)
                {
                    yield return rule;
                }
            }
        }
    }

    /// <summary>Reports <c>AIOROS058</c> once at each rule of these symbols whose policy and roles cannot be read.</summary>
    public static void Report(GeneratorOutput output, Compilation? compilation, IEnumerable<ISymbol?> symbols) =>
        Report(output, symbols.SelectMany(symbol => Of(symbol, compilation)));

    /// <summary>Reports <c>AIOROS058</c> once at each of these rules whose policy and roles cannot be read.</summary>
    public static void Report(GeneratorOutput output, IEnumerable<AccessRule> rules)
    {
        var reported = new HashSet<AttributeData>();
        foreach (var rule in rules.Where(rule => rule.Problem is not null && reported.Add(rule.Data)))
        {
            var name = rule.Data.AttributeClass!.Name;
            output.ReportDiagnostic(Diagnostic.Create(Pages.Diagnostics.UnreadableAccessRule, rule.Location, name.EndsWith("Attribute", System.StringComparison.Ordinal) ? name.Substring(0, name.Length - 9) : name, rule.Owner.ToDisplayString(), rule.Problem));
        }
    }

    /// <summary>
    /// The access attributes on the members of a type and of its base classes that nothing reads: every member but the
    /// methods given and the methods they override, since a rule is read on a loader's class and its load method, a page
    /// model's class, and a server function's class, interface and implementing methods.
    /// </summary>
    public static IEnumerable<AccessRule> Stray(INamedTypeSymbol? type, IEnumerable<IMethodSymbol> read, Compilation? compilation)
    {
        var honored = new HashSet<ISymbol>(read.SelectMany(method => Overridden(method)), SymbolEqualityComparer.Default);
        for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.TypeKind == TypeKind.Class ? current.BaseType : null)
        {
            foreach (var member in current.GetMembers().Where(member => !member.IsImplicitlyDeclared && member is not INamedTypeSymbol))
            {
                var symbols = honored.Contains(member) ? Nested(member, compilation) : Nested(member, compilation).Prepend(member);
                foreach (var rule in symbols.SelectMany(symbol => symbol.GetAttributes().Select(data => Read(data, symbol, 0, compilation))).OfType<AccessRule>())
                {
                    yield return rule;
                }
            }
        }
    }

    /// <summary>
    /// The local functions and lambdas declared in a member's body, whose attributes nothing reads either: only a route
    /// handler of ASP.NET Core's minimal APIs reads <c>[Authorize]</c> on a lambda.
    /// </summary>
    private static IEnumerable<ISymbol> Nested(ISymbol member, Compilation? compilation)
    {
        if (compilation is null)
        {
            yield break;
        }

        foreach (var reference in member.DeclaringSyntaxReferences)
        {
            var model = compilation.GetSemanticModel(reference.SyntaxTree);
            foreach (var node in reference.GetSyntax().DescendantNodes())
            {
                var symbol = node switch
                {
                    LocalFunctionStatementSyntax { AttributeLists.Count: > 0 } local => model.GetDeclaredSymbol(local),
                    LambdaExpressionSyntax { AttributeLists.Count: > 0 } lambda => model.GetSymbolInfo(lambda).Symbol,
                    _ => null,
                };
                if (symbol is not null)
                {
                    yield return symbol;
                }
            }
        }
    }

    /// <summary>Reports <c>AIOROS059</c> once at each access attribute that nothing reads.</summary>
    public static void ReportStray(GeneratorOutput output, IEnumerable<AccessRule> rules)
    {
        var reported = new HashSet<AttributeData>();
        foreach (var rule in rules.Where(rule => reported.Add(rule.Data)))
        {
            var name = rule.Data.AttributeClass!.Name;
            var owner = rule.Owner switch
            {
                IMethodSymbol { MethodKind: MethodKind.AnonymousFunction } lambda => "a lambda in " + Display(lambda.ContainingSymbol),
                IMethodSymbol { MethodKind: MethodKind.LocalFunction } local => Display(local.ContainingSymbol) + "." + local.Name,
                _ => Display(rule.Owner),
            };
            output.ReportDiagnostic(Diagnostic.Create(Pages.Diagnostics.StrayAccessRule, rule.Location, name.EndsWith("Attribute", System.StringComparison.Ordinal) ? name.Substring(0, name.Length - 9) : name, owner));
        }
    }

    private static string Display(ISymbol symbol) =>
        symbol.ContainingType is { } containing ? containing.ToDisplayString() + "." + symbol.Name : symbol.ToDisplayString();

    private static IEnumerable<IMethodSymbol> Overridden(IMethodSymbol method)
    {
        for (var current = method; current is not null; current = current.OverriddenMethod)
        {
            yield return current;
        }
    }

    /// <summary>Whether the symbol, its base types or the methods it overrides carry any access rule.</summary>
    public static bool Any(ISymbol? symbol, Compilation? compilation) => Of(symbol, compilation).Any();

    private static ISymbol? Inherited(ISymbol symbol) => symbol switch
    {
        INamedTypeSymbol { TypeKind: TypeKind.Class } type => type.BaseType is { SpecialType: not SpecialType.System_Object } baseType ? baseType : null,
        IMethodSymbol method => method.OverriddenMethod,
        _ => null,
    };

    private static bool IsInherited(INamedTypeSymbol? attribute)
    {
        for (var type = attribute; type is not null; type = type.BaseType)
        {
            if (type.GetAttributes().FirstOrDefault(data => data.AttributeClass?.ToDisplayString() == "System.AttributeUsageAttribute") is { } usage)
            {
                return usage.NamedArguments.FirstOrDefault(argument => argument.Key == "Inherited").Value.Value as bool? ?? true;
            }
        }

        return true;
    }

    private static AccessRule? Read(AttributeData data, ISymbol owner, int depth, Compilation? compilation)
    {
        if (data.AttributeClass is not { } attribute)
        {
            return null;
        }

        if (Is(attribute, AllowAnonymous, AnonymousData))
        {
            return new AccessRule(true, data, owner, depth, null, null, null);
        }

        if (!Is(attribute, Authorize, AuthorizeData))
        {
            return null;
        }

        var state = new Rule();
        if (attribute.ToDisplayString() == Authorize)
        {
            state.Policy = data.ConstructorArguments.FirstOrDefault().Value as string;
        }
        else if (!Chain(attribute).Any(type => type.ToDisplayString() == Authorize))
        {
            state.Problem = $"'{attribute.ToDisplayString()}' implements IAuthorizeData itself, so its policy and roles come from code the build does not run";
        }
        else if (Chain(attribute).TakeWhile(type => type.ToDisplayString() != Authorize).FirstOrDefault(type => type.GetMembers().Any(member => member.Name is "Policy" or "Roles" or "AuthenticationSchemes")) is { } hiding)
        {
            state.Problem = $"'{hiding.ToDisplayString()}' declares its own Policy, Roles or AuthenticationSchemes";
        }
        else if (data.AttributeConstructor is { } constructor)
        {
            Construct(constructor, [.. data.ConstructorArguments.Select(argument => argument.Kind == TypedConstantKind.Array ? null : argument.Value)], compilation, state);
            if (Named.All(name => data.NamedArguments.Any(argument => argument.Key == name)))
            {
                state.Problem = null;
            }
        }

        Apply(data, state);
        return new AccessRule(false, data, owner, depth, state.Policy, state.Roles, state.Problem, state.Schemes);
    }

    private static void Apply(AttributeData data, Rule state)
    {
        foreach (var argument in data.NamedArguments)
        {
            if (argument.Key == "Policy")
            {
                state.Policy = argument.Value.Value as string;
            }
            else if (argument.Key == "Roles")
            {
                state.Roles = argument.Value.Value as string;
            }
            else if (argument.Key == "AuthenticationSchemes")
            {
                state.Schemes = argument.Value.Value as string;
            }
        }
    }

    private static bool Is(INamedTypeSymbol attribute, string name, string data) =>
        Chain(attribute).Any(type => type.ToDisplayString() == name) || attribute.AllInterfaces.Any(contract => contract.ToDisplayString() == data);

    private static IEnumerable<INamedTypeSymbol> Chain(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            yield return current;
        }
    }

    /// <summary>Runs an attribute's constructor as far as it assigns constants, or its own arguments, to Policy and Roles.</summary>
    private static void Construct(IMethodSymbol constructor, object?[] arguments, Compilation? compilation, Rule state)
    {
        if (constructor.ContainingType.ToDisplayString() == Authorize)
        {
            state.Policy = arguments.Length == 1 ? arguments[0] as string : null;
            return;
        }

        if (compilation is null || constructor.ContainingType.DeclaringSyntaxReferences.IsEmpty)
        {
            state.Problem = $"'{constructor.ContainingType.ToDisplayString()}' is compiled into another assembly, so the build cannot see what its constructor sets (name Policy, Roles and AuthenticationSchemes where it is applied, null for those it does not use, and they are read)";
            return;
        }

        var syntax = constructor.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax();
        var model = syntax is null ? null : compilation.GetSemanticModel(syntax.SyntaxTree);
        var (target, given) = syntax switch
        {
            ConstructorDeclarationSyntax { Initializer: { } initializer } => (model!.GetSymbolInfo(initializer).Symbol as IMethodSymbol, initializer.ArgumentList.Arguments),
            TypeDeclarationSyntax type when type.BaseList?.Types.OfType<PrimaryConstructorBaseTypeSyntax>().FirstOrDefault() is { } primary => (model!.GetSymbolInfo(primary).Symbol as IMethodSymbol, primary.ArgumentList.Arguments),
            _ => (Parameterless(constructor.ContainingType.BaseType), default(SeparatedSyntaxList<ArgumentSyntax>)),
        };
        if (target is null || given.Any(argument => argument.NameColon is not null) || given.Count > target.Parameters.Length)
        {
            state.Problem = $"the build cannot follow the constructor of '{constructor.ContainingType.ToDisplayString()}'";
            return;
        }

        if (Passed(target, given, model, constructor, arguments) is not { } passed)
        {
            state.Problem = $"the constructor of '{constructor.ContainingType.ToDisplayString()}' passes on a value the build cannot read";
            return;
        }

        Construct(target, passed, compilation, state);
        if (state.Problem is null && syntax is ConstructorDeclarationSyntax body)
        {
            Assign(body, model!, constructor, arguments, state);
        }
    }

    private static object?[]? Passed(IMethodSymbol target, SeparatedSyntaxList<ArgumentSyntax> given, SemanticModel? model, IMethodSymbol constructor, object?[] arguments)
    {
        var passed = new object?[target.Parameters.Length];
        for (var index = 0; index < passed.Length; index++)
        {
            if (index >= given.Count)
            {
                if (!target.Parameters[index].HasExplicitDefaultValue)
                {
                    return null;
                }

                passed[index] = target.Parameters[index].ExplicitDefaultValue;
            }
            else if (!Value(given[index].Expression, model!, constructor, arguments, out passed[index]))
            {
                return null;
            }
        }

        return passed;
    }

    private static void Assign(ConstructorDeclarationSyntax body, SemanticModel model, IMethodSymbol constructor, object?[] arguments, Rule state)
    {
        IReadOnlyList<ExpressionSyntax?> expressions = body.ExpressionBody is { } arrow
            ? [arrow.Expression]
            : body.Body?.Statements.Select(statement => (statement as ExpressionStatementSyntax)?.Expression).ToList() ?? [];
        foreach (var expression in expressions)
        {
            if (expression is not AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } assignment
                || model.GetSymbolInfo(assignment.Left).Symbol is not IPropertySymbol { Name: "Policy" or "Roles" or "AuthenticationSchemes" } property
                || property.ContainingType.ToDisplayString() != Authorize
                || !Value(assignment.Right, model, constructor, arguments, out var value))
            {
                state.Problem = $"the constructor of '{constructor.ContainingType.ToDisplayString()}' does more than assign constants to Policy, Roles and AuthenticationSchemes";
                return;
            }

            if (property.Name == "Policy")
            {
                state.Policy = value as string;
            }
            else if (property.Name == "Roles")
            {
                state.Roles = value as string;
            }
            else
            {
                state.Schemes = value as string;
            }
        }
    }

    private static bool Value(ExpressionSyntax expression, SemanticModel model, IMethodSymbol constructor, object?[] arguments, out object? value)
    {
        if (model.GetConstantValue(expression) is { HasValue: true } constant)
        {
            value = constant.Value;
            return true;
        }

        if (model.GetSymbolInfo(expression).Symbol is IParameterSymbol parameter && SymbolEqualityComparer.Default.Equals(parameter.ContainingSymbol, constructor) && parameter.Ordinal < arguments.Length)
        {
            value = arguments[parameter.Ordinal];
            return true;
        }

        value = null;
        return false;
    }

    private static IMethodSymbol? Parameterless(INamedTypeSymbol? type) =>
        type?.InstanceConstructors.FirstOrDefault(constructor => constructor.Parameters.All(parameter => parameter.HasExplicitDefaultValue));

    private sealed class Rule
    {
        public string? Policy { get; set; }

        public string? Roles { get; set; }

        public string? Schemes { get; set; }

        public string? Problem { get; set; }
    }
}
