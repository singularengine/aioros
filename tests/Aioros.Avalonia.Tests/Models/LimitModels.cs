using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Aioros.Avalonia.Tests.Models;

public enum Edit
{
    Same,
    Added,
    Removed,
    Moved,
}

public sealed record Piece(string Text, Edit Kind);

public sealed class Clause(params Piece[] pieces)
{
    public IReadOnlyList<Piece> Pieces { get; } = pieces;

    public string Heading { get; } = "Clause";

    public static Clause First { get; } = new(new("The tenant pays ", Edit.Same), new("monthly", Edit.Removed), new("quarterly", Edit.Added), new(" & on time.", Edit.Same));

    public static Clause Other { get; } = new(new("Rent <due> ", Edit.Same), new("in advance", Edit.Added), new(".", Edit.Same), new(" Late fees apply", Edit.Removed));

    public static Clause Moved { get; } = new(new("Rent ", Edit.Same), new("moved", Edit.Moved));
}

public static class Diffs
{
    public static FuncValueConverter<IReadOnlyList<Piece>, InlineCollection> Inlines { get; } = new(pieces =>
    {
        var inlines = new InlineCollection();
        foreach (var piece in pieces ?? [])
        {
            if (piece.Kind == Edit.Same)
            {
                inlines.Add(new Run(piece.Text));
                continue;
            }

            var span = new global::Avalonia.Controls.Documents.Span { Inlines = { new Run(piece.Text) } };
            span.Classes.Add(piece.Kind.ToString().ToLowerInvariant());
            if (piece.Kind == Edit.Removed)
            {
                span.TextDecorations = TextDecorations.Strikethrough;
            }

            inlines.Add(span);
        }

        return inlines;
    });
}

public sealed class Berth : global::Avalonia.Controls.Primitives.TemplatedControl
{
    public static readonly global::Avalonia.StyledProperty<string> LetterProperty = global::Avalonia.AvaloniaProperty.Register<Berth, string>(nameof(Letter), string.Empty);

    public static readonly global::Avalonia.StyledProperty<bool> IsTakenProperty = global::Avalonia.AvaloniaProperty.Register<Berth, bool>(nameof(IsTaken));

    public static readonly global::Avalonia.StyledProperty<Tone> ToneProperty = global::Avalonia.AvaloniaProperty.Register<Berth, Tone>(nameof(Tone));

    public string Letter
    {
        get => GetValue(LetterProperty);
        set => SetValue(LetterProperty, value);
    }

    public bool IsTaken
    {
        get => GetValue(IsTakenProperty);
        set => SetValue(IsTakenProperty, value);
    }

    public Tone Tone
    {
        get => GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    protected override void OnPropertyChanged(global::Avalonia.AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsTakenProperty)
        {
            PseudoClasses.Set(":taken", IsTaken);
        }
    }
}

public enum Tone
{
    Calm,
    Warn,
    Alert,
}

public sealed record BerthChoice(string Letter, bool IsTaken, Tone Tone, string Note);

public sealed class Cabin(params BerthChoice[] berths)
{
    public IReadOnlyList<BerthChoice> Berths { get; } = berths;

    public static Cabin First { get; } = new(new("A", true, Tone.Calm, "window"), new("B", false, Tone.Warn, "middle"), new("C", false, Tone.Alert, "aisle"));

    public static Cabin Other { get; } = new(new("D", true, Tone.Alert, "aisle"), new("E", false, Tone.Calm, "middle"), new("F", true, Tone.Calm, "window"), new("G", false, Tone.Warn, "exit"));
}

public sealed class StageCard : Button
{
    public static readonly global::Avalonia.StyledProperty<string?> TitleProperty = global::Avalonia.AvaloniaProperty.Register<StageCard, string?>(nameof(Title));

    public static readonly global::Avalonia.StyledProperty<IBrush?> AccentProperty = global::Avalonia.AvaloniaProperty.Register<StageCard, IBrush?>(nameof(Accent));

    public static readonly global::Avalonia.StyledProperty<Geometry?> IconProperty = global::Avalonia.AvaloniaProperty.Register<StageCard, Geometry?>(nameof(Icon));

    public static readonly global::Avalonia.StyledProperty<bool> IsCurrentProperty = global::Avalonia.AvaloniaProperty.Register<StageCard, bool>(nameof(IsCurrent));

    static StageCard() => IsCurrentProperty.Changed.AddClassHandler<StageCard>((card, args) => card.PseudoClasses.Set(":current", args.GetNewValue<bool>()));

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public IBrush? Accent
    {
        get => GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    public Geometry? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public bool IsCurrent
    {
        get => GetValue(IsCurrentProperty);
        set => SetValue(IsCurrentProperty, value);
    }
}

public sealed class StatusChip : global::Avalonia.Controls.Primitives.TemplatedControl
{
    public static readonly global::Avalonia.StyledProperty<string?> TextProperty = global::Avalonia.AvaloniaProperty.Register<StatusChip, string?>(nameof(Text));

    public static readonly global::Avalonia.StyledProperty<string?> ToneProperty = global::Avalonia.AvaloniaProperty.Register<StatusChip, string?>(nameof(Tone));

    static StatusChip() => ToneProperty.Changed.AddClassHandler<StatusChip>((pill, args) =>
    {
        foreach (var tone in new[] { "done", "running", "queued" })
        {
            pill.PseudoClasses.Set(":" + tone, args.GetNewValue<string?>() == tone);
        }
    });

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string? Tone
    {
        get => GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }
}

public sealed record StageItem(string Title, string Kind, string Status, bool IsCurrent)
{
    public IBrush Accent => Brush.Parse(Kind == "build" ? "#5AA2FF" : "#4CC38A");

    public Geometry Icon => Geometry.Parse(Kind == "build" ? "M0,0 L10,10" : "M0,10 L10,0");
}

public sealed class Pipeline(params StageItem[] stages)
{
    public IReadOnlyList<StageItem> Stages { get; } = stages;

    public static Pipeline First { get; } = new(new("Compile", "build", "done", false), new("Unit tests", "test", "running", true), new("Lint", "test", "queued", false));

    public static Pipeline Other { get; } = new(new("Package", "build", "running", true), new("Smoke", "test", "done", false));
}

public sealed class PipelineTabs(params Pipeline[] tabs)
{
    public IReadOnlyList<Pipeline> Tabs { get; } = tabs;

    public Pipeline? Shown { get; set; } = tabs.FirstOrDefault();

    public static PipelineTabs First() => new(Pipeline.First, new Pipeline(new StageItem("Deploy", "build", "failed", false), new StageItem("Notify", "test", "queued", false)));

    public static PipelineTabs Other() => new(new Pipeline(new StageItem("Audit", "test", "failed", true)), Pipeline.Other, Pipeline.First);
}

public sealed class Fares(params string[] names)
{
    public IReadOnlyList<string> Names { get; } = names;

    public string Picked { get; set; } = names.Length > 0 ? names[0] : string.Empty;

    public static Fares First { get; } = new("Basic", "Flex", "Business");

    public static Fares Other { get; } = new("Saver", "Plus");
}

public sealed class PierTip(bool isOpen, string note)
{
    public bool IsOpen { get; } = isOpen;

    public string Note { get; } = note;

    public static PierTip Shut { get; } = new(false, "Pier 4");

    public static PierTip Shown { get; } = new(true, "Gull 3 at the ferry slip");
}

public sealed class Tracker : System.ComponentModel.INotifyPropertyChanged
{
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    public string Vessel { get; private set; } = "Gull 3";

    public void Pick(string vessel)
    {
        Vessel = vessel;
        PropertyChanged?.Invoke(this, new(nameof(Vessel)));
    }
}

public sealed class TrackerView : Border
{
    public TrackerView() => DataContextChanged += (_, _) =>
    {
        if (DataContext is Tracker tracker)
        {
            tracker.PropertyChanged += (_, _) => Tag = tracker.Vessel;
        }
    };
}

public sealed record MailFolder(string Id, string Name);

public sealed class Mailbox(string current, params MailFolder[] folders)
{
    public IReadOnlyList<MailFolder> Folders { get; } = folders;

    public string Current { get; set; } = current;

    public static Mailbox Inbox { get; } = new("inbox", new("inbox", "Inbox"), new("sent", "Sent"), new("drafts", "Drafts"));

    public static Mailbox Sent { get; } = new("sent", new("inbox", "Inbox"), new("sent", "Sent"), new("archive", "Archive"));
}

public sealed record MailRow(string Day, string Subject);

public sealed class MailGrid
{
    public MailGrid(int selected, params MailRow[] rows)
    {
        Messages = new global::Avalonia.Collections.DataGridCollectionView(rows);
        Messages.GroupDescriptions.Add(new global::Avalonia.Collections.DataGridPathGroupDescription(nameof(MailRow.Day)));
        Selected = selected < 0 ? null : rows[selected];
    }

    public global::Avalonia.Collections.DataGridCollectionView Messages { get; }

    public MailRow? Selected { get; set; }

    public string Flagged { get; private set; } = string.Empty;

    public System.Windows.Input.ICommand FlagCommand => new CommunityToolkit.Mvvm.Input.RelayCommand<MailRow>(row => Flagged = row?.Subject ?? string.Empty);

    public static MailGrid First() => new(2, new("Today", "Standup notes"), new("Today", "Lunch"), new("Yesterday", "Invoice <42>"));

    public static MailGrid Other() => new(-1, new("Today", "Release"), new("Monday", "Hiring plan"), new("Monday", "Offsite"), new("Monday", "Budget"));

    public static MailGrid Searched(string text)
    {
        var grid = Other();
        grid.Messages.Filter = row => ((MailRow)row).Subject.Contains(text, StringComparison.Ordinal);
        grid.Messages.Refresh();
        return grid;
    }
}

public sealed record Relative(string Name, params Relative[] Children);

public sealed class FamilyTree(Relative? selected, params Relative[] roots)
{
    public IReadOnlyList<Relative> Roots { get; } = roots;

    public Relative? Selected { get; set; } = selected;

    public static FamilyTree First()
    {
        var thomas = new Relative("Thomas");
        return new(thomas, new Relative("Ezra", thomas, new Relative("Clara")));
    }

    public static FamilyTree Other()
    {
        var june = new Relative("June");
        return new(june, new Relative("Maya", new Relative("Peter")), june);
    }
}

public sealed class SearchedMail
{
    private readonly List<MailRow> _rows = [new("Today", "Release"), new("Today", "Lunch"), new("Monday", "Hiring plan"), new("Monday", "Offsite")];

    public SearchedMail()
    {
        Messages = new global::Avalonia.Collections.DataGridCollectionView(_rows) { Filter = row => ((MailRow)row).Subject.Contains(Search, StringComparison.Ordinal) && ((MailRow)row).Day.Contains(Day, StringComparison.Ordinal) };
        Messages.GroupDescriptions.Add(new global::Avalonia.Collections.DataGridPathGroupDescription(nameof(MailRow.Day)));
    }

    public global::Avalonia.Collections.DataGridCollectionView Messages { get; }

    public MailRow? Selected { get; set; }

    public string Day
    {
        get;
        set
        {
            field = value;
            Messages.Refresh();
            Selected = Messages.Cast<MailRow>().FirstOrDefault();
        }
    } = string.Empty;

    public string Search
    {
        get;
        set
        {
            field = value;
            Messages.Refresh();
            Selected = Messages.Cast<MailRow>().FirstOrDefault();
        }
    } = string.Empty;
}
