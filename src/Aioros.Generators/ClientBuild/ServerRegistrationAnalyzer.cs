using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Aioros.Generators.ClientBuild;

/// <summary>
/// Reports the server's registrations written in client code, <c>AddServerFunction&lt;TInterface, TImplementation&gt;</c>
/// and <c>builder.Server(...)</c>: the installed client is compiled from every file but the server files, so they would
/// reach its assembly, or fail its build once their types live in server files. Their place is the generated server entry
/// point, <c>AiorosApplication.Server(builder)</c>, implemented in a server file. A warning, and an error once the app
/// declares that it ships a client installer (<c>AiorosClient</c>).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ServerRegistrationAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor ServerCodeInClient = new(
        "AIOROS048",
        "A server registration is written in client code",
        "'{0}' is in client code, so the installed client would carry it; move it into AiorosApplication.Server(builder) in a server file (Program.Server.cs, a *.Server.cs file or the Server/ folder), which the client is built without",
        "Aioros",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    private const string Registration = "Microsoft.AspNetCore.Builder.AiorosFunctionRegistration";
    private const string HostRole = "Microsoft.AspNetCore.Builder.AiorosHostRole";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(ServerCodeInClient);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var options = start.Options.AnalyzerConfigOptionsProvider.GlobalOptions;
            var directory = options.TryGetValue("build_property.MSBuildProjectDirectory", out var value) ? value : string.Empty;
            var severity = options.TryGetValue("build_property.AiorosClient", out var client) && string.Equals(client, "true", StringComparison.OrdinalIgnoreCase)
                ? DiagnosticSeverity.Error
                : DiagnosticSeverity.Warning;
            start.RegisterOperationAction(operation => Analyze(operation, directory, severity), OperationKind.Invocation);
        });
    }

    private static void Analyze(OperationAnalysisContext context, string directory, DiagnosticSeverity severity)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        var call = method.Name switch
        {
            "AddServerFunction" when method.TypeArguments.Length == 2 && DeclaredIn(method, Registration) =>
                $"AddServerFunction<{method.TypeArguments[0].Name}, {method.TypeArguments[1].Name}>(...)",
            "Server" when DeclaredIn(method, HostRole) => "builder.Server(...)",
            _ => null,
        };
        if (call is not null && !ServerFiles.Contains(invocation.Syntax.SyntaxTree.FilePath, directory))
        {
            context.ReportDiagnostic(Diagnostic.Create(ServerCodeInClient, invocation.Syntax.GetLocation(), severity, null, null, call));
        }
    }

    private static bool DeclaredIn(IMethodSymbol method, string type)
    {
        for (var containing = (method.ReducedFrom ?? method).ContainingType; containing is not null; containing = containing.ContainingType)
        {
            if (containing.ToDisplayString() == type)
            {
                return true;
            }
        }

        return false;
    }
}
