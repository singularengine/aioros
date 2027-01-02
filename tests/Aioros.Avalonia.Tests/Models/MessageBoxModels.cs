using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class MessageBox : ObservableObject
{
    public ObservableCollection<string> Sent { get; } = [];

    [ObservableProperty]
    public partial string Text { get; set; } = string.Empty;

    [RelayCommand]
    private async Task SendAsync()
    {
        var words = Text;
        if (words.Trim().Length == 0)
        {
            return;
        }

        await Task.Yield();
        Sent.Add(words);
        Text = string.Empty;
    }
}
