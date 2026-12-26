namespace Aioros.Runtime.Rendering;

/// <summary>
/// The key a page is rendered and cached under when the app's XAML uses Avalonia's <c>OnFormFactor</c>: its theme, then
/// the visitor's form factor after a dot (<c>light.mobile</c>, <c>dark.tv</c>), the theme alone for a desktop, so an app
/// that never asks keeps one plan per theme.
/// </summary>
public static class FormFactorKeys
{
    public const string Mobile = "mobile";

    public const string TV = "tv";

    /// <summary>The key of a theme for a form factor, the theme itself for a desktop (<paramref name="factor"/> null).</summary>
    public static string With(string theme, string? factor) => string.IsNullOrEmpty(factor) ? theme : theme + "." + factor;

    /// <summary>The theme of a key.</summary>
    public static string Theme(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return key.IndexOf('.', StringComparison.Ordinal) is var dot and >= 0 ? key[..dot] : key;
    }

    /// <summary>The form factor of a key, <see cref="Mobile"/> or <see cref="TV"/>, or null for a desktop.</summary>
    public static string? Factor(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return key.IndexOf('.', StringComparison.Ordinal) is var dot and >= 0 ? key[(dot + 1)..] : null;
    }
}
