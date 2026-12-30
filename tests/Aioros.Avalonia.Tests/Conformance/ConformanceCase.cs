using System.Collections.Immutable;
using System.Globalization;
using System.Security;
using Aioros.Avalonia.Tests.Models;
using Avalonia;
using Avalonia.Media;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>A property a case sets, and the value it sets it to.</summary>
internal sealed record Assignment(string Property, string Value)
{
    public override string ToString() => $"{Property}={Value}";
}

/// <summary>
/// One case of the matrix: a control in a parent container at a page width, with its content and the properties it sets
/// from one value source (local, a style, a control theme, a binding or a container query). It is written as a frame of a
/// fixed height that clips, so the cases of a page never overlap, and its control on a line of its own, so the control is
/// found by its place on both targets.
/// </summary>
internal sealed record ConformanceCase(
    string Id,
    MatrixControl Control,
    MatrixParent Parent,
    int Width,
    string ContentKind,
    string Content,
    string Source,
    ImmutableArray<Assignment> Assignments,
    Matrix Matrix)
{
    /// <summary>Whether the assignments take effect: a container query's setters hold only at its widths.</summary>
    public bool Applies => Source != "query" || Width <= Matrix.QueryWidth;

    public string Summary =>
        $"{Control.Type} in {Parent.Name} at {Width} px, {ContentKind} content, from {Source}: {(Assignments.IsEmpty ? "nothing set" : string.Join(' ', Assignments))}";

    /// <summary>The frame's lines for the case at <paramref name="index"/> of its page, and which of them holds the control.</summary>
    public (ImmutableArray<string> Lines, int Subject) Frame(int index)
    {
        var lines = ImmutableArray.CreateBuilder<string>();
        var container = Source == "query" ? " Container.Name=\"f\" Container.Sizing=\"Width\"" : string.Empty;
        lines.Add($"    <Border Height=\"{Control.Height}\" ClipToBounds=\"True\" DataContext=\"{{Binding Cases[{index}]}}\"{container}>");
        var setters = string.Concat(Assignments.Select(static a => $"<Setter Property=\"{a.Property}\" Value=\"{a.Value}\" />"));
        if (!Assignments.IsEmpty)
        {
            switch (Source)
            {
                case "style":
                    lines.Add($"      <Border.Styles><Style Selector=\"{Control.ThemeKey}.t\">{setters}</Style></Border.Styles>");
                    break;
                case "query":
                    lines.Add($"      <Border.Styles><ContainerQuery Name=\"f\" Query=\"{Matrix.Query}\"><Style Selector=\"{Control.ThemeKey}.t\">{setters}</Style></ContainerQuery></Border.Styles>");
                    break;
                case "theme":
                    var basedOn = Control.Theme == "based" ? $" BasedOn=\"{{StaticResource {{x:Type {Control.ThemeKey}}}}}\"" : string.Empty;
                    lines.Add($"      <Border.Resources><ControlTheme x:Key=\"t\" TargetType=\"{Control.ThemeKey}\"{basedOn}>{setters}</ControlTheme></Border.Resources>");
                    break;
                default:
                    break;
            }
        }

        var parts = Parent.Xaml.Split("{child}");
        lines.Add("      " + Typed(parts[0]));
        var subject = lines.Count;
        lines.Add("        " + ControlXaml(index));
        lines.Add("      " + parts[1]);
        lines.Add("    </Border>");
        return (lines.ToImmutable(), subject);
    }

    private string ControlXaml(int index)
    {
        var attributes = " Classes=\"t\"" + Source switch
        {
            "local" => string.Concat(Assignments.Select(static a => $" {a.Property}=\"{a.Value}\"")),
            "bound" => string.Concat(Assignments.Select(static a => $" {a.Property}=\"{{Binding {a.Property}}}\"")),
            "theme" when !Assignments.IsEmpty => " Theme=\"{StaticResource t}\"",
            _ => string.Empty,
        };
        return Control.Xaml
            .Replace("{a}", attributes, StringComparison.Ordinal)
            .Replace("{text}", SecurityElement.Escape(Content), StringComparison.Ordinal)
            .Replace("{id}", index.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    /// <summary>The parent's opening tag with the type its bindings compile against: the case's own values.</summary>
    private static string Typed(string open)
    {
        var name = open.IndexOfAny([' ', '>'], 1);
        return string.Concat(open.AsSpan(0, name), " x:DataType=\"m:ConformanceValues\"", open.AsSpan(name));
    }

    /// <summary>The values the case's bindings read: each property it sets, as Avalonia parses its XAML value.</summary>
    public ConformanceValues Values()
    {
        var values = new ConformanceValues();
        foreach (var assignment in Assignments)
        {
            var property = typeof(ConformanceValues).GetProperty(assignment.Property) ?? throw new InvalidDataException($"No bound value for {assignment.Property}.");
            property.SetValue(values, Parse(property.PropertyType, assignment.Value));
        }

        return values;
    }

    public static object Parse(Type type, string value) =>
        type == typeof(double) ? double.Parse(value, CultureInfo.InvariantCulture)
        : type == typeof(bool) ? bool.Parse(value)
        : type == typeof(Thickness) ? Thickness.Parse(value)
        : type == typeof(TextTrimming) ? TextTrimming.Parse(value)
        : type.IsEnum ? Enum.Parse(type, value)
        : throw new InvalidDataException($"No parser for {type.Name}.");

    /// <summary>A page holding this case alone, to paste into an app or a test; a bound case's values follow it.</summary>
    public string Repro()
    {
        var (lines, _) = Frame(0);
        var page = Page([.. lines]);
        return Source == "bound" && !Assignments.IsEmpty
            ? page + Environment.NewLine + $"<!-- bound: Cases[0] holds {string.Join(", ", Assignments)} -->"
            : page;
    }

    private static readonly string[] Opening =
    [
        "<UserControl xmlns=\"https://github.com/avaloniaui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"",
        "             xmlns:m=\"using:Aioros.Avalonia.Tests.Models\" x:DataType=\"m:ConformancePage\">",
        "  <StackPanel>",
    ];

    private static readonly string[] Closing = ["  </StackPanel>", "</UserControl>"];

    public static string Page(IEnumerable<string> frames) => string.Join(Environment.NewLine, Opening.Concat(frames).Concat(Closing));
}
