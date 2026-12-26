using System;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Aioros.Generators.Pages;

/// <summary>A page's or a control's XAML, with its class.</summary>
internal sealed class XamlClass(string path, XElement root, string name)
{
    public string Path { get; } = path;

    public XElement Root { get; } = root;

    public string Class { get; } = name;
}

/// <summary>A control a handler is subscribed on, as the generated <c>HandlerSite</c> names it, with the event's letter.</summary>
internal sealed class HandlerTarget(string owner, string? file, int line, int column, string? of, string? name, char kind = ' ') : IEquatable<HandlerTarget>
{
    public string Owner { get; } = owner;

    public string? File { get; } = file;

    public int Line { get; } = line;

    public int Column { get; } = column;

    public string? Of { get; } = of;

    public string? Class { get; } = name;

    public char Kind { get; } = kind;

    /// <summary>For a scroll viewer that follows another's scroll (<see cref="ScrollFollows"/>), the viewer it follows.</summary>
    public HandlerTarget? Leader { get; set; }

    public HandlerTarget With(char letter) => new(Owner, File, Line, Column, Of, Class, letter) { Leader = Leader };

    public bool Equals(HandlerTarget? other) =>
        other is not null && Owner == other.Owner && File == other.File && Line == other.Line && Column == other.Column && Of == other.Of && Class == other.Class && Kind == other.Kind && Equals(Leader, other.Leader);

    public override bool Equals(object? obj) => Equals(obj as HandlerTarget);

    public override int GetHashCode() => ((Owner.GetHashCode() * 31 + (File?.GetHashCode() ?? 0)) * 31 + Line * 7 + Column) * 31 + (Of?.GetHashCode() ?? 0) + (Class?.GetHashCode() ?? 0) + Kind;
}

/// <summary>
/// The control a subscription in a class's C# is made on, when the build can name it: the class itself (<c>this</c>), an
/// element of its XAML by its <c>x:Name</c>, or the descendants a <c>foreach</c> over <c>this.GetLogicalDescendants()</c>
/// (or the visual ones) picks with <c>OfType&lt;T&gt;()</c> and <c>Where(x =&gt; x.Classes.Contains("name"))</c>. An
/// element is named by its place in the XAML, which Avalonia's XAML compiler records on it (<c>XamlSourceInfo</c>).
/// </summary>
internal sealed class HandlerTargets(SemanticModel model, INamedTypeSymbol owner, XamlClass? xaml)
{
    private static readonly string[] Descendants = ["GetLogicalDescendants", "GetVisualDescendants", "GetSelfAndLogicalDescendants", "GetSelfAndVisualDescendants"];

    private static readonly string[] PassedThrough = ["OfType", "ToList", "ToArray", "Cast"];

    private static string Name(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    public static HandlerTarget Element(INamedTypeSymbol owner, string file, XElement element)
    {
        var line = (IXmlLineInfo)element;
        return new HandlerTarget(Name(owner), file, line.LineNumber, line.LinePosition, null, null);
    }

    public HandlerTarget? Of(ExpressionSyntax? receiver)
    {
        if (receiver is null or ThisExpressionSyntax or BaseExpressionSyntax)
        {
            return new HandlerTarget(Name(owner), null, 0, 0, null, null);
        }

        return model.GetSymbolInfo(receiver).Symbol switch
        {
            IFieldSymbol or IPropertySymbol or null when xaml is not null && Named(receiver) is { } element => Element(owner, xaml.Path, element),
            ILocalSymbol local => Iterated(local),
            _ => null,
        };
    }

    /// <summary>
    /// The element of the class's XAML a receiver names by its <c>x:Name</c> when the compilation cannot resolve it: the
    /// field Avalonia's name generator declares for it, which another generator's compilation does not see.
    /// </summary>
    /// <summary>Whether an element of the page's XAML subscribes the method to one of the events (<c>Loaded="OnHoursLoaded"</c>).</summary>
    /// <summary>The element of the page's XAML that subscribes the method to the event (<c>ScrollChanged="OnStrandScrolled"</c>), as a target, and where the subscription is.</summary>
    public (HandlerTarget Target, Location At, string? Name)? Subscriber(string @event, string method) =>
        xaml?.Root.DescendantsAndSelf().Attributes().FirstOrDefault(attribute => attribute.Name.LocalName == @event && attribute.Value.Trim() == method) is { Parent: { } element } attribute
            ? (Element(owner, xaml.Path, element), KeptMembers.At(xaml.Path, attribute), element.Attributes().FirstOrDefault(static named => named.Name.LocalName == "Name")?.Value.Trim())
            : null;

    public bool Subscribes(string[] events, string method) =>
        xaml is not null && xaml.Root.DescendantsAndSelf().Any(element => element.Attributes().Any(attribute => Array.IndexOf(events, attribute.Name.LocalName) >= 0 && attribute.Value.Trim() == method));

    public XElement? Unresolved(ExpressionSyntax? receiver) =>
        receiver is not null && xaml is not null && model.GetSymbolInfo(receiver).Symbol is null ? Named(receiver) : null;

    private XElement? Named(ExpressionSyntax receiver)
    {
        var name = receiver switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } member => member.Name.Identifier.ValueText,
            _ => null,
        };
        return name is null
            ? null
            : xaml!.Root.DescendantsAndSelf().FirstOrDefault(element => element.Attributes().Any(attribute => attribute.Name.LocalName == "Name" && attribute.Value.Trim() == name));
    }

    private HandlerTarget? Iterated(ILocalSymbol local)
    {
        if (local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is not ForEachStatementSyntax loop)
        {
            return null;
        }

        string? name = null;
        var source = loop.Expression;
        while (source is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member } invocation)
        {
            var method = member.Name.Identifier.ValueText;
            if (Array.IndexOf(Descendants, method) >= 0)
            {
                return member.Expression is ThisExpressionSyntax && invocation.ArgumentList.Arguments.Count == 0
                    ? new HandlerTarget(Name(owner), null, 0, 0, Name(local.Type), name)
                    : null;
            }

            if (method == "Where" && name is null && invocation.ArgumentList.Arguments.Count == 1
                && invocation.ArgumentList.Arguments[0].Expression is LambdaExpressionSyntax lambda && Class(lambda) is { } found)
            {
                name = found;
            }
            else if (Array.IndexOf(PassedThrough, method) < 0)
            {
                return null;
            }

            source = member.Expression;
        }

        return null;
    }

    /// <summary>The class a filter keeps: <c>x =&gt; x.Classes.Contains("name")</c>.</summary>
    private static string? Class(LambdaExpressionSyntax lambda) =>
        lambda.Body is InvocationExpressionSyntax
        {
            Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Contains", Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Classes" } },
            ArgumentList.Arguments.Count: 1,
        } contains && contains.ArgumentList.Arguments[0].Expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression)
            ? literal.Token.ValueText
            : null;
}
