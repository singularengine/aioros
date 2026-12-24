using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Kartova.App.ViewModels;

namespace Kartova.App.Views;

public partial class ResultsView : UserControl
{
    public ResultsView()
    {
        InitializeComponent();

        // Ctrl+F only moves the keyboard focus, which is the view's business: on the desktop it
        // jumps to the filter box; in a browser the key stays the browser's own find, so this
        // handler is desktop-only on purpose and Aioros's warning about it is acknowledged here.
#pragma warning disable AIOROS066
        AddHandler(KeyDownEvent, OnFindKeyDown, RoutingStrategies.Tunnel);
#pragma warning restore AIOROS066

        // Tunnel, so the row is selected before the list's context menu opens on the bubble.
        TreeList.AddHandler(ContextRequestedEvent, OnTreeContextRequested, RoutingStrategies.Tunnel);

        // Saving the chart needs the bitmap the control actually rendered, so the view hands
        // the view model a way to reach it rather than re-rendering a second time.
        DataContextChanged += (_, _) =>
        {
            if (DataContext is MainViewModel model)
                model.GetChartImage = () => this.FindControl<TreemapControl>("Treemap")?.CurrentImage;
        };
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    private MainViewModel? Model => DataContext as MainViewModel;

    private DirectoryTreeViewModel? Tree => Model?.Tree;

    // ------------------------------------------------------------ tree grid

    /// <summary>Toggles a branch without disturbing the current row selection.</summary>
    private void OnChevronClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: NodeViewModel row }) Tree?.Toggle(row);
        e.Handled = true;
    }

    /// <summary>Double-clicking a folder row expands it; a file row opens it.</summary>
    private void OnTreeRowDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (Tree is not { SelectedRow: { } row } tree) return;

        if (row.HasChildren) tree.Toggle(row);
        else Model?.OpenSelectedCommand.Execute(null);

        e.Handled = true;
    }

    /// <summary>
    /// Selects the row the context menu was asked for on, before the menu opens.
    /// </summary>
    /// <remarks>
    /// A list does not select on the secondary button by default, so without this the menu
    /// would act on whatever happened to be selected already — which is how a right-click
    /// on one folder ends up deleting a different one. The context request comes from the
    /// element under the pointer (or the focused row, from the keyboard's menu key).
    /// </remarks>
    private void OnTreeContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (Tree is not { } tree) return;

        // Walk up from whatever was hit to the row that owns it.
        for (var control = e.Source as Control; control is not null; control = control.Parent as Control)
        {
            if (control is ListBox) break;               // clicked empty space below the rows
            if (control.DataContext is not NodeViewModel row) continue;

            tree.SelectedRow = row;
            break;
        }
    }

    private void OnSortByName(object? sender, RoutedEventArgs e) => Tree?.SetSort(TreeSortKey.Name);

    private void OnSortBySize(object? sender, RoutedEventArgs e) => Tree?.SetSort(TreeSortKey.Size);

    private void OnSortByItems(object? sender, RoutedEventArgs e) => Tree?.SetSort(TreeSortKey.Items);

    // ------------------------------------------------------------ shortcuts

    // The application shortcuts are the KeyBindings in ResultsView.axaml, which run on the
    // desktop and on the web alike. The text box handles Back, Delete and Ctrl+C itself while
    // the user types, so those reach the bindings only outside it.

    /// <summary>Ctrl+F moves the focus to the filter box.</summary>
    private void OnFindKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.F || !e.KeyModifiers.HasFlag(KeyModifiers.Control)) return;

        this.FindControl<TextBox>("FilterBox")?.Focus();
        e.Handled = true;
    }
}
