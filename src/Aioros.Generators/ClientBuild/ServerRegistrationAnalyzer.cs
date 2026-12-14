using System;
using System.Collections.Immutable;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Aioros.Generators.ClientBuild;

/// <summary>
/// Reports the server's registrations written in client code (<see cref="Registrations"/>): the installed client is
/// compiled from every file but the server files, so they would reach its assembly, or fail its build once their types
/// live in server files. Their place is the generated server entry point, <c>AiorosApplication.Server(builder)</c>,
/// implemented in a server file. And it reports a server function whose implementation is client code, whose body the
/// installed client would carry. A client build, whose compilation leaves the server files out, reads them through
/// the same analysis-only view the function generator uses (<see cref="ServerSources"/>), so it judges their
/// registrations too. Errors in every app; warnings under the transitional
/// <c>&lt;AiorosClient&gt;false&lt;/AiorosClient&gt;</c>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ServerRegistrationAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor ServerCodeInClient = new(
        "AIOROS048",
        "A server registration is written in client code",
        "'{0}' is in client code, so the installed client would carry it; move it into AiorosApplication.Server(builder) in a server file (Program.Server.cs, a *.Server.cs file or the Server/ folder), which the client is built without",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor ImplementationInClient = new(
        "AIOROS060",
        "A server function's implementation is client code",
        "'{0}' implements the server function '{1}', but it is declared in {2}, so the installed client would carry its body; move it into the Server/ folder or a *.Server.cs file, or into a project referenced with Aioros=\"Server\"",
        "Aioros",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor ServerCodeInClientBuild = AtCompilationEnd(ServerCodeInClient);

    private static readonly DiagnosticDescriptor ImplementationInClientBuild = AtCompilationEnd(ImplementationInClient);

    private const string Registration = "Microsoft.AspNetCore.Builder.AiorosFunctionRegistration";
    private const string HostRole = "Microsoft.AspNetCore.Builder.AiorosHostRole";

    /// <summary>
    /// The registrations only a server runs, by the type that declares them: server functions, the server's gate, a
    /// database context, ASP.NET Core's authentication and authorization policies, Identity, Data Protection, and the
    /// endpoints that answer requests. What every host may run, such as <c>AddAuthorizationCore</c>, health checks or the
    /// output cache, is left out.
    /// </summary>
    internal static readonly ImmutableArray<(string Type, ImmutableArray<string> Methods)> Registrations =
    [
        (Registration, ["AddServerFunction"]),
        (HostRole, ["Server"]),
        ("Microsoft.Extensions.DependencyInjection.EntityFrameworkServiceCollectionExtensions", ["AddDbContext", "AddDbContextPool", "AddDbContextFactory", "AddPooledDbContextFactory"]),
        ("Microsoft.Extensions.DependencyInjection.AuthenticationServiceCollectionExtensions", ["AddAuthentication"]),
        ("Microsoft.Extensions.DependencyInjection.PolicyServiceCollectionExtensions", ["AddAuthorization", "AddAuthorizationBuilder"]),
        ("Microsoft.Extensions.DependencyInjection.IdentityServiceCollectionExtensions", ["AddIdentity", "AddIdentityCore", "AddIdentityApiEndpoints"]),
        ("Microsoft.Extensions.DependencyInjection.IdentityServiceCollectionUIExtensions", ["AddDefaultIdentity"]),
        ("Microsoft.Extensions.DependencyInjection.IdentityEntityFrameworkBuilderExtensions", ["AddEntityFrameworkStores"]),
        ("Microsoft.Extensions.DependencyInjection.DataProtectionServiceCollectionExtensions", ["AddDataProtection"]),
        ("Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions", ["Map", "MapGet", "MapPost", "MapPut", "MapDelete", "MapPatch", "MapMethods", "MapFallback"]),
        ("Microsoft.AspNetCore.Builder.ControllerEndpointRouteBuilderExtensions", ["MapControllers", "MapControllerRoute", "MapDefaultControllerRoute", "MapAreaControllerRoute"]),
        ("Microsoft.AspNetCore.Builder.HubEndpointRouteBuilderExtensions", ["MapHub"]),
        ("Microsoft.AspNetCore.Routing.IdentityApiEndpointRouteBuilderExtensions", ["MapIdentityApi"]),
        ("Microsoft.AspNetCore.Builder.MapExtensions", ["Map"]),
        ("Microsoft.AspNetCore.Builder.MapWhenExtensions", ["MapWhen"]),
        ("Microsoft.AspNetCore.Builder.RunExtensions", ["Run"]),
    ];

    private const string Middleware = "Microsoft.AspNetCore.Builder.UseExtensions";
    private const string EndpointRouteBuilder = "Microsoft.AspNetCore.Routing.IEndpointRouteBuilder";
    private const string EndpointConventionBuilder = "Microsoft.AspNetCore.Builder.IEndpointConventionBuilder";
    private const string Functions = "Aioros.Functions.ServerFunctionsAttribute";
    private const string Group = "Aioros.Runtime.Functions.ServerFunctionGroup";

    /// <summary>The types whose methods register a service, which a server function's interface must not be given from client code.</summary>
    private static readonly ImmutableArray<string> ServiceRegistrations =
    [
        "Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions",
        "Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions",
    ];

    private static readonly ImmutableArray<string> ServiceMethods =
    [
        "AddScoped", "AddTransient", "AddSingleton", "AddKeyedScoped", "AddKeyedTransient", "AddKeyedSingleton",
        "TryAddScoped", "TryAddTransient", "TryAddSingleton", "TryAddKeyedScoped", "TryAddKeyedTransient", "TryAddKeyedSingleton",
    ];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(ServerCodeInClient, ImplementationInClient, ServerCodeInClientBuild, ImplementationInClientBuild);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var boundary = ServerBoundary.Read(start.Compilation, start.Options, start.CancellationToken);
            var severity = BoundaryAnalyzer.Severity(start.Options);
            start.RegisterOperationAction(
                operation => Analyze((IInvocationOperation)operation.Operation, operation.Compilation, boundary, (descriptor, location, arguments) => operation.ReportDiagnostic(Diagnostic.Create(descriptor, location, severity, null, null, arguments)), operation.CancellationToken),
                OperationKind.Invocation);
            var server = ServerSources.Read(start.Options, start.CancellationToken);
            if (!server.Files.IsDefaultOrEmpty)
            {
                start.RegisterCompilationEndAction(end => Server(end, server, boundary, severity));
            }
        });
    }

    /// <summary>
    /// Judges the registrations of the server files a client build leaves out, read into an analysis-only compilation;
    /// a diagnostic at a registration there is reported at its file as an external location, as the build prints it.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("MicrosoftCodeAnalysisCorrectness", "RS1030", Justification = "The server files are not in the analyzer's compilation, so no analysis action is given their semantic model.")]
    private static void Server(CompilationAnalysisContext end, ServerSources server, ServerBoundary boundary, DiagnosticSeverity severity)
    {
        var augmented = server.Augment(end.Compilation);
        void Report(DiagnosticDescriptor descriptor, Location location, object[] arguments) =>
            end.ReportDiagnostic(Diagnostic.Create(descriptor == ServerCodeInClient ? ServerCodeInClientBuild : ImplementationInClientBuild, Outside(location, end.Compilation), severity, null, null, arguments));
        foreach (var tree in augmented.SyntaxTrees.Where(tree => !end.Compilation.ContainsSyntaxTree(tree)))
        {
            var model = augmented.GetSemanticModel(tree);
            foreach (var node in tree.GetRoot(end.CancellationToken).DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (model.GetOperation(node, end.CancellationToken) is IInvocationOperation invocation)
                {
                    Analyze(invocation, augmented, boundary, Report, end.CancellationToken);
                }
            }
        }
    }

    private static Location Outside(Location location, Compilation compilation) =>
        location.SourceTree is { } tree && !compilation.ContainsSyntaxTree(tree) ? Location.Create(tree.FilePath, location.SourceSpan, location.GetLineSpan().Span) : location;

    private static DiagnosticDescriptor AtCompilationEnd(DiagnosticDescriptor descriptor) =>
        new(descriptor.Id, descriptor.Title, descriptor.MessageFormat, descriptor.Category, descriptor.DefaultSeverity, descriptor.IsEnabledByDefault, customTags: WellKnownDiagnosticTags.CompilationEnd);

    /// <summary>How a server-only registration is named in a diagnostic, or null for any other method.</summary>
    internal static string? Describe(IMethodSymbol method)
    {
        var declared = method.ReducedFrom ?? method;
        foreach (var (type, methods) in Registrations)
        {
            if (methods.Contains(declared.Name) && DeclaredIn(declared, type))
            {
                return type switch
                {
                    HostRole => "builder.Server(...)",
                    Registration when method.TypeArguments.Length != 2 => null,
                    _ when method.TypeArguments.Length > 0 => $"{method.Name}<{string.Join(", ", method.TypeArguments.Select(argument => argument.Name))}>(...)",
                    _ => $"{method.Name}(...)",
                };
            }
        }

        return null;
    }

    private static void Analyze(IInvocationOperation invocation, Compilation compilation, ServerBoundary boundary, Action<DiagnosticDescriptor, Location, object[]> report, CancellationToken cancellationToken)
    {
        var method = invocation.TargetMethod;
        if (Service(invocation, compilation) is { } service)
        {
            Registered(compilation, boundary, report, invocation, service);
            return;
        }

        if ((Describe(method) ?? Terminal(invocation) ?? Endpoints(method, compilation, boundary)) is not { } call)
        {
            return;
        }

        if (!boundary.IsServerFile(invocation.Syntax.SyntaxTree))
        {
            report(ServerCodeInClient, invocation.Syntax.GetLocation(), [call]);
        }

        if (method.Name == "AddServerFunction" && method.TypeArguments[1] is INamedTypeSymbol implementation)
        {
            Implementation(compilation, boundary, report, method.TypeArguments[0], implementation, invocation.Syntax.GetLocation(), cancellationToken);
        }
    }

    private static void Implementation(Compilation compilation, ServerBoundary boundary, Action<DiagnosticDescriptor, Location, object[]> report, ITypeSymbol service, INamedTypeSymbol implementation, Location registration, CancellationToken cancellationToken)
    {
        var definition = implementation.OriginalDefinition;
        if (SymbolEqualityComparer.Default.Equals(definition.ContainingAssembly, compilation.Assembly))
        {
            foreach (var reference in definition.DeclaringSyntaxReferences.Where(reference => !boundary.IsServerFile(reference.SyntaxTree)))
            {
                var location = reference.GetSyntax(cancellationToken) is BaseTypeDeclarationSyntax declaration ? declaration.Identifier.GetLocation() : Location.Create(reference.SyntaxTree, reference.Span);
                report(ImplementationInClient, location, [definition.Name, service.Name, boundary.Relative(reference.SyntaxTree.FilePath) + ", client code"]);
            }

            return;
        }

        if (definition.ContainingAssembly is { } assembly && !boundary.Closure.Assemblies.ContainsKey(assembly.Identity.Name))
        {
            report(ImplementationInClient, registration, [definition.Name, service.Name, assembly.Identity.Name + ", a client reference"]);
        }
    }

    /// <summary>The server function interface a service registration gives a body to, or null for any other call.</summary>
    private static ITypeSymbol? Service(IInvocationOperation invocation, Compilation compilation)
    {
        var method = invocation.TargetMethod.ReducedFrom ?? invocation.TargetMethod;
        if (!ServiceMethods.Contains(method.Name) || !ServiceRegistrations.Any(type => DeclaredIn(method, type)))
        {
            return null;
        }

        var service = invocation.TargetMethod.TypeArguments.Length > 0
            ? invocation.TargetMethod.TypeArguments[0]
            : invocation.Arguments.Select(argument => Unwrap(argument.Value)).OfType<ITypeOfOperation>().FirstOrDefault()?.TypeOperand;
        return service is not null && Function(service, compilation) ? service : null;
    }

    /// <summary>
    /// Whether an interface is a server function's: marked with the deprecated <c>[ServerFunctions]</c>, or given its
    /// group by the function generator, which writes <c>{Name}Functions.Group</c> beside it for each interface the app
    /// registers with <c>AddServerFunction</c>.
    /// </summary>
    private static bool Function(ITypeSymbol service, Compilation compilation)
    {
        if (service.TypeKind != TypeKind.Interface)
        {
            return false;
        }

        if (service.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == Functions))
        {
            return true;
        }

        var name = service.Name.Length > 1 && service.Name[0] == 'I' && char.IsUpper(service.Name[1]) ? service.Name.Substring(1) : service.Name;
        var group = service.ContainingNamespace is { IsGlobalNamespace: false } space ? $"{space.ToDisplayString()}.{name}Functions" : name + "Functions";
        return compilation.GetTypeByMetadataName(group) is { IsStatic: true } generated
            && generated.GetMembers("Group").OfType<IPropertySymbol>().Any(property => property.IsStatic && property.Type.ToDisplayString() == Group);
    }

    private static IOperation Unwrap(IOperation operation) => operation is IConversionOperation conversion ? Unwrap(conversion.Operand) : operation;

    /// <summary>
    /// Reports a registration of a server function's interface whose body is client code: the implementation it names,
    /// the type its instance or its factory returns, or a factory written in client code. The endpoint and the in-process
    /// callers resolve the interface, so the last registration's body is the one that answers.
    /// </summary>
    private static void Registered(Compilation compilation, ServerBoundary boundary, Action<DiagnosticDescriptor, Location, object[]> report, IInvocationOperation invocation, ITypeSymbol service)
    {
        var location = invocation.Syntax.GetLocation();
        var reported = false;
        var bodies = Bodies(invocation, service, out var factory);
        foreach (var implementation in bodies)
        {
            if (Where(implementation, compilation, boundary) is { } place)
            {
                report(ImplementationInClient, location, [implementation.Name, service.Name, place]);
                reported = true;
            }
        }

        if (factory && !reported && !boundary.IsServerFile(invocation.Syntax.SyntaxTree))
        {
            report(ImplementationInClient, location, [service.Name + "'s factory", service.Name, boundary.Relative(invocation.Syntax.SyntaxTree.FilePath) + ", client code"]);
        }
    }

    /// <summary>The classes a service registration gives the interface as its body: the implementation it names, its instance's type, or the types its factory returns.</summary>
    private static List<INamedTypeSymbol> Bodies(IInvocationOperation invocation, ITypeSymbol service, out bool factory)
    {
        factory = false;
        var bodies = new List<ITypeSymbol>();
        if (invocation.TargetMethod.TypeArguments.Length > 1)
        {
            bodies.Add(invocation.TargetMethod.TypeArguments[1]);
        }

        bodies.AddRange(invocation.Arguments.Select(argument => Unwrap(argument.Value)).OfType<ITypeOfOperation>().Skip(invocation.TargetMethod.TypeArguments.Length > 0 ? 0 : 1).Select(type => type.TypeOperand));
        foreach (var argument in invocation.Arguments.Where(argument => argument.ArgumentKind != ArgumentKind.DefaultValue && argument.Parameter is { Ordinal: > 0 }))
        {
            var value = Unwrap(argument.Value);
            if (value is IDelegateCreationOperation { Target: IAnonymousFunctionOperation lambda })
            {
                factory = true;
                bodies.AddRange(lambda.Body.Descendants().OfType<IReturnOperation>().Select(returned => returned.ReturnedValue is { } result ? Unwrap(result).Type : null).OfType<ITypeSymbol>());
            }
            else if (value.Type is { } type && SymbolEqualityComparer.Default.Equals(argument.Parameter!.Type, service))
            {
                bodies.Add(type);
            }
        }

        return bodies.OfType<INamedTypeSymbol>().Where(type => type.TypeKind == TypeKind.Class).Select(type => type.OriginalDefinition).Distinct(SymbolEqualityComparer.Default).OfType<INamedTypeSymbol>().ToList();
    }

    /// <summary>Where a class declared in client code is, for AIOROS060: its first client file, or the client reference it comes from; null for server code.</summary>
    private static string? Where(INamedTypeSymbol implementation, Compilation compilation, ServerBoundary boundary)
    {
        if (SymbolEqualityComparer.Default.Equals(implementation.ContainingAssembly, compilation.Assembly))
        {
            return implementation.DeclaringSyntaxReferences.FirstOrDefault(reference => !boundary.IsServerFile(reference.SyntaxTree)) is { } reference
                ? boundary.Relative(reference.SyntaxTree.FilePath) + ", client code"
                : null;
        }

        return implementation.ContainingAssembly is { } assembly && boundary.Closure.References.Contains(assembly.Identity.Name) ? assembly.Identity.Name + ", a client reference" : null;
    }

    /// <summary>A terminal middleware, an <c>app.Use</c> lambda that never calls its <c>next</c>, so it answers requests itself; null otherwise.</summary>
    private static string? Terminal(IInvocationOperation invocation)
    {
        var method = invocation.TargetMethod.ReducedFrom ?? invocation.TargetMethod;
        if (method.Name != "Use" || !DeclaredIn(method, Middleware))
        {
            return null;
        }

        var middleware = invocation.Arguments.Select(argument => Unwrap(argument.Value)).OfType<IDelegateCreationOperation>().Select(creation => creation.Target).OfType<IAnonymousFunctionOperation>().FirstOrDefault();
        if (middleware is not { Symbol.Parameters.Length: 2 })
        {
            return null;
        }

        var next = middleware.Symbol.Parameters[1];
        return middleware.Body.Descendants().OfType<IParameterReferenceOperation>().Any(reference => SymbolEqualityComparer.Default.Equals(reference.Parameter, next)) ? null : "Use(...)";
    }

    /// <summary>
    /// A method of a client reference that registers endpoints: it takes an <c>IEndpointRouteBuilder</c> or returns an
    /// endpoint convention builder, which only endpoint registrations do. An analyzer cannot read a referenced method's
    /// body, so its signature stands for it. Aioros's own assemblies and the framework, which is no reference of the app's,
    /// are left out; a server reference's methods are AIOROS049.
    /// </summary>
    private static string? Endpoints(IMethodSymbol method, Compilation compilation, ServerBoundary boundary)
    {
        var declared = method.ReducedFrom ?? method;
        if (declared.ContainingAssembly is not { } assembly || SymbolEqualityComparer.Default.Equals(assembly, compilation.Assembly)
            || !boundary.Closure.References.Contains(assembly.Identity.Name) || assembly.Identity.Name.StartsWith("Aioros", StringComparison.Ordinal))
        {
            return null;
        }

        var endpoints = declared.Parameters.Any(parameter => parameter.Type.ToDisplayString() == EndpointRouteBuilder)
            || declared.ReturnType.ToDisplayString() == EndpointConventionBuilder
            || declared.ReturnType.AllInterfaces.Any(type => type.ToDisplayString() == EndpointConventionBuilder);
        return endpoints ? $"{method.Name}(...)" : null;
    }

    private static bool DeclaredIn(IMethodSymbol method, string type)
    {
        for (var containing = method.ContainingType; containing is not null; containing = containing.ContainingType)
        {
            if (containing.ToDisplayString() == type)
            {
                return true;
            }
        }

        return false;
    }
}
