using CommunityToolkit.Mvvm.Input;

namespace AiorosStarter.Models;

public sealed record Clicks(int Count);

public sealed partial class HomeModel(Clicks clicks, IClickFunctions functions)
{
    public string Message { get; } = $"Clicked {clicks.Count} times.";

    [RelayCommand]
    private Task CountAsync() => functions.CountAsync();
}
