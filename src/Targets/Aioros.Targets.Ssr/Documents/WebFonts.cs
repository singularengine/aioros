using System.Collections.Frozen;

namespace Aioros.Targets.Ssr.Documents;

public static class WebFonts
{
    private const string Latin = "U+0000-00FF, U+0131, U+0152-0153, U+02BB-02BC, U+02C6, U+02DA, U+02DC, U+0304, U+0308, U+0329, U+2000-206F, U+20AC, U+2122, U+2191, U+2193, U+2212, U+2215, U+FEFF, U+FFFD";
    private const string LatinExtended = "U+0100-02BA, U+02BD-02C5, U+02C7-02CC, U+02CE-02D7, U+02DD-02FF, U+0304, U+0308, U+0329, U+1D00-1DBF, U+1E00-1E9F, U+1EF2-1EFF, U+2020, U+20A0-20AB, U+20AD-20C4, U+2113, U+2C60-2C7F, U+A720-A7FF";

    private const string Symbols = "U+2190, U+2192, U+2194-2199, U+21A9-21AA, U+21B0-21B1, U+21B3-21B5, U+21BA-21BB, U+21D0, U+21D2, U+21D4, U+21DE-21DF, U+21E4-21E5, U+21E7, U+21EA, U+2202, U+2205-2206, U+220F, U+2211, U+221A, U+221E, U+222B, U+2248, U+2260, U+2264-2265, U+2303, U+2305, U+2318, U+2325-2327, U+232B, U+2380, U+2387, U+238B, U+23CE-23CF, U+2423, U+2460-2468, U+24B6-24CF, U+24EA, U+25A0-25A2, U+25AA, U+25B2-25B3, U+25B6-25B7, U+25BA-25BD, U+25C0-25C1, U+25C4-25C7, U+25CA-25CB, U+25CF, U+25E6, U+25EF, U+2600, U+2605-2606, U+263C, U+2661, U+2665, U+26A0, U+2713, U+2717, U+2756, U+2764, U+2780-2788, U+27EF, U+27F5-27FA, U+2B06, U+2B12-2B13, U+2B1C, U+2DFF, U+2E18, U+A69F, U+A92E";

    private static readonly (string Name, int Weight)[] Weights = [("Thin", 100), ("Light", 300), ("Regular", 400), ("Medium", 500), ("SemiBold", 600), ("Bold", 700)];

    private static readonly FrozenDictionary<string, (int Weight, string Range)> Files = Weights
        .SelectMany(weight => new[] { ($"Inter-{weight.Name}-latin-ext.woff2", (weight.Weight, LatinExtended)), ($"Inter-{weight.Name}-latin.woff2", (weight.Weight, Latin)), ($"Inter-{weight.Name}-symbols.woff2", (weight.Weight, Symbols)) })
        .ToFrozenDictionary(file => file.Item1, file => file.Item2, StringComparer.Ordinal);

    public static string Css(string path) =>
        string.Concat(Files.OrderBy(file => file.Value.Weight).ThenBy(file => file.Key, StringComparer.Ordinal).Select(file =>
            $"@font-face{{font-family:Inter;src:url({path}/{file.Key}) format('woff2');font-weight:{file.Value.Weight};font-display:swap;unicode-range:{file.Value.Range}}}\n"))
        + "body{font-family:Inter,system-ui,-apple-system,\"Segoe UI\",Roboto,sans-serif}\n";

    public static async ValueTask<byte[]?> ReadAsync(string name, CancellationToken cancellationToken)
    {
        if (!Files.ContainsKey(name) || typeof(WebFonts).Assembly.GetManifestResourceStream($"Aioros.Targets.Ssr.Fonts.{name}") is not { } stream)
        {
            return null;
        }

        await using (stream)
        {
            using var bytes = new MemoryStream();
            await stream.CopyToAsync(bytes, cancellationToken);
            return bytes.ToArray();
        }
    }
}
