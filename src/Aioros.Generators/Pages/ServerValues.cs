using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Aioros.Generators.Pages;

/// <summary>
/// The XAML a page writes once for every visitor that the desktop evaluates for its own user: Avalonia's
/// <c>OnFormFactor</c>, resolved for the server's form factor (<c>AIOROS092</c>), and a binding through Avalonia's stream
/// operator (<c>{Binding Feed^}</c>), which the web writes with the value the stream holds then (<c>AIOROS093</c>),
/// unless the page is marked <c>a:Web.Live</c>, whose stream follows the streams its plan reads and pushes their values.
/// </summary>
internal static class ServerValues
{
    private const string AvaloniaNamespace = "https://github.com/avaloniaui";

    private static readonly string[] Bindings = ["{Binding", "{CompiledBinding", "{ReflectionBinding"];

    /// <summary>Reports each use in a file the web renders.</summary>
    public static void Report(GeneratorOutput output, string path, string text, bool live)
    {
        if (text.IndexOf("OnFormFactor", StringComparison.Ordinal) < 0 && text.IndexOf('^') < 0)
        {
            return;
        }

        XElement? root;
        try
        {
            root = XDocument.Parse(text, LoadOptions.SetLineInfo).Root;
        }
        catch (XmlException)
        {
            return;
        }

        foreach (var element in root?.DescendantsAndSelf() ?? [])
        {
            Report(output, path, element, live);
        }
    }

    private static void Report(GeneratorOutput output, string path, XElement element, bool live)
    {
        if (element.Name.LocalName == "OnFormFactor" && element.Name.NamespaceName == AvaloniaNamespace)
        {
            output.ReportDiagnostic(Diagnostic.Create(Diagnostics.ServerFormFactor, At(path, element), path));
        }

        if (element.Name.LocalName == "Binding" && element.Name.NamespaceName == AvaloniaNamespace && !live && element.Attribute("Path")?.Value is { } bound && bound.IndexOf('^') >= 0)
        {
            output.ReportDiagnostic(Diagnostic.Create(Diagnostics.StreamBinding, At(path, element), bound.Trim()));
        }

        foreach (var attribute in element.Attributes())
        {
            var value = attribute.Value.TrimStart();
            if (value.StartsWith("{OnFormFactor", StringComparison.Ordinal))
            {
                output.ReportDiagnostic(Diagnostic.Create(Diagnostics.ServerFormFactor, At(path, attribute), path));
            }
            else if (!live && Streamed(value) is { } streamed)
            {
                output.ReportDiagnostic(Diagnostic.Create(Diagnostics.StreamBinding, At(path, attribute), streamed));
            }
        }
    }

    /// <summary>The path of a binding markup extension when it reads a stream (<c>Feed^.Counted</c>), or nothing.</summary>
    private static string? Streamed(string value)
    {
        var markup = Array.Find(Bindings, prefix => value.StartsWith(prefix, StringComparison.Ordinal) && value.Length > prefix.Length && (char.IsWhiteSpace(value[prefix.Length]) || value[prefix.Length] == '}'));
        if (markup is null)
        {
            return null;
        }

        var first = value.Substring(markup.Length).TrimEnd('}').Split(',')[0].Trim();
        var path = first.StartsWith("Path", StringComparison.Ordinal) && first.IndexOf('=') is var equals and > 0 ? first.Substring(equals + 1).Trim()
            : first.IndexOf('=') >= 0 ? Named(value.Substring(markup.Length)) : first;
        return path is not null && path.IndexOf('^') >= 0 ? path : null;
    }

    private static string? Named(string arguments) => arguments.TrimEnd('}').Split(',')
        .Select(static part => part.Trim())
        .Where(static part => part.StartsWith("Path", StringComparison.Ordinal) && part.IndexOf('=') > 0)
        .Select(static part => part.Substring(part.IndexOf('=') + 1).Trim())
        .FirstOrDefault();

    private static Location At(string path, IXmlLineInfo line)
    {
        var start = line.HasLineInfo() ? new LinePosition(line.LineNumber - 1, line.LinePosition - 1) : default;
        return Location.Create(path, default, new LinePositionSpan(start, start));
    }
}
