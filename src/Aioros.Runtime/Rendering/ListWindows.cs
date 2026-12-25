using System.Collections;
using System.Collections.Immutable;
using System.Globalization;

namespace Aioros.Runtime.Rendering;

/// <summary>
/// The window of a virtualizing list's items a page writes, as Avalonia realizes only what its viewport shows and more
/// as it scrolls: a list of more than <see cref="First"/> items writes its first <see cref="Current"/> ones, then the
/// window it is written with in a hidden field (<see cref="Field"/>), so the visitor's next post is answered with the
/// same items, and a mark the framework's script watches (<c>data-aioros-more</c>): when the visitor scrolls near it,
/// the page posts with the window it asks for (<see cref="More"/>): the post is bound in the window the page was written
/// in, and answered in the larger one, which brings the next <see cref="First"/> items, as Phoenix LiveView's streams
/// add a page as <c>phx-viewport-bottom</c> is reached.
/// </summary>
public static class ListWindows
{
    /// <summary>The items a list is written with first; a list of no more than these is written whole, with no mark.</summary>
    public const int First = 100;

    /// <summary>The most items a post may ask a list to be written with.</summary>
    public const int Most = 100_000;

    /// <summary>The hidden field a windowed list's window travels in.</summary>
    public const string Field = "_win";

    /// <summary>The field a post asking for more of a list names the window it asks for in.</summary>
    public const string More = "_more";

    private static readonly AsyncLocal<ListWindow?> Asked = new();

    /// <summary>The window the current flow writes lists with: the one the visitor's page was written in, or <see cref="First"/>.</summary>
    public static int Current => Asked.Value?.Size ?? First;

    /// <summary>The window of the current flow's request, carried to the engine's thread with its job.</summary>
    public static ListWindow? Chosen
    {
        get => Asked.Value;
        set => Asked.Value = value;
    }

    /// <summary>Takes the window a post was written in and the one it asks for from its form, for the rest of the current flow, and leaves both fields out of the form.</summary>
    public static ImmutableDictionary<string, string> Use(ImmutableDictionary<string, string> form)
    {
        ArgumentNullException.ThrowIfNull(form);
        if (!form.ContainsKey(Field) && !form.ContainsKey(More))
        {
            return form;
        }

        Asked.Value = new ListWindow(Size(form, Field) ?? First, Size(form, More));
        return form.Remove(Field).Remove(More);
    }

    /// <summary>Uses a window of <paramref name="size"/> items for the rest of the current flow.</summary>
    public static void Use(int size) => Asked.Value = new ListWindow(Math.Clamp(size, First, Most), null);

    /// <summary>Writes the rest of the current flow in the window its post asked for, once the post is bound.</summary>
    public static void Grow() => Asked.Value?.Grow();

    private static int? Size(ImmutableDictionary<string, string> form, string field) =>
        form.TryGetValue(field, out var text) && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var size) ? Math.Clamp(size, First, Most) : null;

    /// <summary>How many of a list's <paramref name="count"/> items are written.</summary>
    public static int Written(int count) => count <= First ? count : Math.Min(count, Current);

    /// <summary>
    /// How many of a list's <paramref name="count"/> items are written when the item at <paramref name="selected"/> is
    /// scrolled into view, as Avalonia's data grid scrolls its current row into view: the window, grown by whole windows
    /// until it holds that item.
    /// </summary>
    public static int Reaching(int count, int selected) =>
        selected < Written(count) ? Written(count) : Math.Min(count, Math.Min(Most, ((selected / First) + 1) * First));

    /// <summary>What a windowed list of <paramref name="count"/> items writes after its items: nothing for a list written whole, else its window and, while items remain, the mark that asks for more.</summary>
    public static string Tail(int count) => Tail(count, Written(count));

    /// <summary>What a windowed list of <paramref name="count"/> items written up to <paramref name="written"/> writes after them (<see cref="Tail(int)"/>).</summary>
    public static string Tail(int count, int written)
    {
        var window = Math.Max(Current, written);
        return count <= First ? string.Empty
            : string.Create(CultureInfo.InvariantCulture, $"<input type=\"hidden\" name=\"{Field}\" value=\"{window}\">")
                + (count > window ? string.Create(CultureInfo.InvariantCulture, $"<div data-aioros-more=\"{Math.Min(window + First, Most)}\" aria-hidden=\"true\"></div>") : string.Empty);
    }

    /// <summary>The items of a list as one that can be counted and indexed.</summary>
    public static IList Listed(IEnumerable items) => items as IList ?? items.Cast<object?>().ToList();
}

/// <summary>The window a request's lists are written in, and the larger one its post asks for once it is bound.</summary>
public sealed class ListWindow(int size, int? asked)
{
    /// <summary>How many items of a long list are written.</summary>
    public int Size { get; private set; } = size;

    /// <summary>Takes the window the post asked for, when it asked for a larger one.</summary>
    public void Grow()
    {
        if (asked is { } more && more > Size)
        {
            Size = more;
        }
    }
}
