using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace Aioros.Generators.Pages;

/// <summary>
/// Reports a list bound to the model whose item template holds fields or buttons while its items have no identity
/// (<c>AIOROS033</c>): no <c>a:Web.ItemKey</c> on the list, no <c>Id</c> member on the template's <c>x:DataType</c>, and
/// an item type that is not a text, a number or an enum. A post can then only tell that the list's count changed, so the
/// engine answers every post that changes it; the warm-up reports the same lists from the compiled plan.
/// </summary>
internal static class UnidentifiedLists
{
    private static readonly string[] Fields =
    [
        "Avalonia.Controls.Button", "Avalonia.Controls.TextBox", "Avalonia.Controls.ComboBox", "Avalonia.Controls.Slider",
        "Avalonia.Controls.NumericUpDown", "Avalonia.Controls.AutoCompleteBox", "Avalonia.Controls.DatePicker",
        "Avalonia.Controls.TimePicker", "Avalonia.Controls.CalendarDatePicker",
    ];

    public static void Report(GeneratorOutput output, Compilation compilation, ImmutableArray<(string Path, string Text)> files)
    {
        if (compilation.GetTypeByMetadataName("Avalonia.Controls.ItemsControl") is not { } lists)
        {
            return;
        }

        var fields = Fields.Select(compilation.GetTypeByMetadataName).OfType<INamedTypeSymbol>().ToList();
        foreach (var file in files.Where(file => file.Text.IndexOf("ItemsSource", StringComparison.Ordinal) >= 0))
        {
            if (StyleSelectors.Root(file.Text) is not { } root)
            {
                continue;
            }

            foreach (var (source, item) in Unidentified(compilation, root, lists, fields))
            {
                output.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnidentifiedList, KeptMembers.At(file.Path, source), Path(source.Value), item.Name));
            }
        }
    }

    private static IEnumerable<(XAttribute Source, INamedTypeSymbol Item)> Unidentified(Compilation compilation, XElement root, INamedTypeSymbol lists, List<INamedTypeSymbol> fields)
    {
        foreach (var list in root.DescendantsAndSelf().Where(element => element.Attribute("ItemsSource") is { } source && source.Value.TrimStart().StartsWith("{", StringComparison.Ordinal)))
        {
            if (list.Attribute(XName.Get("Web.ItemKey", KeptMembers.AiorosNamespace)) is not null
                || StyleSelectors.Type(compilation, list.Name.LocalName) is not { } type || !StyleSelectors.Is(type, lists)
                || list.Elements(XName.Get(list.Name.LocalName + ".ItemTemplate", list.Name.NamespaceName)).Elements().FirstOrDefault(template => template.Name.LocalName == "DataTemplate") is not { } template
                || Item(compilation, template) is not { } item || Identified(item)
                || !template.Descendants().Any(element => StyleSelectors.Type(compilation, element.Name.LocalName) is { } control && fields.Any(field => StyleSelectors.Is(control, field))))
            {
                continue;
            }

            yield return (list.Attribute("ItemsSource")!, item);
        }
    }

    private static INamedTypeSymbol? Item(Compilation compilation, XElement template)
    {
        var dataType = template.Attribute(XName.Get("DataType", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value.Trim();
        var colon = dataType?.IndexOf(':') ?? -1;
        return colon > 0 && XamlPage.Clr(template.GetNamespaceOfPrefix(dataType!.Substring(0, colon))?.NamespaceName) is { } space
            ? compilation.GetTypeByMetadataName(space + "." + dataType.Substring(colon + 1))
            : null;
    }

    private static bool Identified(INamedTypeSymbol item) =>
        item.SpecialType == SpecialType.System_String || item.TypeKind == TypeKind.Enum
        || item.AllInterfaces.Any(contract => contract.ToDisplayString() == "System.IFormattable")
        || Bases(item).Any(type => type.GetMembers("Id").Any(member => member is IPropertySymbol or IFieldSymbol));

    private static IEnumerable<INamedTypeSymbol> Bases(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            yield return current;
        }
    }

    private static string Path(string binding)
    {
        var inner = binding.Trim().TrimStart('{').TrimEnd('}').Trim();
        var space = inner.IndexOf(' ');
        var rest = space < 0 ? string.Empty : inner.Substring(space + 1).Trim();
        var first = rest.Split(',')[0].Trim();
        return first.StartsWith("Path=", StringComparison.Ordinal) ? first.Substring(5) : first;
    }
}
