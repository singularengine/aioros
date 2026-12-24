using Avalonia.Input;

namespace Aioros.Avalonia.Events;

/// <summary>
/// Avalonia's keys for a key the browser names: the physical key by its W3C code, which Avalonia's <see cref="PhysicalKey"/>
/// names after (<c>KeyA</c> is <c>A</c>), and the key by the text the browser gives it under the user's layout, a letter or a
/// digit as itself, any other key as the physical key stands on a QWERTY layout, as Avalonia's own platforms map it.
/// </summary>
internal static class WebKeys
{
    public static PhysicalKey Physical(string code)
    {
        var name = code.Length == 4 && code.StartsWith("Key", StringComparison.Ordinal) ? code[3..] : code;
        return name.Length > 0 && char.IsAsciiLetter(name[0]) && Enum.TryParse<PhysicalKey>(name, ignoreCase: false, out var physical) ? physical : PhysicalKey.None;
    }

    public static Key Key(PhysicalKey physical, string key) =>
        key.Length == 1 && char.IsAsciiLetter(key[0]) ? global::Avalonia.Input.Key.A + (char.ToUpperInvariant(key[0]) - 'A')
        : key.Length == 1 && char.IsAsciiDigit(key[0]) ? global::Avalonia.Input.Key.D0 + (key[0] - '0')
        : physical.ToQwertyKey();
}
