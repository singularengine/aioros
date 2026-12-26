namespace Aioros.Generators.Tests.Pages;

public sealed class HandedOffCallGeneratorTests
{
    private const string Delegates = """
        using System;
        using System.ComponentModel;
        using System.Threading.Tasks;

        namespace App.Models
        {
            public sealed class DialogModel(Action close) : INotifyPropertyChanged
            {
                private readonly Action _close = close;

                private readonly System.Collections.Generic.List<Action> _actions = [];

                public event PropertyChangedEventHandler? PropertyChanged;

                public event EventHandler? Closed;

                public Action? ShowDialog { get; set; }

                public int Page { get; set; }

                public void Property() => ShowDialog?.Invoke();

                public void Field() => _close();

                public void Event() => Closed?.Invoke(this, EventArgs.Empty);

                public void Copied()
                {
                    var show = ShowDialog;
                    show?.Invoke();
                }

                public void Dynamic() => ShowDialog?.DynamicInvoke();

                public Task Handed() => Task.Run(ShowDialog!);

                public Task Grouped() => Task.Run(ShowDialog!.Invoke);

                public void Lambda()
                {
                    Action reset = () => Page = 0;
                    reset();
                }

                public void Group()
                {
                    Action reset = Reset;
                    reset.Invoke();
                }

                public void Swapped()
                {
                    Action reset = () => Page = 0;
                    Swap(out reset);
                    reset();
                }

                public void Declared()
                {
                    Take(out var reset);
                    if (Page > 0)
                    {
                        reset = () => Page = 0;
                    }

                    reset();
                }

                public void Reassigned()
                {
                    Action reset = () => Page = 0;
                    reset = ShowDialog!;
                    reset();
                }

                public object? Grouping()
                {
                    Func<object?[]?, object?> run = ShowDialog!.DynamicInvoke;
                    return run(null);
                }

                public void Deconstructed()
                {
                    Action reset = () => Page = 0;
                    (reset, _) = (ShowDialog!, 0);
                    reset();
                }

                public CommunityToolkit.Mvvm.Input.RelayCommand Relayed() => new(Reset);

                public void Applied() => Apply(() => Page = 0);

                public void Forwarded() => Run(ShowDialog!);

                public void Performed() => Perform(() => Page = 0);

                public void Listed()
                {
                    Call(() => Page = 0);
                    _actions.ForEach(Call);
                }

                public void Perform(Action action) => action();

                public void Raised()
                {
                    Page++;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Page)));
                }

                private void Reset() => Page = 0;

                private void Apply(Action change) => Repeat(change, 2);

                private static void Repeat(Action change, int times)
                {
                    for (var index = 0; index < times; index++)
                    {
                        change();
                    }
                }

                private static void Run(Action action) => action();

                private static void Call(Action action) => action();

                private void Swap(out Action action) => action = ShowDialog!;

                private void Take(out Action action) => action = _close;
            }

            public sealed class PaintModel : INotifyPropertyChanged
            {
                public PaintModel()
                {
                    Action paint = () => Avalonia.Threading.Dispatcher.UIThread.Post(() => { });
                    PropertyChanged += (_, _) => paint();
                }

                public event PropertyChangedEventHandler? PropertyChanged;

                public int Page { get; set; }

                public void Next() => Page++;
            }
        }
        """;

    private const string Counters = """
        using System;

        namespace App.Models
        {
            public interface IShifter
            {
                int Twice(Func<int, int> change);
            }

            public abstract class Stepper
            {
                public virtual int Step(Func<int, int> change) => change(4);
            }

            public sealed class Counter : Stepper, IShifter
            {
                public int Twice(Func<int, int> change) => change(change(3));

                public int Update(Func<int, int> change) => change(1);

                public int Shift(Func<int, int> change) => change(2);
            }

            public sealed class Ledger
            {
                public int Update(int value) => value;
            }

            public sealed class TallyModel
            {
                public int Total => new Ledger().Update(Page);

                private readonly Counter _counter = new();

                private readonly Func<int, int> _shift = value => value * 2;

                public int Page { get; set; }

                public void Bump() => Page = _counter.Update(value => value + 1);

                public void Shifted() => Page = _counter.Shift(_shift);

                public void Doubled() => Page = _counter.Twice(value => value + 1);

                public void Stepped() => Page = _counter.Step(value => value + 1);
            }
        }
        """;

    private const string Messages = """
        using CommunityToolkit.Mvvm.ComponentModel;
        using CommunityToolkit.Mvvm.Messaging;
        using ReactiveUI;

        namespace App.Models
        {
            public sealed record Saved(int Page);

            public sealed class InboxModel(IMessenger messenger) : ObservableRecipient(messenger)
            {
                public int Page { get; set; }

                public Interaction<string, bool> Confirm { get; } = new();

                public void Weak() => WeakReferenceMessenger.Default.Send(new Saved(Page), 0);

                public void Strong() => StrongReferenceMessenger.Default.Send(new Saved(Page), 0);

                public void Direct() => messenger.Send(new Saved(Page), 0);

                public void Injected() => messenger.Send(new Saved(Page));

                public void Announce() => Broadcast(0, Page, nameof(Page));

                public void Ask() => Confirm.Handle("Sure?");

                public void Bus() => MessageBus.Current.SendMessage(new Saved(Page));

                public void Posted() => new MessageBus().SendMessage(new Saved(Page));

                public void Asked() => ((IInteraction<string, bool>)Confirm).Handle("Sure?");

                public void Listen() => messenger.Register<Saved>(this, (_, message) => Page = message.Page);
            }
        }
        """;

    private const string Notes = """
        using CommunityToolkit.Mvvm.ComponentModel;
        using CommunityToolkit.Mvvm.Input;
        using CommunityToolkit.Mvvm.Messaging;

        namespace App.Models
        {
            public sealed record Note(string Text);

            public sealed partial class NoteModel : ObservableObject
            {
                [ObservableProperty]
                private string _text = "";

                [ObservableProperty]
                private IMessenger _channel = WeakReferenceMessenger.Default;

                [RelayCommand]
                private void Send() => Channel.Send(new Note(Text));

                [RelayCommand]
                private void Keep() => _ = new Note(Text);
            }
        }
        """;

    private const string Scripts = """
        namespace App.Models
        {
            public sealed class Row
            {
                public Row(int size) => Size = size;

                public Row(string name) => Size = name.Length;

                public int Size { get; }
            }

            public sealed class ScriptModel
            {
                public object Target { get; set; } = new Row(1);

                public int Page { get; set; }

                public void Call() => ((dynamic)Target).Show();

                public void Run() => ((dynamic)Target)();

                public void Member() => Page = ((dynamic)Target).Size;

                public void Create() => _ = new Row((dynamic)Target);

                public void Index() => Page = ((dynamic)Target)[0];

                public void Typed() => Page = ((Row)Target).Size;
            }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-430")]
    public void ACommandThatInvokesADelegateItDoesNotCreateIsNotListed()
    {
        var page = Referenced(Delegates, "DialogModel", ["Property", "Field", "Event", "Copied", "Dynamic", "Handed", "Grouped", "Swapped", "Declared", "Reassigned", "Grouping", "Deconstructed", "Applied", "Forwarded", "Performed", "Listed", "Lambda", "Group", "Relayed", "Raised"]);
        var painted = Referenced(Delegates, "PaintModel", ["Next"]);
        var tally = Assert.Single(new GeneratorHarness().Source(Counters).Xaml("Pages/tally/Page.axaml", Buttons(["Bump", "Shifted", "Doubled", "Stepped"]), "TallyModel").Run().Pages(out _));

        Assert.Equal(["Applied()", "Group()", "Lambda()", "Raised()", "Relayed()"], page.AnywhereCommands);
        Assert.Empty(painted.AnywhereCommands);
        Assert.Equal(["Bump()"], tally.AnywhereCommands);
    }

    [Fact]
    [Trait("AC", "GENERATOR-431")]
    public void ACommandThatHandsOffToAMessengerOrAnInteractionIsNotListed()
    {
        var page = Referenced(Messages, "InboxModel", ["Weak", "Strong", "Direct", "Injected", "Announce", "Ask", "Asked", "Bus", "Posted", "Listen"]);
        var notes = Assert.Single(new GeneratorHarness()
            .Library("CommunityToolkit.Mvvm", ToolkitStubs.Toolkit, Libraries.Framework)
            .Source(Notes)
            .Generated("""
                namespace App.Models
                {
                    public sealed partial class NoteModel
                    {
                        public string Text { get => _text; set => SetProperty(ref _text, value); }
                        public CommunityToolkit.Mvvm.Messaging.IMessenger Channel { get => _channel; set => SetProperty(ref _channel, value); }
                        public System.Windows.Input.ICommand SendCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(Send);
                        public System.Windows.Input.ICommand KeepCommand => new CommunityToolkit.Mvvm.Input.RelayCommand(Keep);
                    }
                }
                """)
            .Xaml("Pages/notes/Page.axaml", Buttons(["SendCommand", "KeepCommand"]), "NoteModel")
            .Run().Pages(out _));

        Assert.Equal(["Listen()"], page.AnywhereCommands);
        Assert.Equal(["KeepCommand"], notes.AnywhereCommands);
    }

    [Fact]
    [Trait("AC", "GENERATOR-688")]
    public void ACommandThatHandlesAnInteractionOfReactiveUIsBindingPackageIsNotListed()
    {
        var page = Assert.Single(new GeneratorHarness()
            .Library("ReactiveUI.Binding", BindingInteractions, Libraries.Framework)
            .Source(Rehearsal)
            .Xaml("Pages/plan/Page.axaml", Buttons(["Clear", "Cleared", "Rename"]), "PlanModel")
            .Run().Pages(out _));

        Assert.Equal(["Rename()"], page.AnywhereCommands);
    }

    [Fact]
    [Trait("AC", "GENERATOR-432")]
    public void ACommandWithADynamicOperationIsNotListed()
    {
        var page = Assert.Single(new GeneratorHarness().Source(Scripts).Xaml("Pages/script/Page.axaml", Buttons(["Call", "Run", "Member", "Create", "Index", "Typed"]), "ScriptModel").Run().Pages(out _));

        Assert.Equal(["Typed()"], page.AnywhereCommands);
    }

    private const string BindingInteractions = """
        namespace ReactiveUI.Binding
        {
            public interface IInteraction<TInput, TOutput>
            {
                System.IObservable<TOutput> Handle(TInput input);
            }

            public class Interaction<TInput, TOutput> : IInteraction<TInput, TOutput>
            {
                public virtual System.IObservable<TOutput> Handle(TInput input) => null!;
            }
        }
        """;

    private const string Rehearsal = """
        using ReactiveUI.Binding;

        namespace App.Models
        {
            public sealed class PlanModel
            {
                public Interaction<string, bool> ConfirmClear { get; } = new();

                public string Title { get; set; } = "";

                public void Clear() => ConfirmClear.Handle("Clear the plan?");

                public void Cleared() => ((IInteraction<string, bool>)ConfirmClear).Handle("Clear the plan?");

                public void Rename() => Title = "Tonight";
            }
        }
        """;

    private const string Attached = """
        namespace App.Models
        {
            public static class Shade
            {
                public static Avalonia.AvaloniaObject? Owner { get; set; }
            }
        }
        """;

    private static Aioros.Pages.PageDefinition Referenced(string models, string model, string[] commands) =>
        Assert.Single(ToolkitStubs.Project([models, Attached]).ReferencedSource("Models.cs", models).ReferencedSource("Shade.cs", Attached).Xaml("Pages/model/Page.axaml", Buttons(commands), model).Run().Pages(out _));

    private static string Buttons(string[] commands) =>
        "<StackPanel>" + string.Concat(commands.Select(command => $$"""<Button Command="{Binding {{command}}}" />""")) + "</StackPanel>";
}
