namespace Aioros.Generators.Tests.Pages;

public sealed class ViewCommandGeneratorTests
{
    private const string Models = """
        using System;
        using System.Collections.Generic;
        using System.Collections.ObjectModel;
        using System.Linq;
        using System.Threading.Tasks;
        using System.Windows.Input;
        using CommunityToolkit.Mvvm.ComponentModel;
        using CommunityToolkit.Mvvm.Input;

        namespace App.Models
        {
            public sealed record ChatView(string Id, string Title, string Prov);

            public sealed record PhoneView(ChatView[] Chats, string[] Lines);

            [Aioros.Functions.ServerFunctions("world")]
            public interface IWorld { Task TransferAsync(string to); }

            public interface IClock { DateTime Now { get; } }

            public sealed class Counter { public int Count { get; set; } }

            public static class Shared { public static readonly List<string?> Seen = []; public static int Taps; }

            public sealed partial class Tile : ObservableObject
            {
                [ObservableProperty]
                public partial string? Prov { get; set; }
            }

            public abstract partial class Row(string id) : ObservableObject
            {
                public string Id { get; } = id;

                public abstract void Update(string line);
            }

            public sealed partial class TextRow(string id) : Row(id)
            {
                [ObservableProperty]
                public partial string? Text { get; private set; }

                public override void Update(string line) => Text = line.Trim();
            }

            public sealed partial class LimitRow(string id) : Row(id)
            {
                [ObservableProperty]
                public partial bool Shown { get; private set; }

                public override void Update(string line) => Shown = line.Length > 3;
            }

            public static class Lists
            {
                public static void Sync<TRow, TData>(ObservableCollection<TRow> rows, IReadOnlyList<TData> data, Func<TRow, TData, bool> same, Func<TData, TRow> create, Action<TRow, TData> update)
                {
                    for (var i = rows.Count - 1; i >= 0; i--)
                    {
                        if (!data.Any(d => same(rows[i], d)))
                        {
                            rows.RemoveAt(i);
                        }
                    }

                    for (var i = 0; i < data.Count; i++)
                    {
                        var existing = -1;
                        for (var j = i; j < rows.Count; j++)
                        {
                            if (same(rows[j], data[i]))
                            {
                                existing = j;
                                break;
                            }
                        }

                        if (existing < 0)
                        {
                            var row = create(data[i]);
                            update(row, data[i]);
                            rows.Insert(i, row);
                            continue;
                        }

                        if (existing != i)
                        {
                            rows.Move(existing, i);
                        }

                        update(rows[i], data[i]);
                    }
                }
            }

            public sealed partial class PhoneModel : ObservableObject
            {
                private readonly IWorld _world;
                private readonly Counter _given;
                private readonly IClock _clock;
                private PhoneView _view;

                public PhoneModel(PhoneView view, IWorld world, Counter given, IClock clock)
                {
                    _view = view;
                    _world = world;
                    _given = given;
                    _clock = clock;
                    Toggle = new RelayCommand(() => IsSheetOpen = !IsSheetOpen);
                }

                public void Receive(PhoneView view) => _view = view;

                public Tile ChatTile { get; } = new();

                public ObservableCollection<Row> Messages { get; } = [];

                public ICommand Toggle { get; }

                public string Stamp => _clock.Now.ToString("t");

                [ObservableProperty]
                public partial string? Tab { get; set; }

                [ObservableProperty]
                public partial bool IsChatOpen { get; set; }

                [ObservableProperty]
                public partial bool IsSheetOpen { get; set; }

                [ObservableProperty]
                public partial string? ChatId { get; set; }

                [ObservableProperty]
                public partial string? ChatTitle { get; private set; }

                public Gauge Meter { get; } = new();

                [ObservableProperty]
                [NotifyPropertyChangedRecipients]
                public partial string? Announced { get; set; }

                public bool CanClose => IsChatOpen;

                [RelayCommand]
                private void SelectTab(string tab)
                {
                    if (Tab == tab)
                    {
                        IsChatOpen = false;
                        return;
                    }

                    Tab = tab;
                }

                [RelayCommand]
                private void OpenChat(string id)
                {
                    ChatId = id;
                    ShowChat();
                    IsChatOpen = true;
                }

                private void ShowChat()
                {
                    var chat = _view.Chats.FirstOrDefault(c => c.Id == ChatId) ?? _view.Chats[0];
                    ChatTitle = $"{chat.Title} · {chat.Prov}";
                    ChatTile.Prov = chat.Prov;
                    Lists.Sync(Messages, _view.Lines, (row, line) => row.Id == line, Create, (row, line) => row.Update(line));
                }

                private static Row Create(string line) => line.StartsWith("!", StringComparison.Ordinal) ? new LimitRow(line) : new TextRow(line);

                [RelayCommand(CanExecute = nameof(CanClose))]
                private void Close() => IsChatOpen = false;

                public void Open() => IsSheetOpen = true;

                [RelayCommand]
                private Task Transfer(string to) => _world.TransferAsync(to);

                [RelayCommand]
                private void Call() => _ = _world.TransferAsync("now");

                [RelayCommand]
                private void Bump() => _given.Count++;

                [RelayCommand]
                private void Remember() => Shared.Seen.Add(Tab);

                [RelayCommand]
                private void Tally() => Shared.Taps++;

                [RelayCommand]
                private void Date() => ChatTitle = DateTime.Now.ToString("t");

                [RelayCommand]
                private void Log() => Console.WriteLine(Tab);

                [RelayCommand]
                private void Later() => Avalonia.Threading.Dispatcher.UIThread.Post(() => IsChatOpen = false);

                [RelayCommand]
                private void Listen() => Messages.CollectionChanged += (_, _) => IsChatOpen = true;

                [RelayCommand]
                private void Time() => ChatTitle = Stamp;

                [RelayCommand]
                private void Watch() => Meter.Level = 2;

                [RelayCommand]
                private void Announce() => Announced = Tab;

                public Child Child { get; } = new();
            }

            public sealed partial class Gauge : ObservableObject
            {
                public Gauge() => PropertyChanged += (_, _) => Console.WriteLine("changed");

                [ObservableProperty]
                public partial int Level { get; set; }
            }

            public sealed partial class Child
            {
                public bool Done { get; private set; }

                [RelayCommand]
                private void Reset() => Done = false;
            }
        }
        """;

    private static string Implementations(string type, params string[] properties) =>
        "namespace App.Models { partial class " + type + " { " + string.Concat(properties.Select(property =>
        {
            var parts = property.Split(' ');
            var setter = parts.Length > 2 ? parts[2] + " set" : "set";
            return $"public partial {parts[0]} {parts[1]} {{ get => field; {setter} => SetProperty(ref field, value); }} ";
        })) + "} }";

    private static GeneratorHarness Harness() => new GeneratorHarness()
        .Library("Avalonia.Base", ToolkitStubs.Avalonia, Libraries.Framework)
        .Library("CommunityToolkit.Mvvm", ToolkitStubs.Toolkit, Libraries.Framework)
        .Source(Models)
        .Generated(Implementations("Tile", "string? Prov"))
        .Generated(Implementations("TextRow", "string? Text private"))
        .Generated(Implementations("LimitRow", "bool Shown private"))
        .Generated(Implementations("PhoneModel", "string? Tab", "bool IsChatOpen", "bool IsSheetOpen", "string? ChatId", "string? ChatTitle private", "string? Announced"))
        .Generated(Implementations("Gauge", "int Level"))
        .Generated("""
            namespace App.Models
            {
                partial class PhoneModel
                {
                    public CommunityToolkit.Mvvm.Input.RelayCommand SelectTabCommand => new(() => { });
                    public CommunityToolkit.Mvvm.Input.RelayCommand OpenChatCommand => new(() => { });
                    public CommunityToolkit.Mvvm.Input.RelayCommand CloseCommand => new(() => { });
                    public CommunityToolkit.Mvvm.Input.RelayCommand TransferCommand => new(() => { });
                    public CommunityToolkit.Mvvm.Input.RelayCommand CallCommand => new(() => { });
                    public CommunityToolkit.Mvvm.Input.RelayCommand BumpCommand => new(() => { });
                    public CommunityToolkit.Mvvm.Input.RelayCommand RememberCommand => new(() => { });
                    public CommunityToolkit.Mvvm.Input.RelayCommand TallyCommand => new(() => { });
                    public CommunityToolkit.Mvvm.Input.RelayCommand DateCommand => new(() => { });
                    public CommunityToolkit.Mvvm.Input.RelayCommand LogCommand => new(() => { });
                    public CommunityToolkit.Mvvm.Input.RelayCommand LaterCommand => new(() => { });
                    public CommunityToolkit.Mvvm.Input.RelayCommand ListenCommand => new(() => { });
                    public CommunityToolkit.Mvvm.Input.RelayCommand TimeCommand => new(() => { });
                    public CommunityToolkit.Mvvm.Input.RelayCommand WatchCommand => new(() => { });
                    public CommunityToolkit.Mvvm.Input.RelayCommand AnnounceCommand => new(() => { });
                }

                partial class Child { public CommunityToolkit.Mvvm.Input.RelayCommand ResetCommand => new(() => { }); }
            }
            """);

    [Fact]
    [Trait("AC", "GENERATOR-736")]
    public void CommandsThatOnlyChangeTheViewAreListed()
    {
        var result = Harness()
            .Xaml("Pages/phone/Page.axaml", """
                <StackPanel>
                  <Button Command="{Binding SelectTabCommand}" CommandParameter="today" />
                  <Button Command="{Binding OpenChatCommand}" CommandParameter="s1" />
                  <Button Command="{Binding CloseCommand}" />
                  <Button Command="{Binding Open}" />
                  <Button Command="{Binding Toggle}" />
                  <ItemsControl>
                    <ItemsControl.ItemTemplate>
                      <DataTemplate x:DataType="vm:ChatView"><Button Command="{Binding #Root.((vm:PhoneModel)DataContext).OpenChatCommand}" CommandParameter="{Binding Id}" /></DataTemplate>
                    </ItemsControl.ItemTemplate>
                  </ItemsControl>
                </StackPanel>
                """, "PhoneModel", " x:Name=\"Root\"")
            .Run();
        var page = Assert.Single(result.Pages(out _), page => page.Route == "/phone");

        Assert.Empty(result.WarningsAsErrors());
        Assert.Equal(["CloseCommand", "Open()", "OpenChatCommand", "SelectTabCommand", "Toggle", "^1.OpenChatCommand"], page.ViewCommands);
    }

    [Fact]
    [Trait("AC", "GENERATOR-737")]
    public void CommandsWithEffectsBeyondTheViewAreNotListed()
    {
        var result = Harness()
            .Xaml("Pages/phone/Page.axaml", """
                <StackPanel>
                  <Button Command="{Binding TransferCommand}" CommandParameter="ag" />
                  <Button Command="{Binding CallCommand}" />
                  <Button Command="{Binding BumpCommand}" />
                  <Button Command="{Binding RememberCommand}" />
                  <Button Command="{Binding TallyCommand}" />
                  <Button Command="{Binding DateCommand}" />
                  <Button Command="{Binding LogCommand}" />
                  <Button Command="{Binding LaterCommand}" />
                  <Button Command="{Binding ListenCommand}" />
                  <Button Command="{Binding TimeCommand}" />
                  <Button Command="{Binding WatchCommand}" />
                  <Button Command="{Binding AnnounceCommand}" />
                  <Button Command="{Binding Child.ResetCommand}" />
                </StackPanel>
                """, "PhoneModel")
            .Xaml("Pages/plain/Page.axaml", "<TextBlock />", "PhoneModel")
            .Run();
        var pages = result.Pages(out _);

        Assert.Empty(result.WarningsAsErrors());
        Assert.Empty(Assert.Single(pages, page => page.Route == "/phone").ViewCommands);
        Assert.Empty(Assert.Single(pages, page => page.Route == "/plain").ViewCommands);
    }

    private const string Reactive = """
        namespace ReactiveUI
        {
            public abstract class ReactiveObject : System.ComponentModel.INotifyPropertyChanged
            {
                public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

                protected void RaisePropertyChanged(string name) => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(name));
            }

            public static class WhenAnyMixin
            {
                public static System.IObservable<TResult> WhenAnyValue<TSender, TResult>(this TSender sender, System.Linq.Expressions.Expression<System.Func<TSender, TResult>> property) => throw new System.NotSupportedException();
            }
        }

        namespace ReactiveUI.SourceGenerators
        {
            [System.AttributeUsage(System.AttributeTargets.Property | System.AttributeTargets.Field)]
            public sealed class ReactiveAttribute : System.Attribute;
        }

        namespace System
        {
            public static class ObservableExtensions
            {
                public static IDisposable Subscribe<T>(this IObservable<T> source, Action<T> next) => throw new NotSupportedException();
            }
        }
        """;

    private const string Desk = """
        using System;
        using System.Collections.ObjectModel;
        using System.ComponentModel;
        using CommunityToolkit.Mvvm.ComponentModel;
        using CommunityToolkit.Mvvm.Input;
        using ReactiveUI;
        using ReactiveUI.SourceGenerators;

        namespace App.Models
        {
            public interface IAudit { void Note(string what); }

            public sealed partial class Card : ObservableObject
            {
                [ObservableProperty]
                public partial string? Title { get; set; }
            }

            public sealed partial class Pane : ObservableObject
            {
                [ObservableProperty]
                public partial string? Picked { get; set; }
            }

            public sealed partial class Dial : ObservableObject
            {
                [ObservableProperty]
                public partial int Level { get; set; }
            }

            public sealed partial class Side : ObservableObject
            {
                [ObservableProperty]
                public partial int Width { get; set; }

                protected override void OnPropertyChanged(PropertyChangedEventArgs e)
                {
                    Console.WriteLine(e.PropertyName);
                    base.OnPropertyChanged(e);
                }
            }

            public sealed partial class Watched : ReactiveObject
            {
                [Reactive]
                public partial int Level { get; set; }
            }

            public sealed partial class DeskModel : ObservableObject
            {
                private readonly IAudit _audit;
                private string _name = "";

                public DeskModel(IAudit audit)
                {
                    _audit = audit;
                    Card.PropertyChanged += (_, _) => _audit.Note("card");
                    Items.CollectionChanged += (_, _) => _audit.Note("items");
                    this.WhenAnyValue(model => model.Pane.Picked).Subscribe(picked => _audit.Note(picked ?? ""));
                }

                public string Name
                {
                    get => _name;
                    set
                    {
                        _name = value;
                        _audit.Note(value);
                        OnPropertyChanged();
                    }
                }

                [ObservableProperty]
                public partial string? Filter { get; set; }

                public Pane Pane { get; } = new();

                public Card Card { get; } = new();

                public Dial Dial { get; } = new();

                public Side Side { get; } = new();

                public Watched Watched { get; } = new();

                public ObservableCollection<string> Items { get; } = [];

                partial void OnFilterChanged(string? value) => _audit.Note(value ?? "");

                [RelayCommand]
                private void Rename() => Name = "desk";

                [RelayCommand]
                private void ClearFilter() => Filter = "";

                [RelayCommand]
                private void Fold() => Side.Width = 2;

                [RelayCommand]
                private void Retitle() => Card.Title = "card";

                [RelayCommand]
                private void Push() => Items.Add("item");

                [RelayCommand]
                private void Pick() => Pane.Picked = "row";

                [RelayCommand]
                private void Track() => Watched.Level = 3;

                [RelayCommand]
                private void Turn() => Dial.Level = 1;
            }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-739")]
    public void CommandsWhoseChangeIsHeardBeyondTheViewAreNotListed()
    {
        var commands = new[] { "Rename", "ClearFilter", "Fold", "Retitle", "Push", "Pick", "Track", "Turn" };
        var result = new GeneratorHarness()
            .Library("Avalonia.Base", ToolkitStubs.Avalonia, Libraries.Framework)
            .Library("CommunityToolkit.Mvvm", ToolkitStubs.Toolkit, Libraries.Framework)
            .Library("ReactiveUI", Reactive, Libraries.Framework)
            .Source(Desk)
            .Generated(Implementations("Card", "string? Title"))
            .Generated(Implementations("Dial", "int Level"))
            .Generated(Implementations("Side", "int Width"))
            .Generated(Implementations("Pane", "string? Picked"))
            .Generated(Implementations("DeskModel", "string? Filter"))
            .Generated("namespace App.Models { partial class DeskModel { partial void OnFilterChanged(string? value); "
                + string.Concat(commands.Select(command => $"public CommunityToolkit.Mvvm.Input.RelayCommand {command}Command => new(() => {{ }}); ")) + "} "
                + "partial class Watched { public partial int Level { get => field; set { field = value; RaisePropertyChanged(nameof(Level)); } } } }")
            .Xaml("Pages/desk/Page.axaml", "<StackPanel>" + string.Concat(commands.Select(command => $"<Button Command=\"{{Binding {command}Command}}\" />")) + "</StackPanel>", "DeskModel")
            .Run();

        Assert.Empty(result.WarningsAsErrors());
        Assert.Equal(["TurnCommand"], Assert.Single(result.Pages(out _), page => page.Route == "/desk").ViewCommands);
    }

    private const string Journal = """
        using CommunityToolkit.Mvvm.ComponentModel;
        using CommunityToolkit.Mvvm.Input;

        namespace App.Models
        {
            public sealed partial class JournalModel : ObservableObject
            {
                [ObservableProperty]
                public partial bool Shown { get; set; }

                public partial string? Saved { get; set; }

                [RelayCommand]
                private void Record() => Log("pressed");

                [RelayCommand]
                private void Store() => Saved = "pressed";

                [RelayCommand]
                private void Note()
                {
                    Noted();
                    Shown = true;
                }

                private static partial void Log(string text);

                partial void Noted();
            }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-741")]
    public void ACommandThatReachesCodeAnotherGeneratorWritesIsNotListed()
    {
        var commands = new[] { "Record", "Store", "Note" };
        var result = new GeneratorHarness()
            .Library("Avalonia.Base", ToolkitStubs.Avalonia, Libraries.Framework)
            .Library("CommunityToolkit.Mvvm", ToolkitStubs.Toolkit, Libraries.Framework)
            .Source(Journal)
            .Generated(Implementations("JournalModel", "bool Shown"))
            .Generated("namespace App.Models { partial class JournalModel { private static partial void Log(string text) => System.Console.WriteLine(text); "
                + "public partial string? Saved { get => field; set { field = value; System.IO.File.WriteAllText(\"saved.txt\", value); } } "
                + string.Concat(commands.Select(command => $"public CommunityToolkit.Mvvm.Input.RelayCommand {command}Command => new(() => {{ }}); ")) + "} }")
            .Xaml("Pages/journal/Page.axaml", "<StackPanel>" + string.Concat(commands.Select(command => $"<Button Command=\"{{Binding {command}Command}}\" />")) + "</StackPanel>", "JournalModel")
            .Run();

        Assert.Empty(result.WarningsAsErrors());
        Assert.Equal(["NoteCommand"], Assert.Single(result.Pages(out _), page => page.Route == "/journal").ViewCommands);
    }
}
