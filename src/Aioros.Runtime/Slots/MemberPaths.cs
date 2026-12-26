using System.Collections;
using System.Collections.Immutable;
using System.Globalization;
using Aioros.Runtime.Rendering;

namespace Aioros.Runtime.Slots;

/// <summary>
/// Getters and setters for member paths (<c>Owner.Name</c>, <c>^1.Delete</c> for the scope one level up,
/// <c>Items[1].Name</c> through an integer index of a list), each member read through the app's generated accessor for the
/// value's run-time type, or through the fallback when there is none; with <c>generated</c> false, through the fallback
/// only, to check that both read the same. An index reads a list's element through <see cref="IList"/>, or a read-only
/// list's through its <c>[n]</c> accessor; out of range, or on a value that is no list, it reads nothing, as Avalonia's
/// binding then gives no value.
/// </summary>
public sealed class MemberPaths(ISlotFallback? fallback, bool generated = true)
{
    private ImmutableDictionary<(Type Type, string Member), Func<object, object?>> _getters =
        ImmutableDictionary<(Type Type, string Member), Func<object, object?>>.Empty;

    private ImmutableDictionary<(Type Type, string Member), (Type Value, Action<object, object?> Set)> _setters =
        ImmutableDictionary<(Type Type, string Member), (Type Value, Action<object, object?> Set)>.Empty;

    public ISlotFallback? Fallback => fallback;

    public bool Generated => generated;

    public ValueGetter Getter(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (path.StartsWith('^'))
        {
            var dot = path.IndexOf('.', StringComparison.Ordinal);
            var depth = int.Parse(path.AsSpan(1, (dot < 0 ? path.Length : dot) - 1), CultureInfo.InvariantCulture);
            var rest = dot < 0 ? static scope => scope : Getter(path[(dot + 1)..]);
            return _ => rest(OuterScopes.At(depth));
        }

        if (path.Length == 0)
        {
            return static scope => scope;
        }

        if (ConvertedPaths.TryRead(path, out var convert))
        {
            return fallback?.Getter(convert, this) ?? Getter(convert.Path!);
        }

        if (LocalPaths.TryRead(path, out var local))
        {
            return Local(local);
        }

        if (ShownPaths.TryRead(path, out var inner, out var unreached, out var whenNull, out var format))
        {
            return Shown(Reaching(StreamedPaths.Inner(inner)), unreached, whenNull, format);
        }

        if (StreamedPaths.TryRead(path, out var streamed, out var unset))
        {
            return Silenced(streamed, unset);
        }

        return Walk([.. Steps(path).Select(name => new Member(this, name))]);
    }

    /// <summary>A path that ends on a stream (<see cref="StreamedPaths"/>), read as its stream's value, or the text for its silence while it gives none.</summary>
    private ValueGetter Silenced(string streamed, string unset)
    {
        var stream = Getter(streamed[..^1]);
        var current = new Member(this, Stream);
        return scope => StreamReads.Read(stream(scope), current.Read) is (true, var value) ? value : unset;
    }

    /// <summary>A text's value as its binding shows it (<see cref="ShownPaths"/>): the fallback where the path reaches no value, the null text where it reaches null, the formatted value otherwise.</summary>
    private static ValueGetter Shown(Func<object?, (bool Reached, object? Value)> read, string? unreached, string? whenNull, string? format) => scope =>
        read(scope) is not (true, var value) ? unreached
        : value is null && whenNull is not null ? whenNull
        : format is null ? value
        : string.Format(CultureInfo.CurrentCulture, format, value);

    /// <summary>The value at a path and whether the path reaches it: no member on the way is null, no index is past its list's end, no stream is silent.</summary>
    private Func<object?, (bool Reached, object? Value)> Reaching(string path)
    {
        if (path.StartsWith('^'))
        {
            var dot = path.IndexOf('.', StringComparison.Ordinal);
            var depth = int.Parse(path.AsSpan(1, (dot < 0 ? path.Length : dot) - 1), CultureInfo.InvariantCulture);
            var rest = dot < 0 ? static scope => (true, scope) : Reaching(path[(dot + 1)..]);
            return _ => rest(OuterScopes.At(depth));
        }

        if (LocalPaths.TryRead(path, out var local))
        {
            var read = Local(local);
            return scope => (true, read(scope));
        }

        Member[] members = path.Length == 0 ? [] : [.. Steps(path).Select(name => new Member(this, name))];
        return scope => Reach(members, scope);
    }

    private static (bool Reached, object? Value) Reach(Member[] members, object? scope)
    {
        var current = scope;
        foreach (var member in members)
        {
            if (current is null || !member.Reaches(current))
            {
                return (false, null);
            }

            (var given, current) = member.IsStream ? StreamReads.Read(current, member.Read) : (true, member.Read(current));
            if (!given)
            {
                return (false, null);
            }
        }

        return (true, current);
    }

    private static ValueGetter Walk(Member[] members) => scope =>
    {
        var current = scope;
        foreach (var member in members)
        {
            if (current is null)
            {
                return null;
            }

            current = member.IsStream ? StreamReads.Read(current, member.Read).Value : member.Read(current);
        }

        return current;
    };

    private static ValueGetter Local(LocalPath local) => _ => LocalValues.TryGet(local.Key, out var value) ? value : local.Initial;

    /// <summary>
    /// The steps a path reads, each a member or an index (<c>[1]</c>): <c>Items[1][0].Name</c> is <c>Items</c>,
    /// <c>[1]</c>, <c>[0]</c>, <c>Name</c>. A member read through Avalonia's stream operator (<c>Title^</c>) is the
    /// member, then <see cref="Stream"/> read on its value: an observable's latest value or a task's result.
    /// </summary>
    public static IEnumerable<string> Steps(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return StepsOf(ConvertedPaths.Inner(StreamedPaths.Inner(ShownPaths.Inner(path))));
    }

    private static IEnumerable<string> StepsOf(string path)
    {
        foreach (var segment in path.Split('.'))
        {
            var bracket = segment.IndexOf('[', StringComparison.Ordinal);
            var name = bracket < 0 ? segment : segment[..bracket];
            if (name.Length > 1 && name[^1] == '^')
            {
                yield return name[..^1];
                yield return Stream;
            }
            else if (name.Length > 0 || bracket < 0)
            {
                yield return name;
            }

            while (bracket >= 0)
            {
                var close = segment.IndexOf(']', bracket);
                yield return segment[bracket..(close + 1)];
                bracket = segment.IndexOf('[', close);
            }
        }
    }

    /// <summary>Whether a step is an integer index (<c>[1]</c>), and the index.</summary>
    public static bool IsIndex(string step, out int index)
    {
        ArgumentNullException.ThrowIfNull(step);
        index = -1;
        return step.Length > 2 && step[0] == '[' && step[^1] == ']'
            && int.TryParse(step.AsSpan(1, step.Length - 2), NumberStyles.None, CultureInfo.InvariantCulture, out index);
    }

    private static readonly Action<object?, object?> Ignored = static (_, _) => { };

    /// <summary>The member a path reads on a stream (an observable or a task) to get its current value.</summary>
    public const string Stream = "^";

    public Action<object?, object?> Setter(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        path = ShownPaths.Inner(path);
        if (ConvertedPaths.TryRead(path, out var convert))
        {
            return fallback?.Back(convert, this) ?? Ignored;
        }

        if (LocalPaths.TryRead(path, out var local))
        {
            return (_, value) =>
            {
                if (Convert(value, local.Type, out var converted))
                {
                    LocalValues.Set(local.Key, converted);
                }
            };
        }

        var (owner, member) = Last(path);
        if (IsIndex(member, out var index))
        {
            return (scope, value) =>
            {
                if (owner(scope) is IList { IsReadOnly: false } list && index < list.Count && Compatible(list[index], value))
                {
                    list[index] = value;
                }
            };
        }

        return (scope, value) =>
        {
            if (owner(scope) is not { } target)
            {
                return;
            }

            var setter = ImmutableInterlocked.GetOrAdd(ref _setters, (target.GetType(), member), FindSetter);
            if (Convert(value, setter.Value, out var converted))
            {
                setter.Set(target, converted);
            }
        };
    }

    /// <summary>The getter of what a path's last step is read on, and that step.</summary>
    private (ValueGetter Owner, string Member) Last(string path)
    {
        var bracket = path.EndsWith(']') ? path.LastIndexOf('[') : -1;
        var dot = path.LastIndexOf('.');
        var split = Math.Max(bracket, dot);
        var owner = split <= 0 ? static scope => scope : Getter(path[..split]);
        return (owner, path[(split == dot ? split + 1 : Math.Max(split, 0))..]);
    }

    /// <summary>Whether a value can take an element's place in a list: of the element's type, or null where the element is.</summary>
    private static bool Compatible(object? element, object? value) =>
        element is null || value is null ? element is null || !element.GetType().IsValueType : element.GetType().IsInstanceOfType(value);

    /// <summary>
    /// Looks up the generated setter a path would write through for this scope, noting it in the coverage as a write
    /// does, without writing.
    /// </summary>
    public void LookUpSetter(object? scope, string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (LocalPaths.TryRead(path, out _))
        {
            return;
        }

        var (owner, member) = Last(ConvertedPaths.Inner(ShownPaths.Inner(path)));
        if (generated && !member.StartsWith('^') && !member.StartsWith('[') && owner(scope) is { } target)
        {
            MemberAccessors.Setter(target.GetType(), member);
        }
    }

    /// <summary>The getter of one member of a type.</summary>
    public Func<object, object?> Lookup(Type type, string member) => ImmutableInterlocked.GetOrAdd(ref _getters, (type, member), FindGetter);

    private Func<object, object?> FindGetter((Type Type, string Member) key) =>
        (generated ? MemberAccessors.Getter(key.Type, key.Member) ?? Counted(key.Type, key.Member) : null)
        ?? fallback?.Getter(key.Type, key.Member)
        ?? throw new InvalidOperationException($"No generated getter for {key.Type.FullName}.{key.Member} and no fallback to read it.");

    /// <summary>
    /// The count of a collection the compiler made (the list a collection expression builds for an
    /// <c>IReadOnlyList&lt;T&gt;</c>, whose <c>Count</c> only its interfaces declare), read through <see cref="ICollection"/>
    /// as a compiled binding reads it through the interface the XAML declares, so no fallback is loaded for it.
    /// </summary>
    private static Func<object, object?>? Counted(Type type, string member) =>
        member == "Count" && Unspeakable(type) && typeof(ICollection).IsAssignableFrom(type) ? static target => ((ICollection)target).Count : null;

    /// <summary>Whether the compiler made the type (<c>&lt;&gt;z__ReadOnlyArray&lt;T&gt;</c>), which no source, XAML included, can name.</summary>
    public static bool Unspeakable(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.Name.StartsWith("<>", StringComparison.Ordinal);
    }

    private (Type Value, Action<object, object?> Set) FindSetter((Type Type, string Member) key) =>
        (generated ? MemberAccessors.Setter(key.Type, key.Member) : null)
        ?? fallback?.Setter(key.Type, key.Member)
        ?? throw new InvalidOperationException($"No generated setter for {key.Type.FullName}.{key.Member} and no fallback to write it.");

    private static bool Convert(object? value, Type type, out object? converted)
    {
        var underlying = Nullable.GetUnderlyingType(type);
        converted = value;
        if (value is null)
        {
            return !type.IsValueType || underlying is not null;
        }

        var target = underlying ?? type;
        if (target.IsInstanceOfType(value))
        {
            return true;
        }

        if (value is IConvertible && typeof(IConvertible).IsAssignableFrom(target))
        {
            converted = System.Convert.ChangeType(value is decimal number ? NumberRanges.Clamp(number, target) : value, target, CultureInfo.InvariantCulture);
            return true;
        }

        return false;
    }

    /// <summary>
    /// One member of a path, with the getter of the first type it was read on kept beside it, as a monomorphic inline
    /// cache: a binding reads the same type on every render, so it skips the shared lookup; another type looks it up.
    /// </summary>
    private sealed class Member(MemberPaths paths, string name)
    {
        private readonly int _index = IsIndex(name, out var index) ? index : -1;

        private Known? _first;

        /// <summary>Whether the step reads a stream's current value (<see cref="Stream"/>), which <see cref="StreamReads"/> reads.</summary>
        public bool IsStream { get; } = name == Stream;

        /// <summary>Whether the step reaches a value on the target: an index within its list, or any member.</summary>
        public bool Reaches(object target) => _index < 0 || target is not IList list || _index < list.Count;

        public object? Read(object target)
        {
            if (_index >= 0 && target is IList list)
            {
                return _index < list.Count ? list[_index] : null;
            }

            var type = target.GetType();
            var first = Volatile.Read(ref _first);
            if (first?.Type == type)
            {
                return first.Get(target);
            }

            var get = paths.Lookup(type, name);
            if (first is null)
            {
                Volatile.Write(ref _first, new Known(type, get));
            }

            return get(target);
        }
    }

    private sealed record Known(Type Type, Func<object, object?> Get);
}
