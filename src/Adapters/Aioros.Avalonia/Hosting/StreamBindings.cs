using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// The bindings of a page through Avalonia's stream operator (<c>{Binding Feed^}</c>), renewed before the self-check so
/// that Avalonia shows what a stream gives as it is subscribed now, as the plan reads it (<c>StreamReads</c>), and
/// watched while the check runs: a value a stream gives meanwhile changes Avalonia's render or the plan's under it, and
/// the check is made again on the values both read, as a test compares a render with the state it was made from.
/// </summary>
internal sealed class StreamBindings : IDisposable
{
    private readonly List<(AvaloniaObject Element, EventHandler<AvaloniaPropertyChangedEventArgs> Watch)> _watched = [];
    private bool _changed;

    private StreamBindings()
    {
    }

    /// <summary>Renews every stream binding of the window's elements and watches the properties they set.</summary>
    public static StreamBindings Renew(Window window)
    {
        var renewed = new StreamBindings();
        var elements = window.GetVisualDescendants().Concat(window.GetLogicalDescendants()).OfType<AvaloniaObject>().Prepend(window).Distinct().ToList();
        foreach (var element in elements)
        {
            var streamed = AvaloniaPropertyRegistry.Instance.GetRegistered(element)
                .Select(property => (Property: property, Expression: BindingOperations.GetBindingExpressionBase(element, property)))
                .Where(static bound => bound.Expression is IDescription { Description: { } path } && path.Contains('^', StringComparison.Ordinal))
                .ToList();
            foreach (var (_, expression) in streamed)
            {
                expression!.UpdateTarget();
            }

            if (streamed.Count > 0)
            {
                renewed.Watch(element, [.. streamed.Select(static bound => bound.Property)]);
            }
        }

        if (renewed._watched.Count > 0)
        {
            Realization.LayOut(window);
        }

        return renewed;
    }

    /// <summary>Whether a stream gave a value since the bindings were renewed, once the work it posted to the UI thread has run.</summary>
    public bool Changed
    {
        get
        {
            if (_watched.Count > 0)
            {
                Dispatcher.UIThread.RunJobs();
            }

            return _changed;
        }
    }

    public void Dispose()
    {
        foreach (var (element, watch) in _watched)
        {
            element.PropertyChanged -= watch;
        }

        _watched.Clear();
    }

    private void Watch(AvaloniaObject element, HashSet<AvaloniaProperty> properties)
    {
        EventHandler<AvaloniaPropertyChangedEventArgs> watch = (_, change) => _changed |= properties.Contains(change.Property);
        element.PropertyChanged += watch;
        _watched.Add((element, watch));
    }
}
