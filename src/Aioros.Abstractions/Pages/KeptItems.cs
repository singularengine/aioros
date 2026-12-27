using System.Collections.Immutable;

namespace Aioros.Pages;

/// <summary>
/// The text of a list of view models a page carries across posts, and how it is restored into the list a model holds,
/// as the generator's code writes and reads it: each item's state as its text, after its key when the list's items have
/// one (<c>a:Web.ItemKey</c>, or an <c>Id</c>). An item is restored into the instance the list already holds with its key,
/// or at its place when the items have none, so the instances a page's code and its other members refer to stay the same
/// objects, as they do on the desktop; a new instance is created only for an item the list does not hold.
/// </summary>
public static class KeptItems
{
    private const char HeldMark = '@';

    private const int Deepest = 64;

    /// <summary>The text of a list of items: a JSON array of their texts, each after its key when <paramref name="key"/> is given.</summary>
    /// <typeparam name="T">The items' type.</typeparam>
    /// <param name="items">The items, or nothing.</param>
    /// <param name="key">The text of an item's key, or nothing when the items have none.</param>
    /// <param name="text">The text of an item's state.</param>
    /// <returns>The list's text, or <see langword="null"/> for no list.</returns>
    public static string? Join<T>(IEnumerable<T>? items, Func<T, string?>? key, Func<T, string?> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return items is null
            ? null
            : KeptValues.Join(items.Select(item => item is null ? null : key is null ? text(item) : KeptValues.Join([key(item), text(item)])));
    }

    /// <summary>
    /// Reads the items of a list written by <see cref="Join{T}"/> into the instances <paramref name="current"/> holds: the
    /// one with the item's key, or the one at its place when there is no key, each filled with its state; a new one,
    /// from <paramref name="create"/>, for an item it does not hold.
    /// </summary>
    /// <typeparam name="T">The items' type.</typeparam>
    /// <param name="current">The list the model holds now, or nothing.</param>
    /// <param name="text">The list's text.</param>
    /// <param name="key">The text of an item's key, or nothing when the items have none.</param>
    /// <param name="fill">Writes an item's state from its text into an instance, or returns <see langword="false"/> when the text is not one.</param>
    /// <param name="create">Creates an instance from its text for an item the list does not hold, or nothing when the type cannot be created.</param>
    /// <param name="items">The items in their order.</param>
    /// <returns>Whether the text is a list of at most <see cref="KeptValues.MaxItems"/> items whose every item could be restored.</returns>
    public static bool TryRead<T>(IEnumerable<T>? current, string? text, Func<T, string?>? key, Func<T, string?, bool> fill, Func<string?, T?>? create, out List<T> items)
        where T : class => Read(current, text, null, key, fill, create, out items);

    /// <summary>
    /// The text of a list whose items the model's other lists hold, such as a box of a shop's produce or a team's starters
    /// among its squad: each item as its place in the first of <paramref name="sources"/> that holds that very instance,
    /// or, for one none of them holds, its state as <see cref="Join{T}"/> writes it.
    /// </summary>
    /// <typeparam name="T">The items' type.</typeparam>
    /// <param name="items">The items, or nothing.</param>
    /// <param name="sources">The lists the model builds that hold the items, in a fixed order.</param>
    /// <param name="key">The text of an item's key, or nothing when the items have none.</param>
    /// <param name="text">The text of an item's state.</param>
    /// <returns>The list's text, or <see langword="null"/> for no list.</returns>
    public static string? JoinHeld<T>(IEnumerable<T>? items, IReadOnlyList<IEnumerable<T>?> sources, Func<T, string?>? key, Func<T, string?> text)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(text);
        return items is null
            ? null
            : KeptValues.Join(items.Select(item => item is null ? null : Place(sources, item) ?? (key is null ? text(item) : KeptValues.Join([key(item), text(item)]))));
    }

    /// <summary>
    /// Reads a list written by <see cref="JoinHeld{T}"/>: an item named by its place is that very instance of the source
    /// list, whose state that list carries; any other is restored as <see cref="TryRead{T}"/> restores it.
    /// </summary>
    /// <typeparam name="T">The items' type.</typeparam>
    /// <param name="current">The list the model holds now, or nothing.</param>
    /// <param name="text">The list's text.</param>
    /// <param name="sources">The lists the model builds that hold the items, in the order the text was written with.</param>
    /// <param name="key">The text of an item's key, or nothing when the items have none.</param>
    /// <param name="fill">Writes an item's state from its text into an instance, or returns <see langword="false"/> when the text is not one.</param>
    /// <param name="create">Creates an instance from its text for an item no list holds, or nothing when the type cannot be created.</param>
    /// <param name="items">The items in their order.</param>
    /// <returns>Whether every item is one a source holds at its place or could be restored.</returns>
    public static bool TryReadHeld<T>(IEnumerable<T>? current, string? text, IReadOnlyList<IEnumerable<T>?> sources, Func<T, string?>? key, Func<T, string?, bool> fill, Func<string?, T?>? create, out List<T> items)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(sources);
        return Read(current, text, sources, key, fill, create, out items);
    }

    /// <summary>
    /// The nodes of a tree in the order a tree view shows them expanded, each before its children: what a selection
    /// among a tree's nodes refers to by place, as the nodes the model builds stand in that order on every post.
    /// </summary>
    /// <typeparam name="T">The nodes' type.</typeparam>
    /// <param name="roots">The tree's top nodes, or nothing.</param>
    /// <param name="children">A node's children, or nothing for a leaf.</param>
    /// <returns>Every node once, depth first, never past 64 levels.</returns>
    public static IEnumerable<T>? Walk<T>(IEnumerable<T>? roots, Func<T, IEnumerable<T>?> children)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(children);
        return roots is null ? null : Nodes(roots, children);
    }

    private static IEnumerable<T> Nodes<T>(IEnumerable<T> roots, Func<T, IEnumerable<T>?> children)
        where T : class
    {
        var seen = new HashSet<T>(ReferenceEqualityComparer.Instance);
        var stack = new Stack<(IEnumerator<T> Nodes, int Depth)>();
        stack.Push((roots.GetEnumerator(), 0));
        while (stack.Count > 0)
        {
            var (nodes, depth) = stack.Peek();
            if (!nodes.MoveNext())
            {
                nodes.Dispose();
                stack.Pop();
                continue;
            }

            if (nodes.Current is not { } node || !seen.Add(node))
            {
                continue;
            }

            yield return node;
            if (depth < Deepest && children(node) is { } inner)
            {
                stack.Push((inner.GetEnumerator(), depth + 1));
            }
        }
    }

    private static string? Place<T>(IReadOnlyList<IEnumerable<T>?> sources, T item)
        where T : class
    {
        for (var source = 0; source < sources.Count; source++)
        {
            if (Refer(sources[source], item, null) is { } place)
            {
                return HeldMark + KeptValues.Format(source) + "." + place;
            }
        }

        return null;
    }

    private static bool Placed<T>(IReadOnlyList<IEnumerable<T>?> sources, string posted, out T? item)
        where T : class
    {
        item = null;
        var dot = posted.IndexOf('.', StringComparison.Ordinal);
        return dot > 1 && KeptValues.TryValue<int>(posted[1..dot], out var source) && source >= 0 && source < sources.Count
            && TryFind(sources[source], posted[(dot + 1)..], null, out item) && item is not null;
    }

    private static bool Read<T>(IEnumerable<T>? current, string? text, IReadOnlyList<IEnumerable<T>?>? sources, Func<T, string?>? key, Func<T, string?, bool> fill, Func<string?, T?>? create, out List<T> items)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(fill);
        items = [];
        if (!KeptValues.TrySplit(text, out var texts))
        {
            return false;
        }

        var held = current?.ToList() ?? [];
        var keyed = key is null ? null : Keyed(held, key);
        for (var index = 0; index < texts.Length; index++)
        {
            if (!Item(texts[index], index, (held, keyed), sources, fill, create, out var item))
            {
                return false;
            }

            items.Add(item!);
        }

        return true;
    }

    /// <summary>The instance an item's text names: none for no item, the source's at its place, or one the list holds or creates, filled with its state.</summary>
    private static bool Item<T>(string? posted, int index, (List<T> All, Dictionary<string, Queue<T>>? Keyed) held, IReadOnlyList<IEnumerable<T>?>? sources, Func<T, string?, bool> fill, Func<string?, T?>? create, out T? item)
        where T : class
    {
        item = null;
        if (posted is null)
        {
            return true;
        }

        if (sources is not null && posted.StartsWith(HeldMark))
        {
            return Placed(sources, posted, out item);
        }

        if (!Held(held.All, held.Keyed, index, posted, out item, out var state))
        {
            return false;
        }

        item ??= create?.Invoke(state);
        return item is not null && fill(item, state);
    }

    /// <summary>
    /// Reads the items of a list written by <see cref="Join{T}"/> through <paramref name="rebuild"/>, given the instance
    /// <paramref name="current"/> holds with the item's key, or at its place when there is no key, or nothing: a record
    /// built again from it, keeping what it holds that is not state (a command), or a view model of the type the text
    /// names, the same instance when it is of that type.
    /// </summary>
    /// <typeparam name="T">The items' type.</typeparam>
    /// <param name="current">The list the model holds now, or nothing.</param>
    /// <param name="text">The list's text.</param>
    /// <param name="key">The text of an item's key, or nothing when the items have none.</param>
    /// <param name="rebuild">Builds an item from the instance held for it and its text, or returns <see langword="false"/> when it cannot.</param>
    /// <param name="items">The items in their order.</param>
    /// <returns>Whether the text is a list of at most <see cref="KeptValues.MaxItems"/> items whose every item could be built.</returns>
    public static bool TryRebuild<T>(IEnumerable<T>? current, string? text, Func<T, string?>? key, KeptRebuild<T> rebuild, out List<T> items)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(rebuild);
        items = [];
        if (!KeptValues.TrySplit(text, out var texts))
        {
            return false;
        }

        var held = current?.ToList() ?? [];
        var keyed = key is null ? null : Keyed(held, key);
        for (var index = 0; index < texts.Length; index++)
        {
            if (texts[index] is not { } posted)
            {
                items.Add(null!);
                continue;
            }

            if (!Held(held, keyed, index, posted, out var item, out var state) || !rebuild(item, state, out var built) || built is null)
            {
                return false;
            }

            items.Add(built);
        }

        return true;
    }

    /// <summary>The instance an item's text is restored into, by its key or its place, and the text of its state; <see langword="false"/> when a keyed item's text is not a key and a state.</summary>
    private static bool Held<T>(List<T> held, Dictionary<string, Queue<T>>? keyed, int index, string posted, out T? item, out string? state)
        where T : class
    {
        state = posted;
        item = null;
        if (keyed is null)
        {
            item = index < held.Count ? held[index] : null;
            return true;
        }

        if (!KeptValues.TrySplit(posted, out var pair) || pair.Length != 2)
        {
            return false;
        }

        state = pair[1];
        item = pair[0] is { } named && keyed.TryGetValue(named, out var same) && same.Count > 0 ? same.Dequeue() : null;
        return true;
    }

    /// <summary>Puts <paramref name="items"/> in <paramref name="target"/>, the list a model holds, unless it holds those very instances in that order already.</summary>
    /// <typeparam name="T">The items' type.</typeparam>
    /// <param name="target">The list.</param>
    /// <param name="items">Its items.</param>
    public static void Refill<T>(ICollection<T> target, IReadOnlyList<T> items)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(items);
        if (target.Count == items.Count && target.Zip(items).All(static pair => ReferenceEquals(pair.First, pair.Second) || Equals(pair.First, pair.Second)))
        {
            return;
        }

        target.Clear();
        foreach (var item in items)
        {
            target.Add(item);
        }
    }

    /// <summary>Refills a stack in place with <paramref name="items"/>, listed from its top as it enumerates them, so it pops them in that order (GENERATOR-693).</summary>
    /// <typeparam name="T">The items' type.</typeparam>
    /// <param name="target">The stack.</param>
    /// <param name="items">Its items, from the top.</param>
    public static void Refill<T>(Stack<T> target, IReadOnlyList<T> items)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(items);
        target.Clear();
        for (var index = items.Count - 1; index >= 0; index--)
        {
            target.Push(items[index]);
        }
    }

    /// <summary>Refills a queue in place with <paramref name="items"/>, listed from its front, so it dequeues them in that order (GENERATOR-693).</summary>
    /// <typeparam name="T">The items' type.</typeparam>
    /// <param name="target">The queue.</param>
    /// <param name="items">Its items, from the front.</param>
    public static void Refill<T>(Queue<T> target, IReadOnlyList<T> items)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(items);
        target.Clear();
        foreach (var item in items)
        {
            target.Enqueue(item);
        }
    }

    /// <summary>
    /// The text of an item a value holds (a tuple's field): its place in the first of <paramref name="sources"/> that holds
    /// that very instance, as <see cref="JoinHeld{T}"/> writes it, or its own text for one none of them holds (GENERATOR-694).
    /// </summary>
    /// <typeparam name="T">The item's type.</typeparam>
    /// <param name="sources">The lists the model builds that hold such items, in a fixed order.</param>
    /// <param name="item">The item, or nothing.</param>
    /// <param name="text">The text of an item's state.</param>
    /// <returns>The item's text, or <see langword="null"/> for no item.</returns>
    public static string? Hold<T>(IReadOnlyList<IEnumerable<T>?> sources, T? item, Func<T, string?> text)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(text);
        return item is null ? null : Place(sources, item) ?? text(item);
    }

    /// <summary>Reads an item written by <see cref="Hold{T}"/>: the very instance a source holds at its place, or one built from its own text.</summary>
    /// <typeparam name="T">The item's type.</typeparam>
    /// <param name="sources">The lists the model builds that hold such items, in the order the text was written with.</param>
    /// <param name="text">The item's text.</param>
    /// <param name="parse">Builds an item from its own text, or returns <see langword="false"/> when the text is not one.</param>
    /// <param name="item">The item.</param>
    /// <returns>Whether the text names a place a source has, or is an item's own text.</returns>
    public static bool TryHold<T>(IReadOnlyList<IEnumerable<T>?> sources, string? text, KeptParse<T?> parse, out T? item)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(parse);
        item = null;
        return text is null || (text.StartsWith(HeldMark) ? Placed(sources, text, out item) : parse(text, out item) && item is not null);
    }

    /// <summary>The text of the item a member refers to among a list's items: its key, or its place; nothing when it refers to none of them.</summary>
    /// <typeparam name="T">The items' type.</typeparam>
    /// <param name="items">The list.</param>
    /// <param name="item">The item referred to.</param>
    /// <param name="key">The text of an item's key, or nothing when the items have none.</param>
    /// <returns>The reference's text, or <see langword="null"/> for no item, or one the list does not hold.</returns>
    public static string? Refer<T>(IEnumerable<T>? items, T? item, Func<T, string?>? key)
        where T : class
    {
        if (items is null || item is null)
        {
            return null;
        }

        var index = 0;
        foreach (var held in items)
        {
            if (ReferenceEquals(held, item))
            {
                return key is null ? KeptValues.Format(index) : "k" + key(held);
            }

            index++;
        }

        return null;
    }

    /// <summary>Reads a reference written by <see cref="Refer{T}"/> back into the item of the list it names.</summary>
    /// <typeparam name="T">The items' type.</typeparam>
    /// <param name="items">The list.</param>
    /// <param name="text">The reference's text.</param>
    /// <param name="key">The text of an item's key, or nothing when the items have none.</param>
    /// <param name="item">The item, or nothing for no reference.</param>
    /// <returns>Whether the text names no item or one the list holds.</returns>
    public static bool TryFind<T>(IEnumerable<T>? items, string? text, Func<T, string?>? key, out T? item)
        where T : class
    {
        item = null;
        if (text is null)
        {
            return true;
        }

        if (items is null)
        {
            return false;
        }

        if (key is not null)
        {
            item = text.StartsWith('k') ? items.FirstOrDefault(held => held is not null && key(held) == text[1..]) : null;
            return item is not null;
        }

        if (!KeptValues.TryValue<int>(text, out var index) || index < 0)
        {
            return false;
        }

        item = items.Skip(index).FirstOrDefault();
        return item is not null;
    }

    /// <summary>The text of a dictionary: a JSON array of its keys' and values' texts, one after the other.</summary>
    /// <typeparam name="TKey">The keys' type.</typeparam>
    /// <typeparam name="TValue">The values' type.</typeparam>
    /// <param name="entries">The dictionary, or nothing.</param>
    /// <param name="key">The text of a key.</param>
    /// <param name="value">The text of a value.</param>
    /// <returns>The dictionary's text, or <see langword="null"/> for no dictionary.</returns>
    public static string? JoinEntries<TKey, TValue>(IEnumerable<KeyValuePair<TKey, TValue>>? entries, Func<TKey, string?> key, Func<TValue, string?> value)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        return entries is null ? null : KeptValues.Join(entries.SelectMany(entry => new[] { key(entry.Key), value(entry.Value) }));
    }

    /// <summary>Reads the entries of a dictionary written by <see cref="JoinEntries{TKey, TValue}"/>, refusing a key twice.</summary>
    /// <typeparam name="TKey">The keys' type.</typeparam>
    /// <typeparam name="TValue">The values' type.</typeparam>
    /// <param name="text">The dictionary's text.</param>
    /// <param name="key">Reads a key.</param>
    /// <param name="value">Reads a value.</param>
    /// <param name="entries">The entries.</param>
    /// <returns>Whether the text is a dictionary of at most half <see cref="KeptValues.MaxItems"/> entries whose keys and values all parse.</returns>
    public static bool TryEntries<TKey, TValue>(string? text, KeptParse<TKey> key, KeptParse<TValue> value, out Dictionary<TKey, TValue> entries)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        entries = [];
        if (!KeptValues.TrySplit(text, out var texts) || texts.Length % 2 != 0)
        {
            return false;
        }

        for (var index = 0; index < texts.Length; index += 2)
        {
            if (!key(texts[index], out var read) || read is null || !value(texts[index + 1], out var held) || !entries.TryAdd(read, held))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Reads the items of a list of values written by <see cref="KeptValues.Join"/>.</summary>
    /// <typeparam name="T">The items' type.</typeparam>
    /// <param name="text">The list's text.</param>
    /// <param name="item">Reads an item.</param>
    /// <param name="items">The items.</param>
    /// <returns>Whether the text is a list of at most <see cref="KeptValues.MaxItems"/> items that all parse.</returns>
    public static bool TryValues<T>(string? text, KeptParse<T> item, out ImmutableArray<T> items)
    {
        ArgumentNullException.ThrowIfNull(item);
        items = [];
        if (!KeptValues.TrySplit(text, out var texts))
        {
            return false;
        }

        var read = ImmutableArray.CreateBuilder<T>(texts.Length);
        foreach (var posted in texts)
        {
            if (!item(posted, out var value))
            {
                return false;
            }

            read.Add(value);
        }

        items = read.MoveToImmutable();
        return true;
    }

    private static Dictionary<string, Queue<T>> Keyed<T>(List<T> held, Func<T, string?> key)
    {
        var keyed = new Dictionary<string, Queue<T>>(StringComparer.Ordinal);
        foreach (var item in held)
        {
            if (item is not null && key(item) is { } named)
            {
                if (!keyed.TryGetValue(named, out var same))
                {
                    keyed[named] = same = new Queue<T>();
                }

                same.Enqueue(item);
            }
        }

        return keyed;
    }
}

/// <summary>Reads a value a page carries from its text, or returns <see langword="false"/> when the text is not one of its type's values.</summary>
/// <typeparam name="T">The value's type.</typeparam>
/// <param name="text">The text.</param>
/// <param name="value">The value.</param>
/// <returns>Whether the text is one of the type's values.</returns>
public delegate bool KeptParse<T>(string? text, out T value);

/// <summary>Builds a value a page carries from the value the model holds for it and its text, or returns <see langword="false"/> when it cannot.</summary>
/// <typeparam name="T">The value's type.</typeparam>
/// <param name="current">The value the model holds for it now, or nothing.</param>
/// <param name="text">The text.</param>
/// <param name="value">The value.</param>
/// <returns>Whether the value could be built.</returns>
public delegate bool KeptRebuild<T>(T? current, string? text, out T value);
