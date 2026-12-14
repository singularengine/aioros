using System.Collections.Immutable;
using System.Text.RegularExpressions;

namespace Aioros.Mcp.Scaffolding;

/// <summary>
/// The files a server function starts from, in the places the client and server conventions give them: its contract in
/// <c>Models</c>, its implementation, guarded by <c>[Authorize]</c>, under <c>Server/</c>, and its registration in
/// <c>Server(WebApplicationBuilder builder)</c> of <c>Program.Server.cs</c>, created or edited.
/// </summary>
public static partial class FunctionScaffold
{
    public const string ProgramServer = "Program.Server.cs";

    /// <summary>The name's identifier, its first letter upper case, or null when it is not a C# identifier.</summary>
    public static string? Name(string? name) =>
        name is not null && Identifier().IsMatch(name) ? char.ToUpperInvariant(name[0]) + name[1..] : null;

    /// <summary>The contract and the implementation to write, relative to the app's folder.</summary>
    public static ImmutableArray<(string Source, string Text)> Files(McpApp app, string name)
    {
        ArgumentNullException.ThrowIfNull(app);
        return [("Models/I" + name + "Functions.cs", Contract(app, name)), ("Server/" + name + "Functions.cs", Implementation(app, name))];
    }

    /// <summary>The line that registers the function.</summary>
    public static string Registration(string name, string builder = "builder") =>
        $"{builder}.AddServerFunction<I{name}Functions, {name}Functions>(\"{char.ToLowerInvariant(name[0]) + name[1..]}\");";

    /// <summary><c>Program.Server.cs</c> with the function registered: created when <paramref name="existing"/> is null, edited otherwise; null when it has no block-bodied <c>Server(WebApplicationBuilder builder)</c>.</summary>
    public static string? Program(McpApp app, string name, string? existing)
    {
        ArgumentNullException.ThrowIfNull(app);
        var usings = new[] { $"using {app.Namespace}.Models;", $"using {app.Namespace}.Server;" };
        if (existing is null)
        {
            return string.Join('\n', usings) + $$"""


                static partial class AiorosApplication
                {
                    static partial void Server(WebApplicationBuilder builder)
                    {
                        {{Registration(name)}}
                    }
                }

                """;
        }

        if (ServerMethod().Match(existing) is not { Success: true } method)
        {
            return null;
        }

        var newline = existing.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var indent = method.Groups["indent"].Value + "    ";
        var text = existing.Insert(method.Index + method.Length, newline + indent + Registration(name, method.Groups["builder"].Value));
        var lines = text.Split('\n').Select(static line => line.Trim()).ToHashSet(StringComparer.Ordinal);
        var missing = usings.Where(line => !lines.Contains(line)).ToList();
        if (missing.Count == 0)
        {
            return text;
        }

        var last = UsingLine().Matches(text).LastOrDefault();
        var at = last is null ? 0 : last.Index + last.Length + newline.Length;
        return text.Insert(Math.Min(at, text.Length), string.Concat(missing.Select(line => line + newline)) + (last is null ? newline : string.Empty));
    }

    private static string Contract(McpApp app, string name) => $$"""
        namespace {{app.Namespace}}.Models;

        public interface I{{name}}Functions
        {
            Task<int> CountAsync();
        }

        """;

    private static string Implementation(McpApp app, string name) => $$"""
        using {{app.Namespace}}.Models;
        using Microsoft.AspNetCore.Authorization;

        namespace {{app.Namespace}}.Server;

        [Authorize]
        public sealed class {{name}}Functions : I{{name}}Functions
        {
            public Task<int> CountAsync() => Task.FromResult(0);
        }

        """;

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex Identifier();

    [GeneratedRegex(@"^(?<indent>[ \t]*)static\s+partial\s+void\s+Server\s*\(\s*WebApplicationBuilder\s+(?<builder>\w+)\s*\)\s*\{", RegexOptions.Multiline)]
    private static partial Regex ServerMethod();

    [GeneratedRegex(@"^using\s+[^;\r\n]+;[ \t]*$", RegexOptions.Multiline)]
    private static partial Regex UsingLine();
}
