using System.ComponentModel;
using Aioros.Avalonia.Tests.Models;
using Avalonia.Controls;

namespace Aioros.Avalonia.Tests.Pages;

public sealed partial class OutlinePage : UserControl
{
    public OutlinePage()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is Hall hall)
            {
                hall.PropertyChanged += OnChanged;
            }
        };
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is Hall hall && e.PropertyName == nameof(Hall.Picked))
        {
            Clauses.ContainerFromIndex(hall.Picked)?.BringIntoView();
        }
    }
}
