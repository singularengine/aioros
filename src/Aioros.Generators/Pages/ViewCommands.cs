using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using static Aioros.Generators.Pages.ViewSymbols;

namespace Aioros.Generators.Pages;

/// <summary>
/// Finds the commands a page's <c>Command</c> bindings name that only change the view: their bodies, read from the app's
/// code with the methods, accessors, lambdas and change hooks they reach (<see cref="ViewCode"/>), run synchronously,
/// await nothing and only assign members of the model they run on, or of objects that model creates and owns, or locals;
/// they call no service, no server function, no interface, nothing outside the app but the value and collection types
/// of the base library (<see cref="ViewLibrary"/>), and write no static member and nothing a model was given. The server
/// may run such a command ahead on a copy of the visitor's models, so the browser shows its answer on the next frame, as
/// Phoenix LiveView's JS commands change the page before the server confirms. What cannot be followed is not listed.
/// </summary>
internal sealed class ViewCommands(Compilation app, CancellationToken cancellationToken = default)
{
    private readonly Dictionary<string, string?> _paths = new(StringComparer.Ordinal);

    private readonly ViewCode _code = new(app, cancellationToken);

    /// <summary>The planned paths, in order, of the view-only commands among the <c>Command</c> bindings of a route's page, its layouts and the views placed in them.</summary>
    public List<string> Of(Aioros.Routing.Files.FileRoute route, IReadOnlyList<PlacedView> views, IReadOnlyDictionary<string, (string Path, string Text)> sources)
    {
        var files = route.Layouts.Append(route.Source).Concat(views.Select(view => view.Source)).Where(sources.ContainsKey).Select(source => XamlPage.Parse(sources[source].Text)).ToList();
        return [.. files.SelectMany(file => file.CommandBindings()).Select(binding => Only(binding.DataType, binding.Path))
            .Concat(files.SelectMany(file => file.PageCommandBindings()).Select(binding => Only(binding.DataType, binding.Path) is { } path ? "^" + binding.Depth.ToString(CultureInfo.InvariantCulture) + "." + path : null))
            .OfType<string>().Distinct(StringComparer.Ordinal).OrderBy(path => path, StringComparer.Ordinal)];
    }

    /// <summary>The path a command binding is planned with (a method's ends with <c>()</c>) when its command only changes the view.</summary>
    public string? Only(string dataType, string path)
    {
        var key = dataType + " " + path;
        if (!_paths.TryGetValue(key, out var found))
        {
            _paths[key] = found = path.IndexOf('.') < 0 && app.GetTypeByMetadataName(dataType) is { } type && InApp(type) ? Command(type, path) : null;
        }

        return found;
    }

    private string? Command(INamedTypeSymbol type, string name)
    {
        var root = ViewScope.Root(type);
        if (Generated(type, name) is { } generated)
        {
            return Plain(generated) && _code.Method(generated, root, Arguments(generated, true)) && Enabled(type, generated) ? name : null;
        }

        if (Members(type).OfType<IPropertySymbol>().FirstOrDefault(property => property.Name == name && !property.IsStatic) is { } property)
        {
            return Delegates(property) is { Count: > 0 } bodies && bodies.All(body => _code.Delegated(body, root, [], out _)) ? name : null;
        }

        return Members(type).OfType<IMethodSymbol>().FirstOrDefault(method => method.Name == name && !method.IsStatic && method.DeclaredAccessibility == Accessibility.Public && method.Parameters.Length <= 1) is { } target
            && Plain(target) && _code.Method(target, root, Arguments(target, true))
            ? name + "()"
            : null;
    }

    /// <summary>Whether a <c>[RelayCommand]</c>'s <c>CanExecute</c> member only reads the view.</summary>
    private bool Enabled(INamedTypeSymbol type, IMethodSymbol method)
    {
        var name = method.GetAttributes().SelectMany(attribute => attribute.NamedArguments).Where(argument => argument.Key == "CanExecute").Select(argument => argument.Value.Value as string).FirstOrDefault();
        return name is null || Members(type).FirstOrDefault(member => member.Name == name) switch
        {
            IMethodSymbol check => _code.Method(check, ViewScope.Root(type), Arguments(check, true)),
            IPropertySymbol property => property.GetMethod is { } getter && (Accessor(getter) || _code.Method(getter, ViewScope.Root(type), [])),
            _ => GeneratedName(type, name),
        };
    }

    /// <summary>
    /// The delegates a command property runs: every value its initializer or the type's constructors give it must be a
    /// CommunityToolkit <c>RelayCommand</c> created there from lambdas or method groups, each of which is returned.
    /// </summary>
    private List<IOperation>? Delegates(IPropertySymbol property)
    {
        if (!InApp(property) || property.SetMethod is { DeclaredAccessibility: Accessibility.Public, IsInitOnly: false })
        {
            return null;
        }

        var bodies = new List<IOperation>();
        foreach (var value in Values(property))
        {
            if (_code.Semantic(value.SyntaxTree).GetOperation(value, cancellationToken) is not IObjectCreationOperation { Constructor.ContainingType: { } command } creation
                || command.ContainingNamespace?.ToDisplayString() != "CommunityToolkit.Mvvm.Input" || !command.Name.StartsWith("RelayCommand", StringComparison.Ordinal)
                || creation.Initializer is not null)
            {
                return null;
            }

            var made = creation.Arguments.Where(argument => argument.ArgumentKind != ArgumentKind.DefaultValue).Select(argument => Unwrapped(argument.Value)).ToList();
            if (!made.All(IsDelegate))
            {
                return null;
            }

            bodies.AddRange(made.OfType<IOperation>());
        }

        return bodies;
    }

    private IEnumerable<ExpressionSyntax> Values(IPropertySymbol property) =>
        property.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax(cancellationToken)).OfType<PropertyDeclarationSyntax>()
            .Select(declaration => declaration.Initializer?.Value ?? declaration.ExpressionBody?.Expression).OfType<ExpressionSyntax>()
            .Concat(property.ContainingType.Constructors.SelectMany(constructor => constructor.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax(cancellationToken)))
                .SelectMany(constructor => constructor.DescendantNodes().OfType<AssignmentExpressionSyntax>())
                .Where(assignment => _code.Semantic(assignment.SyntaxTree).GetSymbolInfo(assignment.Left, cancellationToken).Symbol is { } target && SymbolEqualityComparer.Default.Equals(target, property))
                .Select(assignment => assignment.Right));
}
