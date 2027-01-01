using Avalonia;
using Avalonia.Media;
using SkiaSharp;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// The default font family Avalonia falls back to. Avalonia takes it from <see cref="FontManagerOptions.DefaultFamilyName"/>,
/// else from the platform's font manager (Skia's default typeface, fontconfig's default on Linux), else from the first
/// installed family, and throws "Default font family name can't be null or empty." on a host with no font at all, such as
/// the .NET container images (<c>FontManager.GetDefaultFontFamilyName</c>, read in Avalonia 12.2.1).
/// </summary>
public static class DefaultFonts
{
    /// <summary>Avalonia's bundled Inter, from <c>Avalonia.Fonts.Inter</c>.</summary>
    public const string Inter = "fonts:Inter#Inter";

    /// <summary>
    /// Registers the bundled Inter and keeps the platform's default family, so the web engine measures what a native window
    /// on the same host draws, falling back to Inter only on a host that offers no family, where Avalonia would refuse to
    /// start.
    /// </summary>
    public static AppBuilder WithInterFallback(this AppBuilder builder) =>
        builder.WithInterFont().With<FontManagerOptions>(static () => new FontManagerOptions { DefaultFamilyName = OffersNone() ? Inter : null });

    private static bool OffersNone() => OffersNone(SKTypeface.Default.FamilyName, SKFontManager.Default.GetFontFamilies());

    /// <summary>
    /// Whether Avalonia would find no default family: the platform names none and its first installed family has no name
    /// either, as Avalonia falls back to it; Skia's build without fontconfig lists one unnamed family on a host with no font.
    /// </summary>
    internal static bool OffersNone(string? platform, IReadOnlyList<string> families) =>
        string.IsNullOrEmpty(platform) && (families.Count == 0 || string.IsNullOrEmpty(families[0]));
}
