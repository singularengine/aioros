using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ToolkitModels.Modules;

public interface ICart
{
    Task<int> AddAsync(string item, CancellationToken cancellationToken);
}

public sealed class MemoryCart : ICart
{
    private int _count;

    public Task<int> AddAsync(string item, CancellationToken cancellationToken) => Task.FromResult(Interlocked.Increment(ref _count));
}

public static class Paging
{
    public static int Clamp(int page, int last) => Math.Clamp(page, 1, last);
}

public sealed record Item(string Name);

public sealed partial class ShopModel(ICart cart) : ObservableObject
{
    [ObservableProperty]
    public partial string Message { get; set; } = "Ready";

    [ObservableProperty]
    public partial int Page { get; set; } = 1;

    public IReadOnlyList<Item> Items { get; } = [new Item("Lamp"), new Item("Desk")];

    public string PageLabel => string.Create(CultureInfo.InvariantCulture, $"Page {Page}");

    [RelayCommand]
    private void Save()
    {
        Message = "Saved";
        OnPropertyChanged(string.Empty);
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        var count = await cart.AddAsync(Items[0].Name, CancellationToken.None);
        Message = string.Create(CultureInfo.InvariantCulture, $"Added {count}");
    }

    [RelayCommand]
    private void Open(string name) => Message = "Opened " + name;

    [RelayCommand(CanExecute = nameof(CanNext))]
    private void Next()
    {
        Page = Paging.Clamp(Page + 1, 3);
        OnPropertyChanged(nameof(PageLabel));
    }

    private bool CanNext() => Page < 3;

    [RelayCommand]
    private void Native()
    {
#if NATIVE
        Avalonia.Threading.Dispatcher.UIThread.Post(() => { });
#endif
        Message = "Native";
    }
}
