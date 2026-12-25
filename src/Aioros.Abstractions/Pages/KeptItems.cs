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
    /// <param name="create">Creates an instance for an item the list does not hold, or nothing when the type cannot be created.</param>
    /// <param name="items">The items in their order.</param>
    /// <returns>Whether the text is a list of at most <see cref="KeptValues.MaxItems"/> items whose every item could be restored.</returns>
    public static bool TryRead<T>(IEnumerable<T>? current, string? text, Func<T, string?>? key, Func<T, string?, bool> fill, Func<T>? create, out List<T> items)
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
            if (texts[index] is not { } posted)
            {
                items.Add(null!);
                continue;
            }

            if (!Held(held, keyed, index, posted, out var item, out var state))
            {
                return false;
            }

            item ??= create?.Invoke();
            if (item is null || !fill(item, state))
            {
                return false;
            }

            items.Add(item);
        }

        return true;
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
