using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;

namespace Notices;

public sealed class Toaster : Control
{
    public static readonly StyledProperty<ObservableCollection<string>?> ToastsProperty = AvaloniaProperty.Register<Toaster, ObservableCollection<string>?>(nameof(Toasts));

    private WindowNotificationManager? _manager;

    public Toaster() => IsVisible = false;

    public ObservableCollection<string>? Toasts
    {
        get => GetValue(ToastsProperty);
        set => SetValue(ToastsProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _manager = new WindowNotificationManager(TopLevel.GetTopLevel(this)) { Position = NotificationPosition.BottomRight };
        Watch(null, Toasts);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Watch(Toasts, null);
        _manager = null;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ToastsProperty && _manager is not null)
        {
            Watch(change.GetOldValue<ObservableCollection<string>?>(), change.GetNewValue<ObservableCollection<string>?>());
        }
    }

    private void Watch(ObservableCollection<string>? old, ObservableCollection<string>? toasts)
    {
        if (old is not null)
        {
            old.CollectionChanged -= Shown;
        }

        if (toasts is not null)
        {
            toasts.CollectionChanged += Shown;
        }
    }

    private void Shown(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var text in e.NewItems?.OfType<string>() ?? [])
        {
            _manager?.Show(new Notification("Toast", text));
        }
    }
}
