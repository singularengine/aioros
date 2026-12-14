using System.Collections.Immutable;
using System.Globalization;
using Aioros.Routing.Files;

namespace Aioros.Mcp.Scaffolding;

/// <summary>
/// The files a page, a layout, a not-found or an error page starts from, at the folder the file-based routes give a route
/// (<c>/inbox/{id}</c> at <c>Pages/inbox/[id]</c>, <c>{*rest}</c> at <c>[...rest]</c>), as the template writes them.
/// </summary>
public static class Scaffolder
{
    public static readonly ImmutableArray<string> Kinds = ["page", "layout", "not-found", "error", "function"];

    /// <summary>The files to write, relative to the app's folder, or none when the route leaves <c>Pages</c>.</summary>
    /// <remarks>A <paramref name="desktop"/> page leaves out the web, and its loader is a client loader, <c>Page.Client.Loader.cs</c>, which runs on the user's machine.</remarks>
    public static ImmutableArray<(string Source, string Text)>? Plan(McpApp app, string kind, string route, string? model, bool loader, bool desktop = false)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (Folder(route) is not { } folder)
        {
            return null;
        }

        var name = Name(route);
        var parameters = (route ?? string.Empty).Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Where(static segment => segment.StartsWith('{'))
            .Select(static segment => segment.Trim('{', '}', '*'))
            .ToList();
        return kind switch
        {
            "page" => [
                (folder + FileRoutes.PageFile, Page(app, name, model, desktop ? " a:Page.Platforms=\"Desktop\"" : string.Empty)),
                .. loader ? [(folder + (desktop ? "Page.Client.Loader.cs" : "Page.Loader.cs"), Loader(app, name, parameters, model is not null))] : Array.Empty<(string, string)>(),
                .. model is not null ? [("Models/" + model + ".cs", Model(app, name, model, loader, parameters))] : Array.Empty<(string, string)>(),
            ],
            "layout" => [(folder + FileRoutes.LayoutFile, Layout(name))],
            "not-found" => [(folder + FileRoutes.NotFoundFile, Message("Not found", "This page does not exist."))],
            "error" => [(folder + FileRoutes.ErrorFile, Message("Something went wrong", "The page could not be shown."))],
            _ => [],
        };
    }

    private static string? Folder(string? route)
    {
        var segments = (route ?? string.Empty).Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Any(static segment => segment is "." or ".." || segment.Contains('\\', StringComparison.Ordinal) || segment.Contains(':', StringComparison.Ordinal)))
        {
            return null;
        }

        var folders = segments.Select(static segment => segment switch
        {
            ['{', '*', .. var name, '}'] => "[..." + name + "]",
            ['{', .. var name, '}'] => "[" + name + "]",
            _ => segment,
        });
        return string.Concat(new[] { FileRoutes.PagesFolder }.Concat(folders).Select(static folder => folder + "/"));
    }

    private static string Name(string? route)
    {
        var segment = (route ?? string.Empty).Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault(static segment => !segment.StartsWith('{'));
        return segment is null ? "Home" : string.Concat(segment.Split('-', '_', '.').Where(static part => part.Length > 0).Select(static part => char.ToUpperInvariant(part[0]) + part[1..]));
    }

    private static string Page(McpApp app, string name, string? model, string platforms) => model is null
        ? $"""
            <UserControl xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"{(platforms.Length > 0 ? " xmlns:a=\"https://aioros.dev\"" + platforms : string.Empty)}>
              <StackPanel Spacing="16">
                <TextBlock Classes="h1" Text="{name}" />
              </StackPanel>
            </UserControl>

            """
        : $"""
            <UserControl xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                         xmlns:m="using:{app.Namespace}.Models" x:DataType="m:{model}"{(platforms.Length > 0 ? " xmlns:a=\"https://aioros.dev\"" + platforms : string.Empty)}>
              <StackPanel Spacing="16">
                <TextBlock Classes="h1" Text="{name}" />
              </StackPanel>
            </UserControl>

            """;

    private static string Loader(McpApp app, string name, IReadOnlyList<string> parameters, bool modelled)
    {
        var arguments = string.Join(", ", parameters.Select(static parameter => "string " + parameter));
        var values = string.Join(", ", parameters);
        var usings = modelled ? $"using Aioros.Pages;\nusing {app.Namespace}.Models;\n" : "using Aioros.Pages;\n";
        var data = modelled ? string.Empty : Data(name, parameters) + "\n\n";
        return $$"""
            {{usings}}
            namespace {{app.Namespace}}.Pages;

            {{data}}public sealed class {{name}}Loader
            {
                public LoaderResult<{{name}}Data> Load({{arguments}}) => LoaderResult.With(new {{name}}Data({{values}}), "{{name}}");
            }

            """;
    }

    /// <summary>The loader's data, which its model takes: client code, kept out of <c>Page.Loader.cs</c>, which a client build leaves out.</summary>
    private static string Data(string name, IReadOnlyList<string> parameters) =>
        $"public sealed record {name}Data({string.Join(", ", parameters.Select(static parameter => "string " + char.ToUpperInvariant(parameter[0]) + parameter[1..]))});";

    private static string Model(McpApp app, string name, string model, bool loader, IReadOnlyList<string> parameters) => loader
        ? $$"""
            namespace {{app.Namespace}}.Models;

            {{Data(name, parameters)}}

            public sealed partial class {{model}}({{name}}Data data)
            {
                public {{name}}Data Data { get; } = data;
            }

            """
        : $$"""
            namespace {{app.Namespace}}.Models;

            public sealed partial class {{model}};

            """;

    private static string Layout(string name) => $"""
        <UserControl xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                     xmlns:a="https://aioros.dev" a:Page.TitleTemplate="%s · {name}">
          <StackPanel>
            <a:Outlet />
          </StackPanel>
        </UserControl>

        """;

    private static string Message(string title, string text) => string.Create(CultureInfo.InvariantCulture, $"""
        <UserControl xmlns="https://github.com/avaloniaui" xmlns:a="https://aioros.dev" a:Page.Title="{title}">
          <StackPanel Spacing="16">
            <TextBlock Classes="h1" Text="{title}" />
            <TextBlock Text="{text}" />
          </StackPanel>
        </UserControl>

        """);
}
