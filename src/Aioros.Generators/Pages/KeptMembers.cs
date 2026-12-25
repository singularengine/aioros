using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Aioros.Generators.Pages;

/// <summary>
/// The members of a page's or a layout's model the web carries across posts: every state member of the model the file
/// names in <c>x:DataType</c> (<see cref="CarriedMembers"/>), and the members it lists in <c>a:Web.Keep</c> that those do
/// not reach, less those it names in <c>a:Web.Forget</c>. Both lists are resolved at build time against the model and the
/// member paths of the data contexts on the way to the element, as compiled bindings resolve their paths: an unknown
/// member, and a kept one that cannot be set or whose type the web cannot carry, are build errors at the attribute
/// (<c>AIOROS041</c> to <c>AIOROS043</c>).
/// </summary>
internal static class KeptMembers
{
    public const string AiorosNamespace = "https://aioros.dev";

    private const string XamlNamespace = "http://schemas.microsoft.com/winfx/2006/xaml";

    /// <summary>The <c>a:Web.Keep</c> attributes of a file, with the element each is set on.</summary>
    public static IEnumerable<XAttribute> Attributes(XElement root) => Attributes(root, "Web.Keep");

    /// <summary>
    /// The members a file's model carries, as code with <c>{SLOT}</c> where the model's slot goes, each with its path from
    /// the model; the file's errors and the state it cannot carry are reported.
    /// </summary>
    public static List<(string Path, string Code)> Resolve(GeneratorOutput output, Compilation compilation, CarriedMembers carried, string file, string text, INamedTypeSymbol? model)
    {
        var found = new List<(string Path, string Code)>();
        XElement root;
        try
        {
            root = XDocument.Parse(text, LoadOptions.SetLineInfo).Root!;
        }
        catch (XmlException)
        {
            return found;
        }

        var forgotten = Paths(output, compilation, file, root, model, "Web.Forget", static _ => true);
        if (model is not null)
        {
            var at = root.Attribute(XName.Get("DataType", XamlNamespace)) is { } type ? At(file, type) : Location.None;
            found.AddRange(carried.Of(model, root, path => forgotten.Exists(forgot => path == forgot || path.StartsWith(forgot + ".", StringComparison.Ordinal)), at));
        }

        var automatic = found.ConvertAll(static member => member.Path);
        found.AddRange(Kept(output, compilation, carried, file, root, model, path => automatic.Exists(member => path == member || path.StartsWith(member + ".", StringComparison.Ordinal))));
        return found;
    }

    /// <summary>
    /// The members of each file, resolved once, its errors and the state it cannot carry reported once, however many pages
    /// it is a layout of.
    /// </summary>
    public static Func<string, IReadOnlyList<(string Path, string Code)>> Cache(GeneratorOutput output, Compilation compilation, CarriedMembers carried, Func<string, (string Path, string Text, INamedTypeSymbol? Model)> file)
    {
        var resolved = new Dictionary<string, IReadOnlyList<(string Path, string Code)>>(StringComparer.Ordinal);
        return source =>
        {
            if (!resolved.TryGetValue(source, out var members))
            {
                var (path, text, model) = file(source);
                members = Resolve(output, compilation, carried, path, text, model);
                resolved[source] = members;
            }

            return members;
        };
    }

    private static IEnumerable<XAttribute> Attributes(XElement root, string name) =>
        root.DescendantsAndSelf().Select(element => element.Attribute(XName.Get(name, AiorosNamespace))).OfType<XAttribute>();

    /// <summary>The members a file lists in <c>a:Web.Keep</c>, as code; those that do not exist, cannot be set or cannot be carried reported.</summary>
    private static List<(string Path, string Code)> Kept(GeneratorOutput output, Compilation compilation, CarriedMembers carried, string file, XElement root, INamedTypeSymbol? model, Func<string, bool> covered)
    {
        var found = new List<(string Path, string Code)>();
        foreach (var attribute in Attributes(root))
        {
            var at = At(file, attribute);
            var prefix = Prefix(attribute.Parent!, root, out var unknown);
            foreach (var name in Names(attribute))
            {
                if (unknown is not null || model is null)
                {
                    output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnknownKeptMember, at, "a:Web.Keep", name, unknown ?? "but the file names no view model in its x:DataType"));
                    continue;
                }

                var path = prefix.Length == 0 ? name : prefix + "." + name;
                if (!(covered(path) && Exists(compilation, model, path) is null) && Member(output, compilation, carried, at, model, path, name) is { } code && found.TrueForAll(kept => kept.Path != path))
                {
                    found.Add((path, code));
                }
            }
        }

        return found;
    }

    /// <summary>The paths, from the file's model, a file lists in an attribute of the given name; each that does not resolve to a member reported.</summary>
    private static List<string> Paths(GeneratorOutput output, Compilation compilation, string file, XElement root, INamedTypeSymbol? model, string attributeName, Func<string, bool> valid)
    {
        var found = new List<string>();
        foreach (var attribute in Attributes(root, attributeName))
        {
            var at = At(file, attribute);
            var prefix = Prefix(attribute.Parent!, root, out var unknown);
            foreach (var name in Names(attribute))
            {
                var path = prefix.Length == 0 ? name : prefix + "." + name;
                if (unknown is not null || model is null)
                {
                    output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnknownKeptMember, at, "a:" + attributeName, name, unknown ?? "but the file names no view model in its x:DataType"));
                }
                else if (Exists(compilation, model, path) is { } missing)
                {
                    output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnknownKeptMember, at, "a:" + attributeName, name, $"which '{missing}' does not have as a property or a field"));
                }
                else if (valid(path))
                {
                    found.Add(path);
                }
            }
        }

        return found;
    }

    private static IEnumerable<string> Names(XAttribute attribute) =>
        attribute.Value.Split(',').Select(name => name.Trim()).Where(name => name.Length > 0);

    /// <summary>The type on a path that lacks the next member, or nothing when every member exists: a property (a generated one included) or, for a forgotten member, a field.</summary>
    private static string? Exists(Compilation compilation, INamedTypeSymbol model, string path)
    {
        ITypeSymbol owner = model;
        foreach (var segment in path.Split('.'))
        {
            if (Find(compilation, owner, segment) is { } property)
            {
                owner = property.Type;
                continue;
            }

            if (Field(owner, segment) is not { } field)
            {
                return owner.ToDisplayString();
            }

            owner = field.Type;
        }

        return null;
    }

    private static IFieldSymbol? Field(ITypeSymbol type, string name)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.GetMembers(name).OfType<IFieldSymbol>().FirstOrDefault(static field => !field.IsStatic) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>The location of an attribute in its file, by its line and column.</summary>
    public static Location At(string file, XAttribute attribute)
    {
        var line = attribute as IXmlLineInfo;
        var start = line.HasLineInfo() ? new LinePosition(line.LineNumber - 1, line.LinePosition - 1) : default;
        return Location.Create(file, default, new LinePositionSpan(start, new LinePosition(start.Line, start.Character + attribute.Name.LocalName.Length + 2)));
    }

    /// <summary>
    /// The member path from the file's model to the element's data context: the paths of the <c>DataContext</c> bindings
    /// on the way, or nothing, with why, when one is not a member path or the element is inside a template.
    /// </summary>
    private static string Prefix(XElement element, XElement root, out string? unknown)
    {
        unknown = null;
        var segments = new List<string>();
        for (var current = element; current is not null && current != root; current = current.Parent)
        {
            if (current.Name.LocalName.EndsWith("Template", StringComparison.Ordinal) || current.Name.LocalName is "Style" or "Styles" || current.Name.LocalName.EndsWith(".Resources", StringComparison.Ordinal))
            {
                unknown = "but it is inside a template, whose data context is chosen at run time; list it on the page's or the layout's elements";
                return string.Empty;
            }

            if (current.Attribute("DataContext") is { } context)
            {
                if (XamlPage.Path(context.Value) is not { } path || path.IndexOf('[') >= 0)
                {
                    unknown = $"but the data context of {current.Name.LocalName} is not a member path of the model ('{context.Value}')";
                    return string.Empty;
                }

                segments.Insert(0, path);
            }
        }

        return string.Join(".", segments);
    }

    private static string? Member(GeneratorOutput output, Compilation compilation, CarriedMembers carried, Location at, INamedTypeSymbol model, string path, string name)
    {
        var segments = path.Split('.');
        ITypeSymbol owner = model;
        (ITypeSymbol Type, bool Settable)? property = null;
        var chain = new List<CarriedEntry>();
        for (var index = 0; index < segments.Length; index++)
        {
            if (index > 0 && owner.IsValueType)
            {
                output.ReportDiagnostic(Diagnostic.Create(Diagnostics.ReadOnlyKeptMember, at, name, owner.ToDisplayString()));
                return null;
            }

            property = Find(compilation, owner, segments[index]);
            if (property is null)
            {
                output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnknownKeptMember, at, "a:Web.Keep", name, $"which '{owner.ToDisplayString()}' does not have as a public property"));
                return null;
            }

            if (index < segments.Length - 1)
            {
                chain.Add(new CarriedEntry(segments[index], property.Value.Type, new CarriedSlot(segments[index], false, null), CarriedKind.Nested, owner.GetMembers(segments[index]).FirstOrDefault() ?? owner));
                owner = property.Value.Type;
            }
        }

        var (memberType, settable) = property!.Value;
        var refills = !settable && CarriedTypes.Refillable(memberType);
        if (!settable && !refills)
        {
            output.ReportDiagnostic(Diagnostic.Create(Diagnostics.ReadOnlyKeptMember, at, name, owner.ToDisplayString()));
            return null;
        }

        var last = segments[segments.Length - 1];
        var symbol = owner.GetMembers(last).FirstOrDefault() ?? owner;
        var leaf = new CarriedEntry(last, memberType, new CarriedSlot(last, settable, null), refills ? CarriedKind.Items : CarriedKind.Value, symbol);
        if (carried.Member(model, chain, leaf, path, out var why) is { } code)
        {
            return code;
        }

        output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnsupportedKeptMember, at, name, memberType.ToDisplayString(), why));
        return null;
    }

    /// <summary>
    /// The type of a readable member and whether it can be set: a declared property, or the property CommunityToolkit.Mvvm
    /// or ReactiveUI generates from an <c>[ObservableProperty]</c> or <c>[Reactive]</c> field (<c>_selectedName</c> gives
    /// <c>SelectedName</c>), which another generator's output hides from this one.
    /// </summary>
    private static (ITypeSymbol Type, bool Settable)? Find(Compilation compilation, ITypeSymbol type, string name)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault(property => !property.IsStatic && !property.IsIndexer
                && property.GetMethod is { } getter && compilation.IsSymbolAccessibleWithin(getter, compilation.Assembly)) is { } found)
            {
                return (found.Type, found.SetMethod is { IsInitOnly: false } setter && compilation.IsSymbolAccessibleWithin(setter, compilation.Assembly));
            }

            if (Plans.PlanAccessors.Candidates(current.GetMembers()).FirstOrDefault(candidate => candidate is { Generated: true, Type: not null, Symbol: IFieldSymbol } && candidate.Name == name) is { } generated)
            {
                return (generated.Type!, generated.Settable);
            }
        }

        return null;
    }
}
