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
/// The members a page's or a layout's XAML lists in <c>a:Web.Keep</c>, resolved at build time against the model the file
/// names in <c>x:DataType</c> and the member paths of the data contexts on the way to the element, as compiled bindings
/// resolve their paths: an unknown member, one that cannot be set and one of a type the web cannot keep are build errors
/// at the attribute (<c>AIOROS041</c> to <c>AIOROS043</c>).
/// </summary>
internal static class KeptMembers
{
    public const string AiorosNamespace = "https://aioros.dev";

    /// <summary>The <c>a:Web.Keep</c> attributes of a file, with the element each is set on.</summary>
    public static IEnumerable<XAttribute> Attributes(XElement root) =>
        root.DescendantsAndSelf().Select(element => element.Attribute(XName.Get("Web.Keep", AiorosNamespace))).OfType<XAttribute>();

    /// <summary>
    /// The kept members of a file, as code with <c>{SLOT}</c> where the model's slot goes, each with its path from the
    /// model; the file's errors are reported.
    /// </summary>
    public static List<(string Path, string Code)> Resolve(GeneratorOutput output, Compilation compilation, string file, string text, INamedTypeSymbol? model)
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

        foreach (var attribute in Attributes(root))
        {
            var at = At(file, attribute);
            var prefix = Prefix(attribute.Parent!, root, out var unknown);
            foreach (var name in attribute.Value.Split(',').Select(name => name.Trim()).Where(name => name.Length > 0))
            {
                if (unknown is not null || model is null)
                {
                    output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnknownKeptMember, at, name, unknown ?? "but the file names no view model in its x:DataType"));
                    continue;
                }

                var path = prefix.Length == 0 ? name : prefix + "." + name;
                if (Member(output, compilation, at, model, path, name) is { } code && found.All(kept => kept.Path != path))
                {
                    found.Add((path, code));
                }
            }
        }

        return found;
    }

    /// <summary>
    /// The kept members of each file, resolved once, its errors and the state its commands set and it does not keep
    /// (<see cref="UnkeptState"/>) reported once, however many pages it is a layout of.
    /// </summary>
    public static Func<string, IReadOnlyList<(string Path, string Code)>> Cache(GeneratorOutput output, Compilation compilation, Func<string, (string Path, string Text, INamedTypeSymbol? Model)> file)
    {
        var resolved = new Dictionary<string, IReadOnlyList<(string Path, string Code)>>(StringComparer.Ordinal);
        return source =>
        {
            if (!resolved.TryGetValue(source, out var members))
            {
                var (path, text, model) = file(source);
                members = Resolve(output, compilation, path, text, model);
                UnkeptState.Report(output, compilation, text, model, members.Select(member => member.Path));
                resolved[source] = members;
            }

            return members;
        };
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

    private static string? Member(GeneratorOutput output, Compilation compilation, Location at, INamedTypeSymbol model, string path, string name)
    {
        var segments = path.Split('.');
        ITypeSymbol owner = model;
        (ITypeSymbol Type, bool Settable)? property = null;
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
                output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnknownKeptMember, at, name, $"which '{owner.ToDisplayString()}' does not have as a public property"));
                return null;
            }

            if (index < segments.Length - 1)
            {
                owner = property.Value.Type;
            }
        }

        var (memberType, settable) = property!.Value;
        if (KeptCode.Of(memberType) is not { } type)
        {
            output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnsupportedKeptMember, at, name, memberType.ToDisplayString()));
            return null;
        }

        if (!settable && !KeptCode.Refills(type))
        {
            output.ReportDiagnostic(Diagnostic.Create(Diagnostics.ReadOnlyKeptMember, at, name, owner.ToDisplayString()));
            return null;
        }

        var modelName = KeptCode.Name(model);
        var last = segments[segments.Length - 1];
        var between = segments.Take(segments.Length - 1).ToList();
        var reach = between.Count == 0 ? "model is " + modelName + " o" : "model is " + modelName + " m && m." + string.Join("?.", between) + " is { } o";
        var read = "static model => " + reach + " ? (" + KeptCode.Read(type, "o." + last) + ") : null";
        var write = "static (model, text) => { if (!(" + reach + ")) return true; " + KeptCode.Write(type, "o." + last, settable) + " }";
        return "new global::Aioros.Pages.KeptMember({SLOT}, " + SymbolDisplay.FormatLiteral(path, true) + ", " + read + ", " + write + ")" + (type.Shape == KeptCode.Shape.Scalar ? string.Empty : " { Collection = true }");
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
