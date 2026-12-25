using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>
/// Reports a command that sets state its page shows and does not keep (<c>AIOROS044</c>): the web creates a page's model
/// again for every post, so a value a command sets is lost on the next post unless the page lists it in
/// <c>a:Web.Keep</c>. Read from the app's own code only, for the commands the file's <c>Command</c> bindings name
/// (CommunityToolkit's <c>[RelayCommand]</c> methods and plain methods), and the properties it assigns or steps: a bool, a
/// number, an enum, a date, a time, a <c>Guid</c>, their nullables and collections of them, bound one way in the file. A
/// string is left out (a command's message is meant for the answer it writes), as is a property bound to an input, which
/// travels as its field, and a live page, whose model is kept.
/// </summary>
internal static class UnkeptState
{
    private static readonly HashSet<string> InputProperties = new(StringComparer.Ordinal)
    {
        "IsChecked", "SelectedIndex", "SelectedItem", "SelectedItems", "SelectedValue", "Value", "SelectedDate", "SelectedTime", "SelectedDates",
    };

    public static void Report(GeneratorOutput output, Compilation compilation, string text, INamedTypeSymbol? model, IEnumerable<string> kept)
    {
        if (model is null || model.DeclaringSyntaxReferences.Length == 0 || Root(text) is not { } root
            || string.Equals(root.Attribute(XName.Get("Web.Live", KeptMembers.AiorosNamespace))?.Value.Trim(), "true", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var (shown, inputs) = Bound(root);
        shown.ExceptWith(inputs);
        shown.ExceptWith(kept.Select(path => path.Split('.')[0]));
        if (shown.Count == 0)
        {
            return;
        }

        var page = XamlPage.Parse(text);
        var name = model.ToDisplayString();
        var commands = page.CommandBindings().Where(binding => binding.DataType == name).Select(binding => binding.Path)
            .Concat(page.PageCommandBindings().Where(binding => binding.DataType == name).Select(binding => binding.Path))
            .Where(path => path.IndexOf('.') < 0)
            .Select(path => Method(model, path))
            .OfType<IMethodSymbol>()
            .Distinct<IMethodSymbol>(SymbolEqualityComparer.Default);
        foreach (var command in commands)
        {
            foreach (var (property, at) in Set(compilation, command, model).Where(set => shown.Contains(set.Property)))
            {
                output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnkeptCommandState, at, command.Name, property, "the page"));
            }

            foreach (var (property, call, at) in Changed(compilation, command, model).Where(changed => shown.Contains(changed.Property)))
            {
                output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnkeptCollection, at, command.Name, property, call));
            }
        }
    }

    private static XElement? Root(string text)
    {
        try
        {
            return XDocument.Parse(text).Root;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    /// <summary>The first member of every binding path in the file, and those of the bindings to an input, which travel as fields.</summary>
    private static (HashSet<string> Shown, HashSet<string> Inputs) Bound(XElement root)
    {
        var shown = new HashSet<string>(StringComparer.Ordinal);
        var inputs = new HashSet<string>(StringComparer.Ordinal);
        foreach (var element in root.DescendantsAndSelf())
        {
            foreach (var attribute in element.Attributes())
            {
                if (XamlPage.Path(attribute.Value) is not { } path)
                {
                    continue;
                }

                var first = path.Split('.', '[')[0];
                var input = attribute.Value.Replace(" ", string.Empty).IndexOf("Mode=TwoWay", StringComparison.Ordinal) >= 0
                    || InputProperties.Contains(attribute.Name.LocalName)
                    || (attribute.Name.LocalName == "Text" && element.Name.LocalName.EndsWith("Box", StringComparison.Ordinal));
                (input ? inputs : shown).Add(first);
            }
        }

        return (shown, inputs);
    }

    private static IMethodSymbol? Method(INamedTypeSymbol model, string path)
    {
        var name = path.EndsWith("Command", StringComparison.Ordinal) ? path.Substring(0, path.Length - "Command".Length) : path;
        for (var current = model; current is not null; current = current.BaseType)
        {
            if (current.GetMembers().OfType<IMethodSymbol>().FirstOrDefault(method => !method.IsStatic && (method.Name == name || method.Name == name + "Async")) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>The kept-able, settable properties of the model a command's body assigns or steps, with where.</summary>
    private static IEnumerable<(string Property, Location At)> Set(Compilation compilation, IMethodSymbol command, INamedTypeSymbol model)
    {
        foreach (var body in command.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax()))
        {
            var semantic = compilation.GetSemanticModel(body.SyntaxTree);
            var targets = body.DescendantNodes().OfType<AssignmentExpressionSyntax>().Select(assignment => assignment.Left)
                .Concat(body.DescendantNodes().OfType<PostfixUnaryExpressionSyntax>().Select(step => step.Operand))
                .Concat(body.DescendantNodes().OfType<PrefixUnaryExpressionSyntax>().Where(step => step.IsKind(SyntaxKind.PreIncrementExpression) || step.IsKind(SyntaxKind.PreDecrementExpression)).Select(step => step.Operand))
                .Where(target => target is IdentifierNameSyntax || target is MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax });
            foreach (var target in targets)
            {
                var (name, assigned) = semantic.GetSymbolInfo(target).Symbol is IPropertySymbol { IsStatic: false, SetMethod: not null } property && Inherits(model, property.ContainingType)
                    ? (property.Name, property.Type)
                    : Generated(model, target);
                if (assigned is not null && KeptCode.Of(assigned) is { } type && !(type.Kind == KeptCode.Kind.String && type.Shape == KeptCode.Shape.Scalar))
                {
                    yield return (name!, target.GetLocation());
                }
            }
        }
    }

    /// <summary>The model's collections a command's body changes in place (<c>Tabs.Add(file)</c>), with the call and where.</summary>
    private static IEnumerable<(string Property, string Call, Location At)> Changed(Compilation compilation, IMethodSymbol command, INamedTypeSymbol model)
    {
        foreach (var body in command.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax()))
        {
            var semantic = compilation.GetSemanticModel(body.SyntaxTree);
            foreach (var call in body.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (call.Expression is MemberAccessExpressionSyntax { Expression: var target, Name.Identifier.ValueText: var verb } && Changes.Contains(verb)
                    && (target is IdentifierNameSyntax || target is MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax })
                    && semantic.GetSymbolInfo(target).Symbol is IPropertySymbol { IsStatic: false } property && Inherits(model, property.ContainingType)
                    && property.Type.AllInterfaces.Any(contract => contract.OriginalDefinition.ToDisplayString() == "System.Collections.Generic.ICollection<T>"))
                {
                    yield return (property.Name, property.Name + "." + verb, call.GetLocation());
                }
            }
        }
    }

    private static readonly HashSet<string> Changes = new(StringComparer.Ordinal) { "Add", "AddRange", "Insert", "InsertRange", "Remove", "RemoveAt", "RemoveAll", "RemoveRange", "Clear", "Move" };

    /// <summary>
    /// The property CommunityToolkit.Mvvm or ReactiveUI generates from a field of the model that an assignment names
    /// (<c>Zoomed = true</c> for <c>[ObservableProperty] private bool _zoomed</c>), which this generator's compilation does
    /// not have, so the name binds to nothing.
    /// </summary>
    private static (string? Name, ITypeSymbol? Type) Generated(INamedTypeSymbol model, ExpressionSyntax target)
    {
        var name = target switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
            _ => null,
        };
        for (var current = model; current is not null && name is not null; current = current.BaseType)
        {
            if (Plans.PlanAccessors.Candidates(current.GetMembers()).FirstOrDefault(candidate => candidate is { Generated: true, Settable: true, Type: not null, Symbol: IFieldSymbol } && candidate.Name == name) is { } generated)
            {
                return (name, generated.Type);
            }
        }

        return (null, null);
    }

    private static bool Inherits(INamedTypeSymbol model, INamedTypeSymbol owner)
    {
        for (var current = model; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, owner))
            {
                return true;
            }
        }

        return false;
    }
}
