using System.Collections.Immutable;
using System.Text.Json;

namespace Aioros.Avalonia.Tests.Conformance;

/// <summary>A parent container a case puts its control in; <c>{child}</c> in its XAML is where the control goes.</summary>
internal sealed record MatrixParent(string Name, string Xaml);

/// <summary>A layout or look property the matrix sets, with the values it tries.</summary>
internal sealed record MatrixProperty(string Name, ImmutableArray<string> Values);

/// <summary>
/// A control of the matrix: its minimal instance (<c>{a}</c> where the case's attributes go, <c>{text}</c> its content,
/// <c>{id}</c> a name unique to the case), the height of its case's frame, the properties it takes, and how a control theme
/// sets a value on it: <c>based</c> on its type's theme, <c>plain</c> for a control with no template, <c>none</c> to leave
/// the theme source out; <c>themeKey</c> names the type whose theme it uses when it is not its own.
/// </summary>
internal sealed record MatrixControl(string Type, string Xaml, int Height, string Theme, string ThemeKey, ImmutableArray<string> Properties, ImmutableArray<string> Contents);

/// <summary>
/// The conformance matrix (<c>matrix.json</c>): the controls, the properties and their values, the value sources, the parent
/// containers, the widths and the contents every case is drawn from. A case sets each property it takes to one of its
/// values or leaves it unset, from one source; which combinations run is a covering array over those factors.
/// </summary>
internal sealed record Matrix(
    ImmutableArray<int> Widths,
    int QueryWidth,
    string Query,
    ImmutableArray<string> Sources,
    ImmutableDictionary<string, string> Contents,
    ImmutableArray<MatrixParent> Parents,
    ImmutableDictionary<string, MatrixProperty> Properties,
    ImmutableArray<MatrixControl> Controls)
{
    public static async Task<Matrix> LoadAsync(string path)
    {
        var root = JsonElement.Parse(await File.ReadAllTextAsync(path));
        var groups = root.GetProperty("groups").EnumerateObject().ToImmutableDictionary(static g => g.Name, static g => Strings(g.Value), StringComparer.Ordinal);
        var properties = root.GetProperty("properties").EnumerateArray()
            .Select(static p => new MatrixProperty(p.GetProperty("name").GetString()!, Strings(p.GetProperty("values"))))
            .ToImmutableDictionary(static p => p.Name, StringComparer.Ordinal);
        var contents = root.GetProperty("contents").EnumerateObject().ToImmutableDictionary(static c => c.Name, static c => c.Value.GetString()!, StringComparer.Ordinal);
        var controls = root.GetProperty("controls").EnumerateArray().Select(c => new MatrixControl(
            c.GetProperty("type").GetString()!,
            c.GetProperty("xaml").GetString()!,
            c.TryGetProperty("height", out var height) ? height.GetInt32() : 120,
            c.TryGetProperty("theme", out var theme) ? theme.GetString()! : "based",
            c.TryGetProperty("themeKey", out var key) ? key.GetString()! : c.GetProperty("type").GetString()!,
            [.. (c.TryGetProperty("groups", out var named) ? Strings(named) : []).SelectMany(group => groups[group])
                .Concat(c.TryGetProperty("properties", out var own) ? Strings(own) : []).Distinct(StringComparer.Ordinal)],
            c.TryGetProperty("contents", out var kinds) ? Strings(kinds) : [.. contents.Keys.Order(StringComparer.Ordinal).Reverse()])).ToImmutableArray();
        var unknown = controls.SelectMany(static c => c.Properties).Where(p => !properties.ContainsKey(p)).ToImmutableArray();
        if (!unknown.IsEmpty)
        {
            throw new InvalidDataException($"The matrix names properties it does not declare: {string.Join(", ", unknown)}.");
        }

        var query = root.GetProperty("query");
        return new Matrix(
            [.. root.GetProperty("widths").EnumerateArray().Select(static w => w.GetInt32())],
            query.GetProperty("width").GetInt32(),
            query.GetProperty("text").GetString()!,
            Strings(root.GetProperty("sources")),
            contents,
            [.. root.GetProperty("parents").EnumerateArray().Select(static p => new MatrixParent(p.GetProperty("name").GetString()!, p.GetProperty("xaml").GetString()!))],
            properties,
            controls);
    }

    /// <summary>The matrix next to the tests' assembly, as the build copies it.</summary>
    public static Task<Matrix> ShippedAsync() => LoadAsync(Path.Combine(AppContext.BaseDirectory, "Conformance", "matrix.json"));

    /// <summary>
    /// The cases of every control: a pairwise covering array over the control's factors (parent, width, content, source and
    /// each property it takes, unset or one of its values) for the full matrix, or strength one (every level of every factor
    /// in some case) for the subset CI runs.
    /// </summary>
    public ImmutableArray<ConformanceCase> Cases(bool full) => [.. Controls.SelectMany(control => CasesOf(control, full))];

    public IEnumerable<ConformanceCase> CasesOf(MatrixControl control, bool full)
    {
        ArgumentNullException.ThrowIfNull(control);
        var sources = Sources.Where(source => source != "theme" || control.Theme != "none").ToImmutableArray();
        var sizes = new List<int> { Parents.Length, Widths.Length, control.Contents.Length, sources.Length };
        sizes.AddRange(control.Properties.Select(p => Properties[p].Values.Length + 1));
        var rows = full ? CoveringArrays.Pairs(sizes) : CoveringArrays.Each(sizes);
        return rows.Select((row, index) => new ConformanceCase(
            $"{control.Type}-{(full ? "p" : "e")}{index:000}",
            control,
            Parents[row[0]],
            Widths[row[1]],
            control.Contents[row[2]],
            Contents[control.Contents[row[2]]],
            sources[row[3]],
            [.. control.Properties.Select((p, at) => (Property: p, Level: row[4 + at])).Where(static p => p.Level > 0).Select(p => new Assignment(p.Property, Properties[p.Property].Values[p.Level - 1]))],
            this));
    }

    /// <summary>
    /// Cases written out one by one (a past finding, a probe): each names a control of the matrix or gives its own XAML, a
    /// parent by name or its XAML, the width, the content, the source and the properties it sets.
    /// </summary>
    public async Task<ImmutableArray<ConformanceCase>> ExplicitAsync(string path) => Written(await File.ReadAllTextAsync(path));

    /// <summary>Cases written out one by one (a past finding, a minimized failure): a control, its parent, width, content, source and values.</summary>
    public ImmutableArray<ConformanceCase> Written(string json)
    {
        var root = JsonElement.Parse(json);
        return [.. root.EnumerateArray().Select(c =>
        {
            var type = c.GetProperty("control").GetString()!;
            var control = Controls.FirstOrDefault(m => m.Type == type) ?? new MatrixControl(type, string.Empty, 120, "plain", type, [], ["short"]);
            control = control with
            {
                Xaml = c.TryGetProperty("xaml", out var xaml) ? xaml.GetString()! : control.Xaml,
                Height = c.TryGetProperty("height", out var height) ? height.GetInt32() : control.Height,
            };
            var parent = c.GetProperty("parent").GetString()!;
            var content = c.TryGetProperty("content", out var kind) ? kind.GetString()! : "short";
            return new ConformanceCase(
                c.GetProperty("id").GetString()!,
                control,
                Parents.FirstOrDefault(p => p.Name == parent) ?? new MatrixParent("custom", parent),
                c.TryGetProperty("width", out var width) ? width.GetInt32() : Widths[0],
                content,
                Contents.GetValueOrDefault(content) ?? content,
                c.TryGetProperty("source", out var source) ? source.GetString()! : "local",
                [.. (c.TryGetProperty("sets", out var sets) ? Strings(sets) : []).Select(static s => new Assignment(s[..s.IndexOf('=')], s[(s.IndexOf('=') + 1)..]))],
                this);
        })];
    }

    private static ImmutableArray<string> Strings(JsonElement array) => [.. array.EnumerateArray().Select(static e => e.GetString()!)];
}
