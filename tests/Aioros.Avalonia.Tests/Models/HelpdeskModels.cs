using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Xaml.Interactivity;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

public static class Sla
{
    public static readonly AttachedProperty<int?> MinutesProperty = AvaloniaProperty.RegisterAttached<Control, Control, int?>("Minutes");

    public static readonly AttachedProperty<object?> NoteProperty = AvaloniaProperty.RegisterAttached<Control, Control, object?>("Note");

    static Sla() => MinutesProperty.Changed.AddClassHandler<Control>(OnMinutesChanged);

    public static int? GetMinutes(Control control) => control.GetValue(MinutesProperty);

    public static void SetMinutes(Control control, int? value) => control.SetValue(MinutesProperty, value);

    public static object? GetNote(Control control) => control.GetValue(NoteProperty);

    public static void SetNote(Control control, object? value) => control.SetValue(NoteProperty, value);

    private static void OnMinutesChanged(Control control, AvaloniaPropertyChangedEventArgs args)
    {
        var minutes = args.GetNewValue<int?>();
        control.Classes.Set("overdue", minutes < 0);
        control.Classes.Set("soon", minutes is >= 0 and < 30);
        control.Classes.Set("calm", minutes >= 30);
    }
}

public sealed record SlaTicket(string Id, int Minutes, bool IsResolved = false);

public sealed record SlaNote(string Text);

public sealed class SlaDesk(bool focused, params SlaTicket[] tickets)
{
    public bool IsFocused { get; } = focused;

    public IReadOnlyList<SlaTicket> Tickets { get; } = tickets;

    public SlaNote Note { get; } = new("Morning shift");

    public string Reply { get; set; } = string.Empty;

    public int Sent { get; private set; }

    public ICommand SendCommand => field ??= new RelayCommand(() => Sent++);

    public ICommand ClosedCommand { get; } = new RelayCommand(static () => { }, static () => false);

    public static SlaDesk First { get; } = new(false, new SlaTicket("T-1", -5), new SlaTicket("T-2", 10, true), new SlaTicket("T-3", 45), new SlaTicket("T-4", -5, true));

    public static SlaDesk Other { get; } = new(true, new SlaTicket("T-5", 45, true), new SlaTicket("T-6", -5));

    public static SlaDesk Unheld { get; } = new(false, new SlaTicket("T-7", 12));
}

public sealed class SendOnCtrlEnter : Behavior<TextBox>
{
    public static readonly StyledProperty<ICommand?> CommandProperty = AvaloniaProperty.Register<SendOnCtrlEnter, ICommand?>(nameof(Command));

    public ICommand? Command
    {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    protected override void OnAttached()
    {
        base.OnAttached();
        AssociatedObject?.AddHandler(InputElement.KeyDownEvent, OnKeyDown, global::Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    protected override void OnDetaching()
    {
        AssociatedObject?.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
        base.OnDetaching();
    }

    private void OnKeyDown(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.Enter && args.KeyModifiers.HasFlag(KeyModifiers.Control) && Command?.CanExecute(null) == true)
        {
            Command.Execute(null);
            args.Handled = true;
        }
    }
}

public sealed class EnableFromCommand : Behavior<TextBox>
{
    public static readonly StyledProperty<ICommand?> CommandProperty = AvaloniaProperty.Register<EnableFromCommand, ICommand?>(nameof(Command));

    public ICommand? Command
    {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == CommandProperty && AssociatedObject is { } box)
        {
            box.IsEnabled = Command?.CanExecute(null) != false;
        }
    }

    protected override void OnAttached()
    {
        base.OnAttached();
        AssociatedObject!.IsEnabled = Command?.CanExecute(null) != false;
    }
}
