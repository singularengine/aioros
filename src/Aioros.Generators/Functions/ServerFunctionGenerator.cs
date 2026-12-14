using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Aioros.Generators.Pages;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Functions;

[Generator]
public sealed class ServerFunctionGenerator : IIncrementalGenerator
{
    private const string Attribute = "Aioros.Functions.ServerFunctionsAttribute";

    private static readonly DiagnosticDescriptor NotATask = new(
        "AIOROS003",
        "A server function must return Task or Task<T>",
        "'{0}.{1}' must return Task or Task<T> to be a server function",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor Unusable = new(
        "AIOROS009",
        "A server function registration cannot be used",
        "'{0}' cannot be server functions: {1}",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor Unsendable = new(
        "AIOROS015",
        "A server function's data cannot be sent",
        "'{0}' takes or returns '{1}', which cannot be sent between the installed app and the server: {2}",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor UnwritableKey = new(
        "AIOROS019",
        "A data key cannot be written from the server function's arguments",
        "The key '{0}' of '{1}' cannot be written: {2}",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor MutableMemo = new(
        "AIOROS023",
        "A memoized or cached server function's result could be changed",
        "'[{0}]' on '{1}' shares its result with {2}, but {3}",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor Unguarded = new(
        "AIOROS046",
        "A server function has no access rule",
        "'{0}' is a public HTTP endpoint (/_sf/{1}/{2}) that anyone can call without signing in, because neither it nor its implementation or interface has an access rule; add [Authorize] to its implementation or the method, or [AllowAnonymous] if anyone may call it",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor Overridden = new(
        "AIOROS056",
        "[Authorize] overridden by [AllowAnonymous] beside it or farther away",
        "[Authorize] on '{0}' is overridden by [AllowAnonymous] {1}, so anyone can call '{2}' (/_sf/{3}/{4}) without signing in; remove that [AllowAnonymous] and put it on the methods anyone may call, or remove this [Authorize] if the function is meant to be open",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>Reports a <c>[Memo]</c> or <c>[Cached]</c> result a loader could change and a shared cached result that could depend on the user.</summary>
    private static void ReportShared(GeneratorOutput output, INamedTypeSymbol type, FunctionEmitter emitter, Location fallback)
    {
        foreach (var (method, location, problem) in emitter.MemoProblems())
        {
            output.ReportDiagnostic(Diagnostic.Create(MutableMemo, location ?? method.Locations.FirstOrDefault() ?? fallback, "Memo", type.ToDisplayString() + "." + method.Name, "every loader of a load that asks", problem));
        }

        foreach (var (method, cache) in emitter.Caches())
        {
            var at = cache.Location ?? method.Locations.FirstOrDefault() ?? fallback;
            if (cache.Mutable is { } mutable)
            {
                output.ReportDiagnostic(Diagnostic.Create(MutableMemo, at, "Cached", type.ToDisplayString() + "." + method.Name, "every load that asks until it is evicted", mutable));
            }

            if (cache.Request is { } request)
            {
                output.ReportDiagnostic(Diagnostic.Create(Pages.Diagnostics.CachedUserData, at, $"'[Cached(Shared = true)]' on '{type.ToDisplayString()}.{method.Name}' would give every user the same result, but its implementation takes '{request}', through which it can read the user; drop 'Shared' to keep its results per signed-in user"));
            }
        }
    }

    /// <summary>Reports a function without an access rule, at <paramref name="unguarded"/>, an overridden <c>[Authorize]</c>, an unreadable rule and a stray one.</summary>
    private static void ReportAccess(GeneratorOutput output, FunctionEmitter emitter, string group, Location fallback, DiagnosticSeverity unguarded)
    {
        foreach (var (name, route, location) in emitter.Unguarded())
        {
            output.ReportDiagnostic(Diagnostic.Create(Unguarded, location ?? fallback, unguarded, null, null, name, group, route));
        }

        foreach (var (authorize, guarded, name, route, anonymous) in emitter.Overridden())
        {
            output.ReportDiagnostic(Diagnostic.Create(Overridden, authorize.ApplicationSyntaxReference is { } syntax ? Location.Create(syntax.SyntaxTree, syntax.Span) : fallback, guarded, anonymous, name, group, route));
        }

        Access.AccessAttributes.Report(output, emitter.AccessRules());
        Access.AccessAttributes.ReportStray(output, emitter.StrayRules());
    }

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var marked = context.SyntaxProvider.ForAttributeWithMetadataName(
            Attribute,
            static (node, _) => node is Microsoft.CodeAnalysis.CSharp.Syntax.InterfaceDeclarationSyntax,
            static (attributed, _) => FunctionDeclaration.Mark(attributed)).Collect();
        var registered = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => FunctionDeclaration.IsCandidate(node),
            static (syntax, cancellationToken) => FunctionDeclaration.Read(syntax, cancellationToken))
            .Where(static declaration => declaration is not null).Collect();
        context.RegisterSourceOutput(registered.Combine(marked).Combine(context.CompilationProvider).Combine(Pages.AppProjects.OnlyReferencesAnApp(context)).Combine(ClientBuild.ServerSources.Provider(context)).Combine(context.AnalyzerConfigOptionsProvider.Select(static (options, _) => ClientBuild.BoundaryAnalyzer.Severity(options.GlobalOptions))), static (context, input) =>
        {
            var (((((found, attributed), compilation), onlyReferencesAnApp), server), unguarded) = input;
            var augmented = server.Augment(compilation);
            ImmutableArray<FunctionDeclaration> declarations = ReferenceEquals(augmented, compilation)
                ? [.. found.Select(declaration => declaration!), .. attributed]
                : [.. Registered(augmented, context.CancellationToken), .. attributed.Select(declaration => declaration.Rebind(augmented, context.CancellationToken))];
            Generate(ClientBuild.ServerSources.Output(context, compilation, augmented), declarations, augmented, onlyReferencesAnApp, server.ClientBuild, unguarded);
        });
    }

    /// <summary>
    /// Every registration of a client build, read again from its analysis compilation, which adds the server files it
    /// leaves out, so that the interfaces registered in client and server files are the same symbols.
    /// </summary>
    private static IEnumerable<FunctionDeclaration> Registered(Compilation augmented, System.Threading.CancellationToken cancellationToken) =>
        augmented.SyntaxTrees
            .SelectMany(tree => tree.GetRoot(cancellationToken).DescendantNodes().Where(FunctionDeclaration.IsCandidate)
                .Select(node => FunctionDeclaration.Read((Microsoft.CodeAnalysis.CSharp.Syntax.InvocationExpressionSyntax)node, augmented.GetSemanticModel(tree), cancellationToken)))
            .Where(declaration => declaration is not null)
            .Select(declaration => declaration!);

    private static void Generate(GeneratorOutput output, ImmutableArray<FunctionDeclaration> declarations, Compilation compilation, bool onlyReferencesAnApp, bool clientBuild, DiagnosticSeverity unguarded)
    {
        var runtime = !onlyReferencesAnApp && compilation.GetTypeByMetadataName("Aioros.Runtime.Functions.ServerFunctionGroup") is not null;
        var shapes = new DataShapes(compilation);
        var roots = new List<DataShape>();
        var groups = new Dictionary<string, INamedTypeSymbol>(StringComparer.Ordinal);
        var registrations = new List<string>();
        foreach (var service in declarations
            .Where(declaration => Report(output, declaration, declaration.Problem))
            .GroupBy(declaration => declaration.Service, SymbolEqualityComparer.Default)
            .OrderBy(service => service.Key!.ToDisplayString(), StringComparer.Ordinal))
        {
            var all = service.ToList();
            var type = (INamedTypeSymbol)service.Key!;
            if (!Usable(output, type, all) || Group(output, type, all) is not { } group)
            {
                continue;
            }

            if (groups.TryGetValue(group, out var owner))
            {
                Report(output, all[0], $"the group '{group}' is already used by '{owner.ToDisplayString()}'; give one of them another group");
                continue;
            }

            groups[group] = type;
            var methods = type.GetMembers().OfType<IMethodSymbol>().Where(method => method.MethodKind == MethodKind.Ordinary).ToList();
            var emitter = new FunctionEmitter(type, group, methods, [.. all.Select(declaration => declaration.Implementation!).Where(implementation => implementation is not null).Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)], shapes, inProcess: !clientBuild, compilation: compilation);
            var problems = emitter.Problems().ToList();
            foreach (var (method, data, problem) in problems)
            {
                output.ReportDiagnostic(Diagnostic.Create(Unsendable, method.Locations.FirstOrDefault() ?? all[0].Location, type.ToDisplayString() + "." + method.Name, data.ToDisplayString(), problem));
            }

            var keys = emitter.KeyProblems().ToList();
            foreach (var (method, location, key, problem) in keys)
            {
                output.ReportDiagnostic(Diagnostic.Create(UnwritableKey, location ?? method.Locations.FirstOrDefault() ?? all[0].Location, key, type.ToDisplayString() + "." + method.Name, problem));
            }

            ReportShared(output, type, emitter, all[0].Location);
            ReportAccess(output, emitter, group, all[0].Location, unguarded);
            if (problems.Count > 0 || keys.Count > 0)
            {
                continue;
            }

            output.AddSource(type.ToDisplayString() + ".Functions.g.cs", emitter.Source());
            roots.AddRange(emitter.Roots());
            registrations.Add(emitter.Registration);
        }

        if (registrations.Count > 0)
        {
            output.AddSource("AiorosFunctionData.g.cs", DataCodecs.EmitFunctions(roots));
        }

        if (runtime)
        {
            output.AddSource("AiorosFunctions.g.cs", Registry(registrations));
        }
    }

    private static bool Usable(GeneratorOutput output, INamedTypeSymbol type, List<FunctionDeclaration> declarations)
    {
        var generic = type.GetMembers().OfType<IMethodSymbol>().FirstOrDefault(method => method.MethodKind == MethodKind.Ordinary && method.IsGenericMethod);
        var reason = type.TypeKind != TypeKind.Interface ? "it is not an interface; register the interface its implementation is called through"
            : type.IsGenericType ? "it is a generic interface, whose routes could not be named"
            : generic is not null ? $"its method '{generic.Name}' is generic, and a client cannot send a type argument"
            : null;
        if (reason is not null)
        {
            declarations.ForEach(declaration => Report(output, declaration, reason));
            return false;
        }

        var invalid = type.GetMembers().OfType<IMethodSymbol>().Where(method => method.MethodKind == MethodKind.Ordinary && !IsTask(method.ReturnType)).ToList();
        invalid.ForEach(method => output.ReportDiagnostic(Diagnostic.Create(NotATask, method.Locations.FirstOrDefault(), type.Name, method.Name)));
        return invalid.Count == 0;
    }

    private static string? Group(GeneratorOutput output, INamedTypeSymbol type, List<FunctionDeclaration> declarations)
    {
        var given = declarations.Where(declaration => !declaration.Marked && declaration.Group is not null).ToList();
        var conflict = given.FirstOrDefault(declaration => declaration.Group != given[0].Group);
        if (conflict is not null)
        {
            Report(output, conflict, $"it is registered with the groups '{given[0].Group}' and '{conflict.Group}'; keep one");
        }

        return given.FirstOrDefault()?.Group
            ?? declarations.FirstOrDefault(declaration => declaration.Marked)?.Group
            ?? DefaultGroup(type);
    }

    private static string DefaultGroup(INamedTypeSymbol type)
    {
        var name = type.Name.Length > 1 && type.Name[0] == 'I' && char.IsUpper(type.Name[1]) ? type.Name.Substring(1) : type.Name;
        name = name.Length > "Functions".Length && name.EndsWith("Functions", StringComparison.Ordinal) ? name.Substring(0, name.Length - "Functions".Length) : name;
        return char.ToLowerInvariant(name[0]) + name.Substring(1);
    }

    private static bool Report(GeneratorOutput output, FunctionDeclaration declaration, string? problem)
    {
        if (problem is not null)
        {
            output.ReportDiagnostic(Diagnostic.Create(Unusable, declaration.Location, declaration.Service.ToDisplayString(), problem));
        }

        return problem is null;
    }

    private static bool IsTask(ITypeSymbol type) =>
        type is INamedTypeSymbol { Name: "Task", ContainingNamespace: { Name: "Tasks" } } named && named.TypeArguments.Length <= 1;

    private static string Registry(IEnumerable<string> groups) =>
        "// <auto-generated/>\n#nullable enable\nnamespace Aioros.Generated;\n\n"
        + "/// <summary>Every interface the app registers as server functions.</summary>\n"
        + "public static class AiorosFunctions\n{\n"
        + "    public static global::System.Collections.Immutable.ImmutableArray<global::Aioros.Runtime.Functions.ServerFunctionGroup> All { get; } =\n"
        + "        [" + string.Join(", ", groups.OrderBy(name => name, StringComparer.Ordinal)) + "];\n}\n";
}
