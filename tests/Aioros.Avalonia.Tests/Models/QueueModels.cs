using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Aioros.Avalonia.Tests.Models;

public sealed record QueueRow(string Id);

public sealed partial class QueueBoard : ObservableObject
{
    private static readonly string[][] Rows = [["1", "2", "3"], ["4", "3"]];

    public QueueBoard()
    {
        SelectedQueue = Queues[0];
        Selected = Tickets[2];
    }

    public ObservableCollection<string> Queues { get; } = ["first", "second"];

    public ObservableCollection<QueueRow> Tickets { get; } = [];

    [ObservableProperty]
    public partial string? SelectedQueue { get; set; }

    [ObservableProperty]
    public partial QueueRow? Selected { get; set; }

    partial void OnSelectedQueueChanged(string? value)
    {
        Fill();
        if (Selected is null || Tickets.All(row => row.Id != Selected.Id))
        {
            Selected = Tickets.FirstOrDefault();
        }
    }

    private void Fill()
    {
        Tickets.Clear();
        foreach (var id in Rows[Queues.IndexOf(SelectedQueue ?? Queues[0])])
        {
            Tickets.Add(new QueueRow(id));
        }
    }
}
