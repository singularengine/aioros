using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.CodeFixes.Access;

/// <summary>Fixes <c>AIOROS046</c>: adds <c>[Authorize]</c> to the server function's implementation, so every one of its functions requires a signed-in user.</summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AuthorizeFix))]
[Shared]
public sealed class AuthorizeFix : CodeFixProvider
{
    public const string Id = "AIOROS046";

    private const string Namespace = "Microsoft.AspNetCore.Authorization";

    public override ImmutableArray<string> FixableDiagnosticIds { get; } = [Id];

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is not CompilationUnitSyntax unit
            || unit.FindNode(context.Span, getInnermostNodeForTie: true).AncestorsAndSelf().OfType<TypeDeclarationSyntax>().FirstOrDefault() is not { } implementation
            || implementation is InterfaceDeclarationSyntax)
        {
            return;
        }

        var attribute = SyntaxFactory.AttributeList(SyntaxFactory.SingletonSeparatedList(SyntaxFactory.Attribute(SyntaxFactory.IdentifierName("Authorize"))))
            .WithLeadingTrivia(implementation.GetLeadingTrivia())
            .WithTrailingTrivia(SyntaxFactory.ElasticCarriageReturnLineFeed);
        var guarded = implementation.WithoutLeadingTrivia().WithAttributeLists(implementation.AttributeLists.Insert(0, attribute));
        var changed = unit.ReplaceNode(implementation, guarded);
        if (!changed.Usings.Any(static existing => existing.Name?.ToString() == Namespace))
        {
            changed = changed.AddUsings(SyntaxFactory.UsingDirective(SyntaxFactory.ParseName(Namespace)).NormalizeWhitespace().WithTrailingTrivia(SyntaxFactory.ElasticCarriageReturnLineFeed));
        }

        context.RegisterCodeFix(
            CodeAction.Create("Require a signed-in user ([Authorize])", _ => Task.FromResult(context.Document.WithSyntaxRoot(changed)), nameof(AuthorizeFix)),
            context.Diagnostics);
    }
}
