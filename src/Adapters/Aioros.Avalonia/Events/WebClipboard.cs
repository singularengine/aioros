using System.Runtime.CompilerServices;
using Avalonia.Input.Platform;

namespace Aioros.Avalonia.Events;

/// <summary>
/// The clipboard each post's code reaches through <c>TopLevel.Clipboard</c>: its own copy of the headless platform's
/// in-memory clipboard, which the locator hands the flow of that post alone (an <see cref="AsyncLocal{T}"/> the post's
/// handlers run in), so what one visitor's handler copies is read back for that post's answer, which hands the visitor's
/// browser the text to copy (ENGINE-782), and never for another's. Outside a post the platform's own clipboard answers.
/// Avalonia keeps the stub and its locator's registry internal and its clipboard interfaces closed to implementations,
/// so they are reached through compile-time bound accessors, which throw if Avalonia renames them.
/// </summary>
internal static class WebClipboard
{
    private const string Stub = "Avalonia.Headless.HeadlessClipboardImplStub, Avalonia.Headless";

    private const string Platform = "Avalonia.Input.Platform.Clipboard, Avalonia.Base";

    private static readonly AsyncLocal<Copy?> Current = new();

    /// <summary>Registers the clipboard, on Avalonia's thread once it is set up.</summary>
    public static void Register()
    {
        var registry = WebDrags.Registry(WebDrags.Locator(null));
        var platform = registry.GetValueOrDefault(typeof(IClipboard));
        registry[typeof(IClipboard)] = () => Current.Value is { } copy ? copy.Lend() : platform?.Invoke();
    }

    /// <summary>Gives the current flow a clipboard of its own, from which what it copies is read back.</summary>
    public static Copy Watch() => Current.Value = new Copy();

    /// <summary>One post's clipboard: the text left on it once the post ran, or nothing when it was never reached.</summary>
    public sealed class Copy
    {
        private IClipboard? _clipboard;

        internal IClipboard Lend() => _clipboard ??= (IClipboard)Wrap((IClipboardImpl)Create());

        public async Task<string?> TextAsync() => _clipboard is { } clipboard ? await clipboard.TryGetTextAsync() : null;

        [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
        [return: UnsafeAccessorType(Stub)]
        private static extern object Create();

        [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
        [return: UnsafeAccessorType(Platform)]
        private static extern object Wrap(IClipboardImpl implementation);
    }
}
