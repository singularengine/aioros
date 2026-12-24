using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class RoomBoard : ObservableObject
{
    private readonly Action<bool> _received;

    public RoomBoard(int run, Action<bool> received)
    {
        _received = received;
        Fill(run);
    }

    [ObservableProperty]
    public partial int Run { get; set; }

    public string Hint { get; } = "Say something";

    public ObservableCollection<string> Rooms { get; } = [];

    public void Receive(int run)
    {
        _received(global::Avalonia.Threading.Dispatcher.UIThread.CheckAccess());
        Fill(run);
    }

    private void Fill(int run)
    {
        Run = run;
        Rooms.Clear();
        for (var index = 0; index < 12; index++)
        {
            Rooms.Add("room " + index + " · " + run);
        }
    }
}
