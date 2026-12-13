using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Aioros.Avalonia.Tests.Models;

public enum CollapsibleShows
{
    Always,
    Open,
    Closed,
}

/// <summary>Aioros.Cosmo's <c>c:Collapsible</c>: a stack whose parts marked <see cref="ShowsProperty"/> are shown only while it is open or only while it is closed, <c>:open</c> while it is.</summary>
public sealed class Collapsible : StackPanel
{
    public static readonly StyledProperty<bool> IsOpenProperty = AvaloniaProperty.Register<Collapsible, bool>(nameof(IsOpen), defaultBindingMode: BindingMode.TwoWay);

    public static readonly AttachedProperty<CollapsibleShows> ShowsProperty = AvaloniaProperty.RegisterAttached<Collapsible, Control, CollapsibleShows>("Shows");

    static Collapsible()
    {
        IsOpenProperty.Changed.AddClassHandler<Collapsible>((collapsible, _) => collapsible.Apply());
        ShowsProperty.Changed.AddClassHandler<Control>((part, _) =>
        {
            part.AttachedToLogicalTree -= Attached;
            part.AttachedToLogicalTree += Attached;
            part.AttachedToVisualTree -= Shown;
            part.AttachedToVisualTree += Shown;
            part.FindLogicalAncestorOfType<Collapsible>()?.Apply();
        });
    }

    public Collapsible() => PseudoClasses.Set(":open", false);

    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public static CollapsibleShows GetShows(Control part) => part.GetValue(ShowsProperty);

    public static void SetShows(Control part, CollapsibleShows value) => part.SetValue(ShowsProperty, value);

    protected override void OnAttachedToLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        base.OnAttachedToLogicalTree(e);
        Apply();
    }

    private static void Attached(object? sender, LogicalTreeAttachmentEventArgs e) => ((Control)sender!).FindLogicalAncestorOfType<Collapsible>()?.Apply();

    private static void Shown(object? sender, VisualTreeAttachmentEventArgs e) => ((Control)sender!).FindLogicalAncestorOfType<Collapsible>()?.Apply();

    internal void Toggle() => SetCurrentValue(IsOpenProperty, !IsOpen);

    private void Apply()
    {
        PseudoClasses.Set(":open", IsOpen);
        foreach (var part in this.GetLogicalDescendants().Concat(this.GetVisualDescendants()).OfType<Control>().Distinct())
        {
            switch (GetShows(part))
            {
                case CollapsibleShows.Open:
                    part.SetValue(IsVisibleProperty, IsOpen, BindingPriority.Style);
                    break;
                case CollapsibleShows.Closed:
                    part.SetValue(IsVisibleProperty, !IsOpen, BindingPriority.Style);
                    break;
            }
        }
    }
}

/// <summary>Aioros.Cosmo's <c>c:CollapsibleTrigger</c>: a button that opens and closes the collapsible it is in.</summary>
public sealed class CollapsibleTrigger : Button
{
    protected override void OnClick()
    {
        base.OnClick();
        this.FindLogicalAncestorOfType<Collapsible>()?.Toggle();
    }
}

public sealed partial class Topic(string name, string detail, bool open) : ObservableObject
{
    public string Name { get; } = name;

    public string Detail { get; } = detail;

    [ObservableProperty]
    public partial bool Open { get; set; } = open;
}

public sealed class Topics(params Topic[] topics)
{
    public ImmutableArray<Topic> Items { get; } = [.. topics];
}

/// <summary>A model whose <see cref="Tick"/> counts its reads, so two renders of it never agree.</summary>
public sealed class Ticking
{
    private int _reads;

    public string Tick => (++_reads).ToString(System.Globalization.CultureInfo.InvariantCulture);
}
