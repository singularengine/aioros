using System.Collections;
using System.Collections.Immutable;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Aioros.Runtime.Rendering;

/// <summary>
/// The lists a post's code replaced under the data grids showing them: Avalonia's <c>DataGrid</c> builds a new collection
/// view, with no sort, when its <c>ItemsSource</c> binding gives it another list (its model raised the property and the
/// property gave another instance), and keeps its sort while the list it shows changes in place, so the web's grid drops
/// the sort its visitor chose in the answer to a post that replaced its list (ITEMS-380). The plan notes each list a render
/// reads before the post's code runs, with the change notifications of its owner, and answers, after it ran, whether the
/// owner raised the property and the property gives another list; the engine marks the grids whose list Avalonia replaced.
/// It follows as well the <c>Reset</c> each list raises during the post, after which Avalonia's view sorts the list as it then
/// is and places every item added later by its own rule (ITEMS-387).
/// </summary>
public sealed class ReplacedLists : IDisposable
{
    private ImmutableDictionary<object, ImmutableDictionary<string, Seen>> _seen = ImmutableDictionary.Create<object, ImmutableDictionary<string, Seen>>(ReferenceEqualityComparer.Instance);
    private ImmutableHashSet<object> _marked = ImmutableHashSet.Create<object>(ReferenceEqualityComparer.Instance);
    private ImmutableDictionary<object, Resets> _followed = ImmutableDictionary.Create<object, Resets>(ReferenceEqualityComparer.Instance);
    private bool _ran;

    /// <summary>The lists of the current flow's post, none outside a post.</summary>
    public static ReplacedLists? Current => PostClock.Current?.Lists;

    /// <summary>Notes that the post's code runs now: what a render reads from here on is the answer's.</summary>
    public void Run() => Volatile.Write(ref _ran, true);

    /// <summary>Notes that a planned post's code runs now, the lists the plan marks followed first by a render of its body (<see cref="RenderPlan.FollowsLists"/>).</summary>
    public void Run(RenderPlan plan, ImmutableArray<object?> models)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.FollowsLists)
        {
            plan.RenderBody(new System.Buffers.ArrayBufferWriter<byte>(), models);
        }

        Run();
    }

    /// <summary>Marks a control whose list the post replaced, as the engine saw it.</summary>
    public void Mark(object control) => ImmutableInterlocked.Update(ref _marked, static (marked, control) => marked.Add(control), control);

    /// <summary>Whether the post replaced the list of a control the engine marked.</summary>
    public bool Marked(object control) => _marked.Contains(control);

    /// <summary>Follows the resets of a list a grid shows, before the post's code runs: the engine's grids and the plan's render both name theirs.</summary>
    public void Follow(object? list)
    {
        if (list is INotifyCollectionChanged changing && !_followed.ContainsKey(list))
        {
            ImmutableInterlocked.TryAdd(ref _followed, list, new Resets(changing));
        }
    }

    /// <summary>Stops following the lists and their owners, once the post is answered: a live connection's models outlive it.</summary>
    public void Dispose()
    {
        foreach (var resets in _followed.Values)
        {
            resets.Stop();
        }

        foreach (var seen in _seen.Values.SelectMany(static held => held.Values))
        {
            seen.Stop();
        }
    }

    /// <summary>How many items a followed list held at its last reset in the post, none without one.</summary>
    public int? ResetOf(object? list) => list is null ? null : _followed.GetValueOrDefault(list)?.At;

    /// <summary>
    /// How many items <paramref name="list"/> held at its last reset in the post, for a plan's render: before the post's
    /// code runs, starts following the list; after, answers, none when it raised no reset.
    /// </summary>
    internal int? Reset(object? list)
    {
        if (!Volatile.Read(ref _ran))
        {
            Follow(list);
            return null;
        }

        return ResetOf(list);
    }

    /// <summary>
    /// Whether the post replaced the list <paramref name="path"/> gives in <paramref name="scope"/>, now <paramref name="list"/>:
    /// before the post's code runs, notes the list and starts following its owner's notifications; after, answers.
    /// </summary>
    internal bool Replaced(object? scope, string path, object? owner, string member, object? list)
    {
        if (scope is null)
        {
            return false;
        }

        var held = _seen.GetValueOrDefault(scope) ?? ImmutableDictionary<string, Seen>.Empty;
        if (!Volatile.Read(ref _ran))
        {
            if (!held.ContainsKey(path))
            {
                var first = new Seen(list, owner as INotifyPropertyChanged, member);
                ImmutableInterlocked.Update(ref _seen, static (all, entry) => all.SetItem(entry.Scope, (all.GetValueOrDefault(entry.Scope) ?? ImmutableDictionary<string, Seen>.Empty).SetItem(entry.Path, entry.Seen)), (Scope: scope, Path: path, Seen: first));
            }

            return false;
        }

        if (held.GetValueOrDefault(path) is not { } before)
        {
            return false;
        }

        return before.Raised && !ReferenceEquals(before.List, list);
    }

    private sealed class Seen
    {
        private readonly INotifyPropertyChanged? _owner;
        private readonly string _member;
        private bool _raised;

        public Seen(object? list, INotifyPropertyChanged? owner, string member)
        {
            (List, _owner, _member) = (list, owner, member);
            if (_owner is not null)
            {
                _owner.PropertyChanged += Changed;
            }
        }

        public object? List { get; }

        public bool Raised => Volatile.Read(ref _raised);

        public void Stop()
        {
            if (_owner is not null)
            {
                _owner.PropertyChanged -= Changed;
            }
        }

        private void Changed(object? sender, PropertyChangedEventArgs change)
        {
            if (string.IsNullOrEmpty(change.PropertyName) || change.PropertyName == _member)
            {
                Volatile.Write(ref _raised, true);
            }
        }
    }

    private sealed class Resets
    {
        private readonly INotifyCollectionChanged _list;
        private int _at = -1;

        public Resets(INotifyCollectionChanged list)
        {
            _list = list;
            _list.CollectionChanged += Changed;
        }

        public int? At => Volatile.Read(ref _at) is >= 0 and var at ? at : null;

        public void Stop() => _list.CollectionChanged -= Changed;

        private void Changed(object? sender, NotifyCollectionChangedEventArgs change)
        {
            if (change.Action == NotifyCollectionChangedAction.Reset)
            {
                Volatile.Write(ref _at, sender is ICollection items ? items.Count : sender is IEnumerable all ? all.Cast<object?>().Count() : 0);
            }
        }
    }
}
