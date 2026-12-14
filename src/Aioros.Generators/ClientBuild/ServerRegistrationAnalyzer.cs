using System;
using System.Collections.Immutable;
using System.Linq;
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
/// installed client would carry. Errors in every app; warnings under the transitional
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
    ];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(ServerCodeInClient, ImplementationInClient);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var boundary = ServerBoundary.Read(start.Compilation, start.Options, start.CancellationToken);
            var severity = BoundaryAnalyzer.Severity(start.Options);
            start.RegisterOperationAction(operation => Analyze(operation, boundary, severity), OperationKind.Invocation);
        });
    }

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

    private static void Analyze(OperationAnalysisContext context, ServerBoundary boundary, DiagnosticSeverity severity)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (Describe(method) is not { } call)
        {
            return;
        }

        if (!boundary.IsServerFile(invocation.Syntax.SyntaxTree))
        {
            context.ReportDiagnostic(Diagnostic.Create(ServerCodeInClient, invocation.Syntax.GetLocation(), severity, null, null, call));
        }

        if (method.Name == "AddServerFunction" && method.TypeArguments[1] is INamedTypeSymbol implementation)
        {
            Implementation(context, boundary, severity, method.TypeArguments[0], implementation, invocation.Syntax.GetLocation());
        }
    }

    private static void Implementation(OperationAnalysisContext context, ServerBoundary boundary, DiagnosticSeverity severity, ITypeSymbol service, INamedTypeSymbol implementation, Location registration)
    {
        var definition = implementation.OriginalDefinition;
        if (SymbolEqualityComparer.Default.Equals(definition.ContainingAssembly, context.Compilation.Assembly))
        {
            foreach (var reference in definition.DeclaringSyntaxReferences.Where(reference => !boundary.IsServerFile(reference.SyntaxTree)))
            {
                var location = reference.GetSyntax(context.CancellationToken) is BaseTypeDeclarationSyntax declaration ? declaration.Identifier.GetLocation() : Location.Create(reference.SyntaxTree, reference.Span);
                context.ReportDiagnostic(Diagnostic.Create(ImplementationInClient, location, severity, null, null, definition.Name, service.Name, boundary.Relative(reference.SyntaxTree.FilePath) + ", client code"));
            }

            return;
        }

        if (definition.ContainingAssembly is { } assembly && !boundary.Closure.Assemblies.ContainsKey(assembly.Identity.Name))
        {
            context.ReportDiagnostic(Diagnostic.Create(ImplementationInClient, registration, severity, null, null, definition.Name, service.Name, assembly.Identity.Name + ", a client reference"));
        }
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
